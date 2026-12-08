/* Bugsee .NET native crash gate: the signal code. Keep it small; every decision that is not mechanics lives in managed code
 * (BugseePlugin.Internal.Crash). See docs/facade/p7-crashgate.md for the design and the evidence behind each step.
 *
 * Contract with the SDK: none. The gate is one more sigaction handler installed AFTER the SDK launched; the SDK's handler is
 * called as an ordinary function with the arguments the kernel passed. Nothing here is logged, allocated or formatted. */
#ifndef _GNU_SOURCE
#define _GNU_SOURCE
#endif
#include "bgcg.h"

#include <signal.h>
#include <stdint.h>
#include <string.h>

#if defined(__linux__)
#include <sys/syscall.h>
#include <time.h>
#include <unistd.h>
#endif

#if defined(__x86_64__) || defined(__i386__)
#define BGCG_IS_X86 1
#else
#define BGCG_IS_X86 0
#endif

/* ---- the program counter and stack pointer of the interrupted context -------------------------------------------------- */
#if defined(__APPLE__)
#if defined(__aarch64__)
static uint64_t ctx_ip(void* u) { return (uint64_t)__darwin_arm_thread_state64_get_pc(((ucontext_t*)u)->uc_mcontext->__ss); }
static uint64_t ctx_sp(void* u) { return (uint64_t)__darwin_arm_thread_state64_get_sp(((ucontext_t*)u)->uc_mcontext->__ss); }
#elif defined(__x86_64__)
static uint64_t ctx_ip(void* u) { return ((ucontext_t*)u)->uc_mcontext->__ss.__rip; }
static uint64_t ctx_sp(void* u) { return ((ucontext_t*)u)->uc_mcontext->__ss.__rsp; }
#else
#error "bgcg: unsupported Apple architecture"
#endif
#elif defined(__linux__)
#if defined(__aarch64__)
static uint64_t ctx_ip(void* u) { return ((ucontext_t*)u)->uc_mcontext.pc; }
static uint64_t ctx_sp(void* u) { return ((ucontext_t*)u)->uc_mcontext.sp; }
#elif defined(__x86_64__)
static uint64_t ctx_ip(void* u) { return (uint64_t)((ucontext_t*)u)->uc_mcontext.gregs[REG_RIP]; }
static uint64_t ctx_sp(void* u) { return (uint64_t)((ucontext_t*)u)->uc_mcontext.gregs[REG_RSP]; }
#elif defined(__arm__)
static uint64_t ctx_ip(void* u) { return ((ucontext_t*)u)->uc_mcontext.arm_pc; }
static uint64_t ctx_sp(void* u) { return ((ucontext_t*)u)->uc_mcontext.arm_sp; }
#elif defined(__i386__)
static uint64_t ctx_ip(void* u) { return (uint64_t)(uint32_t)((ucontext_t*)u)->uc_mcontext.gregs[REG_EIP]; }
static uint64_t ctx_sp(void* u) { return (uint64_t)(uint32_t)((ucontext_t*)u)->uc_mcontext.gregs[REG_ESP]; }
#else
#error "bgcg: unsupported Linux architecture"
#endif
#else
#error "bgcg: unsupported OS"
#endif

/* ---- pure decisions (mirrored by ForwardFirstPredicate / RecoveryCheck, one shared test table) ------------------------- */
int bgcg_may_recover(int sig, int si_code, unsigned long long fault_addr, unsigned long long ip,
                     unsigned long long null_limit, int is_x86)
{
    switch (sig)
    {
    case BGCG_SEGV:
    case BGCG_BUS:
        /* ip == fault address is a call through a null pointer, not a null read */
        return fault_addr < null_limit && fault_addr != ip;
    case BGCG_FPE:
        /* The platform's FPE_INTDIV / FPE_INTOVF (Linux and Android 1, 2; Darwin 7, 8); arm64 divides by zero without a signal */
        return is_x86 && (si_code == FPE_INTDIV || si_code == FPE_INTOVF);
    default:
        return 0; /* SIGABRT, SIGILL, SIGTRAP are never managed exceptions; a combined mask is not one signal */
    }
}

int bgcg_recovered(unsigned long long ip0, unsigned long long sp0, unsigned long long ip1, unsigned long long sp1)
{
    return ip0 != ip1 || sp0 != sp1;
}

