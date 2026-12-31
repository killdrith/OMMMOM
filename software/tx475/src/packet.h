#pragma once
#include <stdint.h>
// Source matches hid-mouse receiver. Preserve fractions across samples.
static inline int8_t axis(int *carry,int delta)
{
    int total=*carry+delta;
    int units=total;
    *carry=0;
    return units>127?127:units < -127?-127:units;
}
static inline void encode(uint8_t data[8],int carry[2],int x,int y)
{
    data[0]=0;
    data[1]=(uint8_t)axis(&carry[0],x);
    data[2]=(uint8_t)axis(&carry[1],y);
    for(int i=3;i<8;i++) data[i]=0;
}


