#pragma once
#include "wheel.h"
struct controls {
    struct encoder enc;
    struct middle keys[3];
    unsigned buttons;
    int scroll;
    bool armed, dirty;
    int64_t refresh;
};
static inline void sample(struct controls *c,int raw,int ab,int64_t now){
    int step=route_detent(wheel_step(&c->enc,ab));
    if(step!=2 && c->scroll+step>=-127 && c->scroll+step<=127)
        c->scroll+=step;
    if(!c->armed){
        if(!raw) c->armed=true;
        return;
    }
    for(int n=0;n<3;n++){
        if(middle_change(&c->keys[n],(raw>>n)&1,now)){
            c->buttons ^= 1u<<n;
            c->dirty=true;
        }
    }
}
static inline bool add_controls(struct controls *c,uint8_t *p,int64_t now){
    if(!c->dirty && !c->scroll && !p[1] && !p[2] && now<c->refresh) return false;
    p[0]=c->buttons;
    p[3]=(uint8_t)c->scroll;
    return true;
}
static inline void queued(struct controls *c,int64_t now){
    c->refresh=now+(c->dirty || c->buttons ? 15 : 500);
    c->dirty=false;
    c->scroll=0;
}
