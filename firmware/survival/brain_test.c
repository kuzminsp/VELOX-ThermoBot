/* SPDX-License-Identifier: MIT OR Apache-2.0 */
#include <assert.h>
#include "brain.h"
int main(void){
    struct brain b,c;int x[8]={100,-32,20,0,127,-16,0,0};
    brain_reset(&b);brain_reset(&c);
    assert(sizeof(b)==32*(BRAIN_N+1)+2*BRAIN_N+12);
    brain_encode(&b,x,1);brain_encode(&c,x,0);
    for(int i=0;i<BRAIN_N;i++)assert(b.h[i]==c.h[i]);
    brain_encode(&b,x,1);brain_encode(&c,x,0);
    int different=0;for(int i=0;i<BRAIN_N;i++)different+=b.h[i]!=c.h[i];
    assert(different>0);
    brain_train(&b,3,64,1,0);
    assert(b.updates==1&&b.nonzero>0&&b.w[3][BRAIN_N]==8&&brain_q(&b,3,1)>0);
    for(int i=0;i<1000;i++)brain_train(&b,3,256,1,0);
    for(int i=0;i<BRAIN_F;i++)assert(b.w[3][i]>=-512&&b.w[3][i]<=512);
    unsigned int rng=0xabc12345u;
    for(int trial=0;trial<256;trial++){
        for(unsigned int i=0;i<BRAIN_N;i++){rng=brain_rng(rng);b.h[i]=(signed char)((int)(rng%255u)-127);}
        for(unsigned int a=0;a<16;a++)for(unsigned int i=0;i<BRAIN_F;i++){
            rng=brain_rng(rng);b.w[a][i]=(short)((int)(rng%1025u)-512);
        }
        int scores[16];brain_scores(&b,scores);
        for(unsigned int a=0;a<16;a++)assert(scores[a]==brain_q(&b,a,0));
        assert(brain_score_best(scores,rng)==brain_best(&b,rng));
        unsigned int action=rng&15u;int future=scores[brain_score_best(scores,rng)];
        c=b;
        brain_train(&b,action,17,0,rng);brain_update(&c,action,17,future);
        scores[action]=brain_q(&c,action,0);
        for(unsigned int a=0;a<16;a++){
            assert(scores[a]==brain_q(&c,a,0));
            for(unsigned int i=0;i<BRAIN_F;i++)assert(b.w[a][i]==c.w[a][i]);
        }
        assert(brain_score_best(scores,rng)==brain_best(&c,rng));
    }
    return 0;
}
