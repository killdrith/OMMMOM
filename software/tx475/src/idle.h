#pragma once
#include <stdint.h>
static uint16_t idle_seconds[4];
static unsigned idle_stage(int64_t elapsed){
    unsigned stage=0;
    while(stage<4 && elapsed>=1000LL*idle_seconds[stage])stage++;
    return stage;
}
// Profile v1 stores four little-endian seconds after JSON, inside the metadata length.
static bool timings(const uint8_t *p,unsigned j,bool install){
    uint16_t values[4]={60,300,900,3600};
    if(le16(p+10)){
        if(le16(p+10)!=1 || j<10)return false;
        for(int i=0;i<4;i++){
            values[i]=le16(p+12+j-8+2*i);
            if(!values[i] || (i && values[i]<=values[i-1]))return false;
        }
    }
    if(install)memcpy(idle_seconds,values,sizeof values);
    return true;
}
