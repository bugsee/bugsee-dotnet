#include "bgcg.h"

int bgcg_snapshot(void) { return 0; }
int bgcg_install(int signals, int block_mode, size_t null_limit) { (void)signals; (void)block_mode; (void)null_limit; return 0; }
void bgcg_uninstall(void) {}
int bgcg_may_recover(int sig, int si_code, unsigned long long fault_addr, unsigned long long ip, unsigned long long null_limit, int is_x86)
{
    (void)sig; (void)si_code; (void)fault_addr; (void)ip; (void)null_limit; (void)is_x86;
    return 0;
}
int bgcg_recovered(unsigned long long ip0, unsigned long long sp0, unsigned long long ip1, unsigned long long sp1)
{
    (void)ip0; (void)sp0; (void)ip1; (void)sp1;
    return 0;
}
