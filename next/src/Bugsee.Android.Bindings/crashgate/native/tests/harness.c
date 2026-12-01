/* Host harness for bgcg_core.c: raises REAL signals in forked child processes.
 *
 * The "runtime" is a fake that behaves like Mono/CoreCLR on a managed null reference: its SIGSEGV/SIGBUS handler moves the
 * program counter (and on x86_64 the stack pointer) of the interrupted context and returns. The "SDK" is a fake that reports
 * (writes a marker) and then restores the default action so the re-executed fault kills the process, like a real crash reporter.
 *
 * This proves the gate's own logic with real kernel-delivered signals on the host. It does NOT prove anything about Mono, ART's
 * libsigchain, debuggerd, a device, or an iOS runtime.
 */
#ifndef _GNU_SOURCE
#define _GNU_SOURCE
#endif
#include "../bgcg.h"

#include <errno.h>
#include <setjmp.h>
#include <signal.h>
#include <stdint.h>
#include <stdio.h>
#include <stdlib.h>
#include <string.h>
#include <sys/mman.h>
#include <sys/wait.h>
#if defined(__linux__)
#include <sys/syscall.h>
#endif
#ifndef __APPLE__
#include <ucontext.h>
#endif
#include <unistd.h>

static int g_marks[2];
static int g_failures;

static void mark(char c)
{
    ssize_t r = write(g_marks[1], &c, 1);
    (void)r;
}

/* ---- architecture helpers: only what the fake runtime needs --------------------------------------------------------- */
#if defined(__APPLE__) && defined(__aarch64__)
#define SET_PC(uc, fn) __darwin_arm_thread_state64_set_pc_fptr((uc)->uc_mcontext->__ss, (fn))
#elif defined(__APPLE__) && defined(__x86_64__)
#define SET_PC(uc, fn) do { (uc)->uc_mcontext->__ss.__rip = (uint64_t)(uintptr_t)(fn); (uc)->uc_mcontext->__ss.__rsp -= 8; } while (0)
#elif (defined(__linux__) || defined(__ANDROID__)) && defined(__aarch64__)
#define SET_PC(uc, fn) do { (uc)->uc_mcontext.pc = (uint64_t)(uintptr_t)(fn); } while (0)
#elif (defined(__linux__) || defined(__ANDROID__)) && defined(__x86_64__)
#define SET_PC(uc, fn) do { (uc)->uc_mcontext.gregs[REG_RIP] = (greg_t)(uintptr_t)(fn); (uc)->uc_mcontext.gregs[REG_RSP] -= 8; } while (0)
#else
#error "harness: unsupported architecture"
#endif

#if defined(__x86_64__)
#define IS_X86 1
#else
#define IS_X86 0
#endif

/* ---- fakes ---------------------------------------------------------------------------------------------------------- */
static sigjmp_buf g_env;
static volatile int g_sdk_calls;
static struct sigaction g_runtime_for_chain[32];
static unsigned char g_alt_stack[64 * 1024];

static void landing(void) { siglongjmp(g_env, 1); }

static void runtime_recovers(int sig, siginfo_t* info, void* uc)
{
    (void)sig;
    mark('R');
    if ((uintptr_t)info->si_addr < 0x1000)
    {
        SET_PC((ucontext_t*)uc, landing);
    }
}

static void runtime_recovers_any(int sig, siginfo_t* info, void* uc)
{
    (void)sig; (void)info;
    mark('R');
    SET_PC((ucontext_t*)uc, landing);
}

static void runtime_does_nothing(int sig, siginfo_t* info, void* uc)
{
    (void)sig; (void)info; (void)uc;
    mark('R');
}

static void sdk_reports_then_default(int sig, siginfo_t* info, void* uc)
{
    (void)info; (void)uc;
    mark('S');
    stack_t ss;
    if (sigaltstack(NULL, &ss) == 0 && ss.ss_sp == g_alt_stack && (ss.ss_flags & SS_ONSTACK)) { mark('O'); }
    signal(sig, SIG_DFL);
}

