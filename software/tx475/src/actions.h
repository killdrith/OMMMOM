#pragma once
#include <stdint.h>
#include <stdbool.h>
#include <string.h>
// Each slot has a type, step count, then 4-byte delay/down/up instructions.
struct play {uint8_t bits[18]; int pc; int64_t due;bool running,was;};
static struct play player[INPUT_COUNT];
static uint8_t previous[16];
static bool collect(uint16_t mask,int64_t now,uint8_t *out){
    uint8_t bits[18]={0};
    for(int i=0;i<INPUT_COUNT;i++){
        if(!programs[i])continue;
        struct play *p=&player[i];
        const volatile uint8_t *a=programs[i];
        bool down=!!(mask&(1<<i));
        if(down&&!p->was&&!p->running){
            p->running=true;p->pc=0;p->due=now;
        }
        p->was=down;
        if(!a[0]&&!down)p->running=false;
        if(p->running&&now>=p->due){
            int count=a[1]+256*a[2];
            if(count>1023)count=0;
            while(p->pc<count){
                const volatile uint8_t *inst=a+4+4*p->pc++;
                uint8_t op=inst[0],key=inst[1];
                if(op==0){p->due=now+inst[2]+256*inst[3]; break;}
                if(key<144){
                    if(op==1)p->bits[key/8]|=1u<<(key%8);
                    else p->bits[key/8]&=~(1u<<(key%8));
                }
            }
            if(p->pc>=count&&a[0]&&p->due<=now)p->running=false;
        }
        if(!p->running)memset(p->bits,0,sizeof(p->bits));
        for(int j=0;j<18;j++)bits[j]|=p->bits[j];
    }
    out[0]|=bits[15]&31;out[4]=bits[16];out[5]=bits[17];
    memset(out+6,0,10);
    int pos=6;
    for(int k=4;k<=115&&pos<16;k++)if(bits[k/8]&(1u<<(k%8)))out[pos++]=k;
    return previous[0]!=out[0]||memcmp(previous+4,out+4,12);
}
static bool extra_held(uint8_t *p){
    return p[4]||p[5]||p[6]||(p[0]&24);
}
