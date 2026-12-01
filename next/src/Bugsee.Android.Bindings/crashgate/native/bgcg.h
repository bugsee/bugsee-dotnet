/* Bugsee .NET native crash gate. See docs/facade/p7-crashgate.md. The only signal code of the module; plain C ABI, no JNI.
 *
 * Privacy: this library writes no log line, builds no text and keeps no value from a fault except program counter and stack
 * pointer for the duration of one handler call.
 */
#ifndef BGCG_H
#define BGCG_H

#include <stddef.h>

#ifdef __cplusplus
extern "C" {
#endif

#define BGCG_API __attribute__((visibility("default")))

/* Bit values of the native SDKs' crash-signal option (the same as BugseePlugin.Internal.Options.CrashSignals). */
#define BGCG_ABRT 1
#define BGCG_SEGV 2
#define BGCG_BUS 4
#define BGCG_ILL 8
#define BGCG_FPE 16
#define BGCG_TRAP 32

#define BGCG_BLOCK_NONE 0
#define BGCG_BLOCK_RAW 1 /* raw rt_sigprocmask syscall (Android, API >= 26); ignored where it does not exist */

/* Before the native SDK launches: remember the current handlers of SIGSEGV, SIGBUS, SIGFPE as "the runtime's".
 * Returns the BGCG_* bits that have a real handler to forward to. Idempotent: a second call returns the first answer
 * and changes nothing (a second snapshot after the launch would record the SDK as the runtime). */
BGCG_API int bgcg_snapshot(void);

/* After the SDK launched: put the gate on top of the SDK's handler for each requested signal. Only BGCG_SEGV, BGCG_BUS and
 * (x86/x86_64 only) BGCG_FPE are ever installed, whatever is asked; SIGABRT is never gated. A signal is skipped when it had
 * no runtime handler at snapshot time or when its handler did not change since (the SDK did not take it).
 * null_limit: fault addresses below it count as a possible managed null reference. Returns the BGCG_* bits installed. */
BGCG_API int bgcg_install(int signals, int block_mode, size_t null_limit);

/* Puts the SDK's handlers back, for each signal whose handler is still the gate. */
BGCG_API void bgcg_uninstall(void);

/* Pure decision helpers, exported so the host harness and the managed tests check the same table
 * (tests/predicate-vectors.txt). Mirrors BugseePlugin.Internal.Crash.ForwardFirstPredicate and RecoveryCheck. */
BGCG_API int bgcg_may_recover(int sig, int si_code, unsigned long long fault_addr, unsigned long long ip,
                              unsigned long long null_limit, int is_x86);
BGCG_API int bgcg_recovered(unsigned long long ip0, unsigned long long sp0, unsigned long long ip1, unsigned long long sp1);

#ifdef __cplusplus
}
#endif

#endif