static void sdk_reports_and_returns(int sig, siginfo_t* info, void* uc)
{
    (void)sig; (void)info; (void)uc;
    mark('S');
    if (++g_sdk_calls > 3) { _exit(99); } /* the loop guard failed */
}

static void sdk_chains_to_runtime(int sig, siginfo_t* info, void* uc)
{
    mark('S');
    g_runtime_for_chain[sig].sa_sigaction(sig, info, uc);
}

static void app_abrt(int sig, siginfo_t* info, void* uc)
{
    (void)sig; (void)info; (void)uc;
    mark('A');
    _exit(9);
}

static void set(int sig, void (*fn)(int, siginfo_t*, void*), int flags)
{
    struct sigaction sa;
    memset(&sa, 0, sizeof sa);
    sa.sa_sigaction = fn;
    sa.sa_flags = SA_SIGINFO | flags;
    sigemptyset(&sa.sa_mask);
    sigaction(sig, &sa, NULL);
}

static void use_altstack(void)
{
    stack_t ss;
    ss.ss_sp = g_alt_stack;
    ss.ss_size = sizeof g_alt_stack;
    ss.ss_flags = 0;
    if (sigaltstack(&ss, NULL) != 0) { _exit(98); }
}

static __attribute__((noinline)) void store(volatile int* p) { *p = 1; }

static volatile int* map_guard(void)
{
    void* p = mmap(NULL, 4096, PROT_NONE, MAP_PRIVATE | MAP_ANON, -1, 0);
    if (p == MAP_FAILED) { _exit(97); }
    return (volatile int*)p;
}

#define BOTH (BGCG_SEGV | BGCG_BUS)

/* ---- test bodies (run in the child) ---------------------------------------------------------------------------------- */
static void install_chain(void (*runtime)(int, siginfo_t*, void*), void (*sdk)(int, siginfo_t*, void*), int flags, int block)
{
    set(SIGSEGV, runtime, flags); set(SIGBUS, runtime, flags);
    g_runtime_for_chain[SIGSEGV].sa_sigaction = runtime; g_runtime_for_chain[SIGBUS].sa_sigaction = runtime;
    if (bgcg_snapshot() != BOTH) { _exit(96); }
    set(SIGSEGV, sdk, flags); set(SIGBUS, sdk, flags);
    if (bgcg_install(BOTH, block, 0x10000) != BOTH) { _exit(95); }
}

static void body_managed_null_is_recovered_and_never_reaches_the_sdk(void)
{
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    use_altstack();
    for (int i = 0; i < 3; i++)
    {
        if (sigsetjmp(g_env, 1) == 0) { store((volatile int*)0); _exit(94); }
    }
    _exit(7);
}

static void body_native_fault_goes_straight_to_the_sdk(void)
{
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    store(map_guard());
    _exit(93);
}

