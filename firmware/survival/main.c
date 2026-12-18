/* SPDX-License-Identifier: MIT OR Apache-2.0 */
#include "brain.h"
typedef unsigned int u32;
#define MMIO(a) (*(volatile u32 *)(a))
#ifndef MODE
#define MODE 0
#endif
/* ABI: 64-byte report at 0x20000000, size-dependent neural state,
 * Packed health (high 16) and energy (low 16) at 0x200003fc, external virtual sensor.
 * 0..65535 energy units, host updates before first instruction and between chunks.
 */
struct report {
    u32 magic,mode,epochs,temp,range,energy,action,rng,updates,weight_changes,clipped;
    int reward;
    u32 explore,exploit,terminal,reserved;
};
__attribute__((section(".report"))) volatile struct report report;
#if MODE == 2 || MODE == 3 || (MODE >= 5 && MODE <= 7)
__attribute__((section(".brain"))) volatile struct brain brain;
#endif
__attribute__((section(".energy"))) volatile u32 energy_sensor;
#if MODE == 1
/* 18 observations x 16 actions, separate tabular control, no neural state. */
__attribute__((section(".table"))) volatile short table[18][16];
#endif
static u32 sample(u32 channel){
    MMIO(0x40012434)=channel;MMIO(0x40012408)=0x00400001;
    return MMIO(0x4001244c)&1023u;
}
static int deficit(u32 t){return t<471?471-(int)t:t>511?(int)t-511:0;}
static int risk(u32 d){return d<154?154-(int)d:0;}
static int reward(u32 t,u32 d,u32 e,u32 olde,int dh){
    /* Life reward + comfort bonus - energy loss - proximity penalty.
     * No temperature-to-action rule; energy loss obtained from virtual sensor.
     * Terminal reward on zero energy if observed before host power cut. */
    int loss=(int)olde-(int)e;if(loss<0)loss=0;
    return brain_clip(2+(deficit(t)==0?12:0)+brain_clip(dh/8,-96,24)-loss/8-risk(d)/16-(e==0?128:0),-256,64);
}
static u32 state_id(u32 t,int dt,u32 d){
    u32 zone=t<471?0:t>511?2:1;
    return ((zone*3u+(dt<0?0u:dt>0?2u:1u))<<1)|(d<154);
}
#if MODE == 1
static u32 table_best(u32 s,u32 rng){
    u32 best=(rng>>8)&15u;
    for(u32 i=1;i<16;i++){u32 a=(i+((rng>>8)&15u))&15u;if(table[s][a]>table[s][best])best=a;}
    return best;
}
#endif
#define CNT MMIO(0x40000024)
#define COMPUTE_TICKS 24576u
#define PWM_TICKS 16384u
#define EPOCH_TICKS (COMPUTE_TICKS+PWM_TICKS)
/* Fixed report ABI; separate audit state in unused SRAM below mailbox. */
struct timing_report {u32 magic,period,compute_limit,max_compute,completed,expected_left,expected_right;};
__attribute__((section(".timing"))) volatile struct timing_report timing;
static void wait_until(u32 deadline){while(((CNT-deadline)&65535u)>=32768u){}}
static void emit(u32 a,u32 b,u32 start){
    u32 base=(start+COMPUTE_TICKS)&65535u;
    for(u32 i=0;i<32;i++){
        wait_until(base);MMIO(0x40011010)=(a?2u:0u)|(b?16u:0u);
        if(a<=b){if(a){wait_until((base+(a<<5))&65535u);MMIO(0x40011014)=2u;}
            if(b){wait_until((base+(b<<5))&65535u);MMIO(0x40011014)=16u;}}
        else{if(b){wait_until((base+(b<<5))&65535u);MMIO(0x40011014)=16u;}
            if(a){wait_until((base+(a<<5))&65535u);MMIO(0x40011014)=2u;}}
        base=(base+512u)&65535u;
    }
    wait_until(base);
}
static u32 motor(u32 a){return a==0?0:a==1?5:a==2?10:15;}
void main(void){
    MMIO(0x40021018)|=0x210u;
    MMIO(0x40011000)=(MMIO(0x40011000)&~0x000f00f0u)|0x00030030u;
    MMIO(0x40011014)=18u;
    report.magic=0x53555256u;report.mode=MODE;report.epochs=report.updates=report.weight_changes=report.clipped=0;
    report.explore=report.exploit=report.terminal=report.reserved=0;
    timing.magic=0x54494d32u;timing.period=EPOCH_TICKS;timing.compute_limit=COMPUTE_TICKS;
    timing.max_compute=timing.completed=timing.expected_left=timing.expected_right=0;
    report.temp=report.range=report.energy=report.action=0;report.reward=0;report.rng=0x12345678u;
#if MODE == 2 || MODE == 3 || (MODE >= 5 && MODE <= 7)
    brain_reset(&brain);
#endif
#if MODE == 1
    for(u32 s=0;s<18;s++)for(u32 a=0;a<16;a++)table[s][a]=0;
#endif
    MMIO(0x4002101c)|=1u;MMIO(0x40000000)=0;MMIO(0x40000028)=0;
    MMIO(0x4000002c)=65535;MMIO(0x40000014)=1;MMIO(0x40000000)=1;
    u32 start=CNT,pt=0,pd=0,pe=0,ph=0,pa=0,ps=0;
    for(;;){
        u32 t=sample(0),d=sample(1),packed=energy_sensor,e=packed&65535u,h=packed>>16;
        int dt=report.epochs?(int)t-(int)pt:0,dd=report.epochs?(int)d-(int)pd:0;
        /* Health replaces delta-energy as a neural input. */
        report.rng=brain_rng(report.rng);
        u32 rng=report.rng;
        u32 s=state_id(t,dt,d);
        int r=report.epochs?reward(t,d,e,pe,(int)h-(int)ph):0;
#if MODE == 2 || MODE == 3 || (MODE >= 5 && MODE <= 7)
        int x[8]={((int)t-512)/4,brain_clip(dt*4,-127,127),((int)d-512)/4,
            brain_clip(dd*2,-127,127),((int)e-32768)/256,
            ((int)h-32768)/256,(int)(pa&3u)*64-96,(int)(pa>>2)*64-96};
        brain_encode(&brain,x,MODE!=2);
        int scores[16];brain_scores(&brain,scores);
        if(report.epochs){
            int future=e?scores[brain_score_best(scores,rng)]:0;
            brain_update(&brain,pa,r,future);
            scores[pa]=brain_q(&brain,pa,0);
        }
        report.updates=brain.updates;report.weight_changes=brain.nonzero;report.clipped=brain.clipped;
#elif MODE == 1
        if(report.epochs){
            int old=table[ps][pa],future=e?table[s][table_best(s,rng)]:0;
            int delta=(r+future*7/8-old)/4;
            if(!delta&&r+future*7/8!=old)delta=r+future*7/8>old?1:-1;
            int v=brain_clip(old+delta,-2048,2048);table[ps][pa]=(short)v;
            report.updates++;if(v!=old)report.weight_changes++;
        }
#endif
        report.temp=t;report.range=d;report.energy=e;report.reward=r;
        if(!e){report.terminal=1;MMIO(0x40011014)=18u;for(;;){}}
        u32 a=rng&15u;
#if MODE == 4
        a=0;
#elif MODE == 8
        a=report.epochs&15u;
#elif MODE == 0
        report.explore++;
#else
        /* Exploration schedule is based only on age, not desired motor actions.
         * Constant 25% in all other learners. Mode 7: 25%, 12.5%, 6.25%. */
        u32 mask=3;
#if MODE == 7
        if(report.epochs>=128)mask=7;
        if(report.epochs>=512)mask=15;
#endif
        if((rng>>16)&mask){
#if MODE == 1
            a=table_best(s,rng);
#else
            a=brain_score_best(scores,rng);
#endif
            report.exploit++;
        }else report.explore++;
#endif
        report.action=a;pt=t;pd=d;pe=e;ph=h;pa=a;ps=s;
        u32 elapsed=(CNT-start)&65535u;
        if(elapsed>timing.max_compute)timing.max_compute=elapsed;
        /* Leave margin for instrumentation and function entry before PWM. */
        if(elapsed>=COMPUTE_TICKS-128u){report.reserved++;MMIO(0x40011014)=18u;for(;;){}}
        u32 left=motor(a&3u),right=motor(a>>2);
        emit(left,right,start);
        /* Sum ideal high ticks only for completed epochs; host compares against
         * measured GPIO high ticks, accounting for at most one unfinished epoch. */
        timing.expected_left+=left<<10;timing.expected_right+=right<<10;
        timing.completed++;
        start=(start+EPOCH_TICKS)&65535u;report.epochs++;
    }
}