/* ---- state ------------------------------------------------------------------------------------------------------------- */
typedef struct
{
    int signo;
    int bit;
    struct sigaction runtime; /* what was installed before the SDK launched */
    struct sigaction sdk;     /* what the SDK installed */
    struct sigaction gate;    /* what we installed */
    int has_runtime;
    int installed;
    int pending;              /* the SDK handler returned without recovery: the next identical fault must not come back to it */
    unsigned long long pending_ip;
    unsigned long long pending_sp;
} slot_t;

static slot_t g_slots[] = {
    { .signo = SIGSEGV, .bit = BGCG_SEGV },
    { .signo = SIGBUS, .bit = BGCG_BUS },
    { .signo = SIGFPE, .bit = BGCG_FPE },
};
#define SLOTS ((int)(sizeof g_slots / sizeof g_slots[0]))

static int g_snapshotted;
static int g_snapshot_mask;
static int g_block_raw;
static unsigned long long g_null_limit;

static uintptr_t handler_address(const struct sigaction* sa)
{
    return (sa->sa_flags & SA_SIGINFO) ? (uintptr_t)sa->sa_sigaction : (uintptr_t)sa->sa_handler;
}

/* SIG_DFL is 0 and SIG_IGN is 1: neither is something to forward to */
static int has_handler(const struct sigaction* sa) { return handler_address(sa) > 1; }

static void invoke(const struct sigaction* sa, int sig, siginfo_t* info, void* uc)
{
    if (!has_handler(sa)) { return; }
    if (sa->sa_flags & SA_SIGINFO) { sa->sa_sigaction(sig, info, uc); }
    else { sa->sa_handler(sig); }
}

static void restore_default(int sig)
{
    struct sigaction d;
    memset(&d, 0, sizeof d);
    d.sa_handler = SIG_DFL;
    sigemptyset(&d.sa_mask);
    sigaction(sig, &d, NULL);
}

/* ---- raw signal mask (Android: libsigchain drops sigprocmask requests made outside its own handlers) --------------------- */
#if defined(__linux__)
#define KERNEL_SIGSET_BYTES 8 /* the kernel's sigset is 8 bytes on every Linux architecture; bionic's 32-bit sigset_t is not */
static void raw_block(int sig, uint64_t* old) { uint64_t set = 1ULL << (sig - 1); syscall(SYS_rt_sigprocmask, SIG_BLOCK, &set, old, KERNEL_SIGSET_BYTES); }
static void raw_restore(const uint64_t* old) { syscall(SYS_rt_sigprocmask, SIG_SETMASK, old, NULL, KERNEL_SIGSET_BYTES); }
static void raw_consume_pending(int sig)
{
    uint64_t set = 1ULL << (sig - 1);
    struct timespec zero = { 0, 0 };
    syscall(SYS_rt_sigtimedwait, &set, NULL, &zero, KERNEL_SIGSET_BYTES);
}
#endif

/* ---- the gate ---------------------------------------------------------------------------------------------------------- */
static void gate(int sig, siginfo_t* info, void* uc)
{
    slot_t* s = NULL;
    for (int i = 0; i < SLOTS; i++) { if (g_slots[i].signo == sig) { s = &g_slots[i]; } }
    if (s == NULL || !s->installed) { restore_default(sig); return; }

    const unsigned long long ip = ctx_ip(uc);
    const unsigned long long sp = ctx_sp(uc);

    /* The SDK already got this exact fault and returned without recovering: the re-executed instruction faulted again.
       Let the default action happen instead of cycling. */
    if (__atomic_load_n(&s->pending, __ATOMIC_ACQUIRE)
        && __atomic_load_n(&s->pending_ip, __ATOMIC_RELAXED) == ip && __atomic_load_n(&s->pending_sp, __ATOMIC_RELAXED) == sp)
    {
        __atomic_store_n(&s->pending, 0, __ATOMIC_RELAXED);
        restore_default(sig);
        return;
    }
    __atomic_store_n(&s->pending, 0, __ATOMIC_RELAXED);

    if (bgcg_may_recover(s->bit, info->si_code, (unsigned long long)(uintptr_t)info->si_addr, ip, g_null_limit, BGCG_IS_X86))
    {
#if defined(__linux__)
        uint64_t old = 0;
        const int raw = g_block_raw;
        if (raw) { raw_block(sig, &old); }
#endif
        invoke(&s->runtime, sig, info, uc);
        if (bgcg_recovered(ip, sp, ctx_ip(uc), ctx_sp(uc)))
        {
#if defined(__linux__)
            if (raw) { raw_restore(&old); }
#endif
            return; /* the runtime turned the fault into a managed exception: not a crash */
        }
#if defined(__linux__)
        if (raw)
        {
            /* the runtime's chain (Mono -> debuggerd) reset the action and re-sent the signal while it was blocked */
            sigaction(sig, &s->gate, NULL);
            raw_consume_pending(sig);
            raw_restore(&old);
        }
#endif
    }

    invoke(&s->sdk, sig, info, uc);
    if (!bgcg_recovered(ip, sp, ctx_ip(uc), ctx_sp(uc)))
    {
        /* Plain stores raced between faulting threads; the pair is only ever matched against the same thread's own ip and sp (its stack
           is unique), so atomic fields (publish the flag last) are enough and no TLS is needed in a signal handler. */
        __atomic_store_n(&s->pending_ip, ip, __ATOMIC_RELAXED);
        __atomic_store_n(&s->pending_sp, sp, __ATOMIC_RELAXED);
        __atomic_store_n(&s->pending, 1, __ATOMIC_RELEASE);
    }
}

