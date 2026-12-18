/* SPDX-License-Identifier: MIT OR Apache-2.0 */
#include <assert.h>
#include "gate.h"
int main(void){
    struct gate_state g;gate_reset(&g);
    assert(!gate_allowed(&g));
    for(int i=0;i<5;i++)gate_observe(&g,0,1,32,32);
    assert(!gate_allowed(&g));
    gate_observe(&g,0,1,32,32);
    assert(gate_allowed(&g));
    gate_observe(&g,0,1,32,0);
    assert(gate_allowed(&g));
    gate_observe(&g,0,1,32,0);
    assert(!gate_allowed(&g));
    for(int i=0;i<20;i++)gate_observe(&g,0,1,32,32);
    assert(g.evidence==12&&gate_allowed(&g));
    gate_observe(&g,1,1,32,32);
    assert(g.cooldown==16&&!gate_allowed(&g));
    for(int i=0;i<16;i++)gate_observe(&g,0,1,32,32);
    assert(g.cooldown==0&&g.evidence==0&&!gate_allowed(&g));
    for(int i=0;i<6;i++)gate_observe(&g,0,1,32,32);
    assert(gate_allowed(&g));
    for(int i=0;i<10;i++)gate_observe(&g,0,0,0,0);
    assert(!gate_allowed(&g));
    return 0;
}