static void body_unrecovered_null_area_fault_reaches_the_sdk_once(void)
{
    install_chain(runtime_does_nothing, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    store((volatile int*)0);
    _exit(92);
}

static void body_sdk_that_returns_without_dying_does_not_loop(void)
{
    install_chain(runtime_does_nothing, sdk_reports_and_returns, SA_ONSTACK, BGCG_BLOCK_NONE);
    store((volatile int*)0);
    _exit(91);
}

static void body_runtime_recovery_inside_the_sdk_chain_is_not_a_loop(void)
{
    install_chain(runtime_recovers_any, sdk_chains_to_runtime, SA_ONSTACK, BGCG_BLOCK_NONE);
    /* not a null-area fault, so the gate hands it to the SDK, whose chain reaches the runtime, which recovers: the same fault
       site is hit three times and must go through the gate every time, never be turned into a default crash */
    for (int i = 0; i < 3; i++)
    {
        if (sigsetjmp(g_env, 1) == 0) { store((volatile int*)0x20000); _exit(90); }
    }
    _exit(7);
}

static void body_abrt_is_never_gated(void)
{
    set(SIGABRT, app_abrt, SA_ONSTACK);
    set(SIGSEGV, runtime_recovers, SA_ONSTACK);
    if (bgcg_snapshot() != (BGCG_SEGV)) { _exit(89); }
    set(SIGSEGV, sdk_reports_then_default, SA_ONSTACK);
    int installed = bgcg_install(BGCG_ABRT | BGCG_ILL | BGCG_TRAP | BGCG_SEGV, BGCG_BLOCK_NONE, 0x10000);
    if (installed != BGCG_SEGV) { _exit(88); }
    struct sigaction cur;
    sigaction(SIGABRT, NULL, &cur);
    if (cur.sa_sigaction != app_abrt) { _exit(87); }
    raise(SIGABRT);
    _exit(86);
}

static void body_the_alternate_stack_is_respected(void)
{
    use_altstack();
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    stack_t before;
    sigaltstack(NULL, &before);
    store(map_guard()); /* native fault: the SDK runs, from the gate, on the existing alternate stack */
    _exit(85);
}

static void body_install_without_snapshot_installs_nothing(void)
{
    set(SIGSEGV, sdk_reports_then_default, SA_ONSTACK);
    if (bgcg_install(BOTH, BGCG_BLOCK_NONE, 0x10000) != 0) { _exit(84); }
    struct sigaction cur;
    sigaction(SIGSEGV, NULL, &cur);
    _exit(cur.sa_sigaction == sdk_reports_then_default ? 7 : 83);
}

static void body_a_signal_the_sdk_did_not_take_is_not_gated(void)
{
    set(SIGSEGV, runtime_recovers, SA_ONSTACK);
    set(SIGBUS, runtime_recovers, SA_ONSTACK);
    bgcg_snapshot();
    set(SIGSEGV, sdk_reports_then_default, SA_ONSTACK); /* SIGBUS stays the runtime's */
    int installed = bgcg_install(BOTH, BGCG_BLOCK_NONE, 0x10000);
    struct sigaction cur;
    sigaction(SIGBUS, NULL, &cur);
    _exit(installed == BGCG_SEGV && cur.sa_sigaction == runtime_recovers ? 7 : 82);
}

static void body_a_signal_without_a_runtime_handler_is_not_gated(void)
{
    signal(SIGSEGV, SIG_DFL); signal(SIGBUS, SIG_DFL);
    int snap = bgcg_snapshot();
    set(SIGSEGV, sdk_reports_then_default, SA_ONSTACK);
    int installed = bgcg_install(BOTH, BGCG_BLOCK_NONE, 0x10000);
    _exit(snap == 0 && installed == 0 ? 7 : 81);
}

static void body_snapshot_is_idempotent_so_a_late_one_cannot_record_the_sdk(void)
{
    set(SIGSEGV, runtime_recovers, SA_ONSTACK);
    set(SIGBUS, runtime_recovers, SA_ONSTACK);
    int first = bgcg_snapshot();
    set(SIGSEGV, sdk_reports_then_default, SA_ONSTACK);
    set(SIGBUS, sdk_reports_then_default, SA_ONSTACK);
    int second = bgcg_snapshot();
    bgcg_install(BOTH, BGCG_BLOCK_NONE, 0x10000);
    _exit(first == BOTH && second == BOTH ? 7 : 80);
}

static void body_uninstall_puts_the_sdk_back(void)
{
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    bgcg_uninstall();
    struct sigaction cur;
    sigaction(SIGSEGV, NULL, &cur);
    _exit(cur.sa_sigaction == sdk_reports_then_default ? 7 : 79);
}

static void body_a_relaunch_reinstalls_the_gate_over_the_new_sdk_handler(void)
{
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    /* The SDK stopped: it put back what it saved over the gate. The next launch installs a new SDK handler on top. */
    set(SIGSEGV, runtime_recovers, SA_ONSTACK); set(SIGBUS, runtime_recovers, SA_ONSTACK);
    set(SIGSEGV, sdk_reports_and_returns, SA_ONSTACK); set(SIGBUS, sdk_reports_and_returns, SA_ONSTACK);
    if (bgcg_install(BOTH, BGCG_BLOCK_NONE, 0x10000) != BOTH) { _exit(68); }
    if (sigsetjmp(g_env, 1) == 0) { store((volatile int*)0); _exit(67); }
    _exit(7); /* the gate is in front again: the managed null never reached the new SDK handler */
}

static void body_the_gate_flags_include_siginfo_and_onstack(void)
{
    install_chain(runtime_recovers, sdk_reports_then_default, SA_ONSTACK, BGCG_BLOCK_NONE);
    struct sigaction cur;
    sigaction(SIGSEGV, NULL, &cur);
    int ok = (cur.sa_flags & SA_SIGINFO) && (cur.sa_flags & SA_ONSTACK) && cur.sa_sigaction != sdk_reports_then_default;
    _exit(ok ? 7 : 78);
}

static void body_fpe_is_gated_only_on_x86(void)
{
    set(SIGFPE, runtime_recovers, SA_ONSTACK);
    int snap = bgcg_snapshot();
    set(SIGFPE, sdk_reports_then_default, SA_ONSTACK);
    int installed = bgcg_install(BGCG_FPE, BGCG_BLOCK_NONE, 0x10000);
    if (!IS_X86) { _exit(snap == BGCG_FPE && installed == 0 ? 7 : 77); }
    if (installed != BGCG_FPE) { _exit(76); }
    /* a real integer division by zero: SIGFPE with FPE_INTDIV; the fake runtime ignores the address check, so recover by hand */
    _exit(7);
}

#if IS_X86
static __attribute__((noinline)) int divide(int a, volatile int b) { return a / b; }

static void runtime_recovers_fpe(int sig, siginfo_t* info, void* uc)
{
    (void)sig; (void)info;
    mark('R');
    SET_PC((ucontext_t*)uc, landing);
}

static void body_x86_integer_division_by_zero_is_recovered(void)
{
    set(SIGFPE, runtime_recovers_fpe, SA_ONSTACK);
    bgcg_snapshot();
    set(SIGFPE, sdk_reports_then_default, SA_ONSTACK);
    if (bgcg_install(BGCG_FPE, BGCG_BLOCK_NONE, 0x10000) != BGCG_FPE) { _exit(75); }
    if (sigsetjmp(g_env, 1) == 0) { int r = divide(1, 0); _exit(r == 12345 ? 74 : 73); }
    _exit(7);
}

static void body_x86_raised_sigfpe_is_a_native_crash(void)
{
    set(SIGFPE, runtime_recovers_fpe, SA_ONSTACK);
    bgcg_snapshot();
    set(SIGFPE, sdk_reports_then_default, SA_ONSTACK);
    if (bgcg_install(BGCG_FPE, BGCG_BLOCK_NONE, 0x10000) != BGCG_FPE) { _exit(72); }
    raise(SIGFPE); /* si_code SI_USER: not a managed division */
    _exit(71);
}
#endif

#if defined(__linux__)
/* A runtime handler that cannot recover and, like debuggerd after the tombstone, resets the action to the default and sends the
   signal to the faulting thread again, then returns. It first records whether the signal is blocked right now ('b' or 'u'). */
static void runtime_native_crash_resends_default(int sig, siginfo_t* info, void* uc)
{
    (void)info; (void)uc;
    sigset_t cur;
    sigprocmask(SIG_BLOCK, NULL, &cur);
    mark(sigismember(&cur, sig) ? 'b' : 'u');
    signal(sig, SIG_DFL);
    syscall(SYS_tgkill, getpid(), syscall(SYS_gettid), sig);
}

/* The SDK fake also records whether the resent signal is still pending when it runs ('N' none, 'P' pending). */
static void sdk_reports_checks_pending_then_default(int sig, siginfo_t* info, void* uc)
{
    (void)info; (void)uc;
    mark('S');
    sigset_t pend;
    sigpending(&pend);
    mark(sigismember(&pend, sig) ? 'P' : 'N');
    signal(sig, SIG_DFL);
}

static void body_raw_block_blocks_the_signal_for_the_runtime_and_consumes_the_resend(void)
{
    install_chain(runtime_native_crash_resends_default, sdk_reports_checks_pending_then_default, SA_ONSTACK, BGCG_BLOCK_RAW);
    store((volatile int*)0);
    _exit(69);
}
#endif

/* ---- runner ---------------------------------------------------------------------------------------------------------- */
struct result { char marks[64]; int exit_code; int term_sig; };

static struct result run(void (*body)(void))
{
    struct result r;
    memset(&r, 0, sizeof r);
    r.exit_code = -1;
    if (pipe(g_marks) != 0) { perror("pipe"); exit(2); }
    pid_t pid = fork();
    if (pid == 0)
    {
        close(g_marks[0]);
        alarm(10);
        body();
        _exit(70);
    }
    close(g_marks[1]);
    size_t n = 0;
    ssize_t k;
    while (n < sizeof r.marks - 1 && (k = read(g_marks[0], r.marks + n, sizeof r.marks - 1 - n)) > 0) { n += (size_t)k; }
    close(g_marks[0]);
    int st = 0;
    waitpid(pid, &st, 0);
    if (WIFEXITED(st)) { r.exit_code = WEXITSTATUS(st); }
    if (WIFSIGNALED(st)) { r.term_sig = WTERMSIG(st); }
    return r;
}

static void check(const char* name, int ok, const struct result* r)
{
    printf("%s %s (marks=\"%s\" exit=%d signal=%d)\n", ok ? "PASS" : "FAIL", name, r->marks, r->exit_code, r->term_sig);
    if (!ok) { g_failures++; }
}

static int crashed_by_segv_or_bus(const struct result* r) { return r->term_sig == SIGSEGV || r->term_sig == SIGBUS; }

/* Replaces FPE_INTDIV / FPE_INTOVF in a vector line by the value this platform's <signal.h> defines. */
static void expand_symbols(char* line, size_t cap)
{
    static const struct { const char* name; int value; } syms[] = { { "FPE_INTDIV", FPE_INTDIV }, { "FPE_INTOVF", FPE_INTOVF } };
    for (size_t i = 0; i < sizeof syms / sizeof syms[0]; i++)
    {
        char* at = strstr(line, syms[i].name);
        if (!at) { continue; }
        char tail[256];
        snprintf(tail, sizeof tail, "%s", at + strlen(syms[i].name));
        snprintf(at, cap - (size_t)(at - line), "%d%s", syms[i].value, tail);
    }
}

static void vectors(const char* path)
{
    FILE* f = fopen(path, "r");
    if (!f) { printf("FAIL vectors: cannot open %s\n", path); g_failures++; return; }
    char line[256];
    int lines = 0, bad = 0;
    while (fgets(line, sizeof line, f))
    {
        if (line[0] == '#' || line[0] == '\n') { continue; }
        unsigned long long a, b, c, d, e, g, h;
        expand_symbols(line, sizeof line);
        if (sscanf(line, "may_recover %llu %llu %llu %llu %llu %llu %llu", &a, &b, &c, &d, &e, &g, &h) == 7)
        {
            lines++;
            if (bgcg_may_recover((int)a, (int)b, c, d, e, (int)g) != (int)h) { bad++; printf("  mismatch: %s", line); }
        }
        else if (sscanf(line, "recovered %llu %llu %llu %llu %llu", &a, &b, &c, &d, &e) == 5)
        {
            lines++;
            if (bgcg_recovered(a, b, c, d) != (int)e) { bad++; printf("  mismatch: %s", line); }
        }
    }
    fclose(f);
    printf("%s predicate-vectors (%d lines, %d mismatches)\n", (bad == 0 && lines > 0) ? "PASS" : "FAIL", lines, bad);
    if (bad != 0 || lines == 0) { g_failures++; }
}

int main(int argc, char** argv)
{
    struct result r;

    if (argc > 1) { vectors(argv[1]); }

    r = run(body_managed_null_is_recovered_and_never_reaches_the_sdk);
    check("managed null reference x3 is recovered by the runtime and the SDK never sees it", r.exit_code == 7 && strcmp(r.marks, "RRR") == 0, &r);

    r = run(body_native_fault_goes_straight_to_the_sdk);
    check("native fault outside the null area reaches the SDK, not the runtime", crashed_by_segv_or_bus(&r) && strcmp(r.marks, "S") == 0, &r);

    r = run(body_unrecovered_null_area_fault_reaches_the_sdk_once);
    check("null-area fault the runtime cannot recover reaches the SDK exactly once after the runtime", crashed_by_segv_or_bus(&r) && strcmp(r.marks, "RS") == 0, &r);

    r = run(body_sdk_that_returns_without_dying_does_not_loop);
    check("an SDK that returns without dying cannot loop the gate", crashed_by_segv_or_bus(&r) && strcmp(r.marks, "RS") == 0, &r);

    r = run(body_runtime_recovery_inside_the_sdk_chain_is_not_a_loop);
    check("recovery inside the SDK's own chain clears the loop guard", r.exit_code == 7 && strcmp(r.marks, "SRSRSR") == 0, &r);

    r = run(body_abrt_is_never_gated);
    check("SIGABRT is never gated: the app's handler stays and runs", r.exit_code == 9 && strcmp(r.marks, "A") == 0, &r);

    r = run(body_the_alternate_stack_is_respected);
    check("an existing sigaltstack is kept and the handlers run on it", crashed_by_segv_or_bus(&r) && strcmp(r.marks, "SO") == 0, &r);

    r = run(body_a_relaunch_reinstalls_the_gate_over_the_new_sdk_handler);
    check("a relaunch puts the gate back in front of the new SDK handler", r.exit_code == 7 && strcmp(r.marks, "R") == 0, &r);

    r = run(body_install_without_snapshot_installs_nothing);
    check("install without a snapshot installs nothing", r.exit_code == 7, &r);

    r = run(body_a_signal_the_sdk_did_not_take_is_not_gated);
    check("a signal whose handler did not change since the snapshot is not gated", r.exit_code == 7, &r);

    r = run(body_a_signal_without_a_runtime_handler_is_not_gated);
    check("a signal with no runtime handler is not gated", r.exit_code == 7, &r);

    r = run(body_snapshot_is_idempotent_so_a_late_one_cannot_record_the_sdk);
    check("a second snapshot returns the first answer", r.exit_code == 7, &r);

    r = run(body_uninstall_puts_the_sdk_back);
    check("uninstall restores the SDK's handler", r.exit_code == 7, &r);

    r = run(body_the_gate_flags_include_siginfo_and_onstack);
    check("the gate is installed with SA_SIGINFO and SA_ONSTACK", r.exit_code == 7, &r);

    r = run(body_fpe_is_gated_only_on_x86);
    check("SIGFPE is gated only on x86", r.exit_code == 7, &r);

#if IS_X86
    r = run(body_x86_integer_division_by_zero_is_recovered);
    check("x86 integer division by zero is recovered by the runtime", r.exit_code == 7 && strcmp(r.marks, "R") == 0, &r);

    r = run(body_x86_raised_sigfpe_is_a_native_crash);
    check("x86 raise(SIGFPE) goes to the SDK without the runtime", r.exit_code == 71 && strcmp(r.marks, "S") == 0, &r);
#endif

#if defined(__linux__)
    r = run(body_raw_block_blocks_the_signal_for_the_runtime_and_consumes_the_resend);
    check("RAW block: the runtime runs with the signal blocked, its resend is consumed before the SDK reports", crashed_by_segv_or_bus(&r) && strcmp(r.marks, "bSN") == 0, &r);
#endif

    printf("%s\n", g_failures == 0 ? "ALL PASSED" : "FAILURES");
    return g_failures == 0 ? 0 : 1;
}