/* ---- entry points ------------------------------------------------------------------------------------------------------ */
int bgcg_snapshot(void)
{
    if (g_snapshotted) { return g_snapshot_mask; }
    int mask = 0;
    for (int i = 0; i < SLOTS; i++)
    {
        slot_t* s = &g_slots[i];
        struct sigaction cur;
        memset(&cur, 0, sizeof cur);
        if (sigaction(s->signo, NULL, &cur) != 0) { continue; }
        s->runtime = cur;
        s->has_runtime = has_handler(&cur);
        if (s->has_runtime) { mask |= s->bit; }
    }
    g_snapshot_mask = mask;
    g_snapshotted = 1;
    return mask;
}

int bgcg_install(int signals, int block_mode, size_t null_limit)
{
    if (!g_snapshotted) { return 0; }
    g_block_raw = 0;
#if defined(__linux__)
    g_block_raw = block_mode == BGCG_BLOCK_RAW;
#else
    (void)block_mode;
#endif
    g_null_limit = null_limit;

    int installed = 0;
    for (int i = 0; i < SLOTS; i++)
    {
        slot_t* s = &g_slots[i];
        if ((signals & s->bit) == 0 || !s->has_runtime) { continue; }
        if (s->bit == BGCG_FPE && !BGCG_IS_X86) { continue; } /* arm64 never raises SIGFPE for a managed division */

        struct sigaction cur;
        memset(&cur, 0, sizeof cur);
        if (sigaction(s->signo, NULL, &cur) != 0) { continue; }
        /* Already gated and still in front: nothing to do. Gated before, but the SDK has since put its saved handler back (a stop) and
           installed a new one (the next launch): the slot is stale, take the new SDK handler and go in front of it again. */
        if (s->installed && handler_address(&cur) == (uintptr_t)gate) { installed |= s->bit; continue; }
        s->installed = 0;
        if (handler_address(&cur) == handler_address(&s->runtime)) { continue; } /* the SDK did not take this signal */

        s->sdk = cur;
        memset(&s->gate, 0, sizeof s->gate);
        s->gate.sa_sigaction = gate;
        /* SA_ONSTACK uses the thread's existing alternate stack (ART's, the runtime's); this library never calls sigaltstack. */
        s->gate.sa_flags = SA_SIGINFO | SA_ONSTACK | (g_block_raw ? SA_NODEFER : 0);
        s->gate.sa_mask = cur.sa_mask;
        s->pending = 0;
        s->installed = 1; /* before sigaction: a fault right after it must find the slot ready */
        if (sigaction(s->signo, &s->gate, NULL) != 0) { s->installed = 0; continue; }
        installed |= s->bit;
    }
    return installed;
}

void bgcg_uninstall(void)
{
    for (int i = 0; i < SLOTS; i++)
    {
        slot_t* s = &g_slots[i];
        if (!s->installed) { continue; }
        struct sigaction cur;
        memset(&cur, 0, sizeof cur);
        if (sigaction(s->signo, NULL, &cur) == 0 && handler_address(&cur) == (uintptr_t)gate)
        {
            sigaction(s->signo, &s->sdk, NULL);
        }
        s->installed = 0;
    }
}
