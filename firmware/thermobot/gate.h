/* SPDX-License-Identifier: MIT OR Apache-2.0 */
#ifndef THERMOBOT_GATE_H
#define THERMOBOT_GATE_H
/* Three bounded bytes of working memory, not persistent experience.
 * Evidence from real transitions BEFORE fitting. No world flags.
 * Require accumulated better-than-persistence temperature predictions.
 * On a shock, suppress planning for 16 subsequent observations, then
 * rebuild evidence. Unmodelled and tied outcomes decay positive evidence.
 * A loss costs twice a win; hysteresis prevents rapid oscillation.
 */
struct gate_state {unsigned char cooldown,evidence,active;};
static inline void gate_reset(struct gate_state *g){
    g->cooldown=g->evidence=g->active=0;
}
static inline unsigned int gate_allowed(const struct gate_state *g){
    return g->active && !g->cooldown;
}
static inline void gate_observe(struct gate_state *g,unsigned int shock,
    unsigned int known,int prediction,int actual){
    if(shock){g->cooldown=16;g->evidence=0;g->active=0;return;}
    if(g->cooldown){g->cooldown--;return;}
    int err=actual-prediction;if(err<0)err=-err;
    int baseline=actual<0?-actual:actual;
    if(known && err<baseline){if(g->evidence<12)g->evidence++;}
    else if(known && err>baseline){g->evidence=g->evidence>=2?g->evidence-2:0;}
    else if(g->evidence)g->evidence--;
    if(g->evidence>=6)g->active=1;
    if(g->evidence<=2)g->active=0;
}
#endif
