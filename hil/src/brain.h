/* SPDX-License-Identifier: MIT OR Apache-2.0 */
#ifndef VELOX_BRAIN_H
#define VELOX_BRAIN_H
#ifndef BRAIN_N
#define BRAIN_N 8
#endif
#define BRAIN_A 16
static unsigned char genes[8];
#define BRAIN_F (BRAIN_N+1)
#if BRAIN_N != 4 && BRAIN_N != 8 && BRAIN_N != 16
#error Unsupported brain size
#endif
/* Q values in integer reward units; features Q7, weights integer Q values.
 * Input/reservoir signs are deterministic pseudo-random, not trained.
 * Fixed sparse ring recurrence with leak; no multiply on RV32E.
 * Output training uses signed powers of two rather than a software multiply.
 */
struct brain {
    short w[BRAIN_A][BRAIN_F];
    signed char h[BRAIN_N],prev[BRAIN_N];
    unsigned int updates,nonzero,clipped;
};
static inline int brain_clip(int x,int lo,int hi){return x<lo?lo:x>hi?hi:x;}
static inline unsigned int brain_rng(unsigned int x){x^=x<<13;x^=x>>17;x^=x<<5;return x;}
static inline void brain_reset(volatile struct brain *b){
    for(unsigned int a=0;a<16;a++)for(unsigned int i=0;i<BRAIN_F;i++)b->w[a][i]=0;
    for(unsigned int i=0;i<BRAIN_N;i++)b->h[i]=b->prev[i]=0;
    b->updates=b->nonzero=b->clipped=0;
}
/* Bounded binary quantization: signed 0, 16, 32, 64 or 128. */
static inline int brain_product(int weight,int feature){
    int a=feature<0?-feature:feature;
    int v=a>=96?weight:a>=48?weight/2:a>=24?weight/4:a>=8?weight/8:0;
    return feature<0?-v:v;
}
static inline void brain_encode(volatile struct brain *b,const int x[8],unsigned int recurrent){
    int next[BRAIN_N];
    static const unsigned char signs[16]={0xdb,0xb4,0x92,0x39,0xf7,0xdd,0xd2,0xeb,0x84,0xbc,0xcd,0x81,0xbb,0x5c,0x59,0x74};
    for(unsigned int i=0;i<BRAIN_N;i++){
        int sum=0;
        for(unsigned int j=0;j<8;j++)sum+=(signs[i]&(1u<<j))?x[j]:-x[j];
        sum/=4;
        if(recurrent)sum+=b->h[(i+BRAIN_N-1u)&(BRAIN_N-1u)]*(int)genes[2]/4+b->h[i]*(int)genes[2]/8;
        next[i]=brain_clip(sum,-127,127);
    }
    for(unsigned int i=0;i<BRAIN_N;i++){b->prev[i]=b->h[i];b->h[i]=(signed char)next[i];}
}
static inline int brain_q(const volatile struct brain *b,unsigned int a,unsigned int previous){
    int q=b->w[a][BRAIN_N];
    for(unsigned int i=0;i<BRAIN_N;i++)q+=brain_product(b->w[a][i],previous?b->prev[i]:b->h[i]);
    return brain_clip(q,-2048,2048);
}
static inline unsigned int brain_best(const volatile struct brain *b,unsigned int rng){
    unsigned int best=(rng>>8)&15u;int q=brain_q(b,best,0);
    for(unsigned int i=1;i<16;i++){
        unsigned int a=(i+((rng>>8)&15u))&15u;int v=brain_q(b,a,0);
        if(v>q){q=v;best=a;}
    }
    return best;
}
/* Cache scores across TD update. Only preceding action's weights can change. */
static inline void brain_scores(const volatile struct brain *b,int scores[16]){
    int shift[BRAIN_N],negative[BRAIN_N];
    for(unsigned int i=0;i<BRAIN_N;i++){
        int v=b->h[i];negative[i]=v<0;int a=v<0?-v:v;
        shift[i]=a>=96?0:a>=48?1:a>=24?2:a>=8?3:4;
    }
    for(unsigned int a=0;a<16;a++){
        int q=b->w[a][BRAIN_N];
        for(unsigned int i=0;i<BRAIN_N;i++){
            int v=b->w[a][i],s=shift[i];
            if(s==4)continue;
            /* C division of signed weight truncates toward zero. */
            int mag=v<0?-v:v;mag>>=s;
            if((v<0)!=negative[i])mag=-mag;
            q+=mag;
        }
        scores[a]=brain_clip(q,-2048,2048);
    }
}
static inline unsigned int brain_score_best(const int scores[16],unsigned int rng){
    unsigned int best=(rng>>8)&15u;
    for(unsigned int i=1;i<16;i++){
        unsigned int a=(i+((rng>>8)&15u))&15u;
        if(scores[a]>scores[best])best=a;
    }
    return best;
}
static inline void brain_update(volatile struct brain *b,unsigned int action,int reward,int future){
    int error=brain_clip(reward+future*(12+genes[3])/16-brain_q(b,action,1),-256,256);
    int step=error/(1<<(5-genes[1]));
    if(!step&&error)step=error>0?1:-1;
    for(unsigned int i=0;i<BRAIN_F;i++){
        int delta=i==BRAIN_N?step:brain_product(step,b->prev[i]);
        int old=b->w[action][i],v=brain_clip(old+delta,-512,512);
        if(v!=old)b->nonzero++;
        if(v!=old+delta)b->clipped++;
        b->w[action][i]=(short)v;
    }
    b->updates++;
}
static inline void brain_train(volatile struct brain *b,unsigned int action,int reward,unsigned int terminal,unsigned int rng){
    brain_update(b,action,reward,terminal?0:brain_q(b,brain_best(b,rng),0));
}
#endif

