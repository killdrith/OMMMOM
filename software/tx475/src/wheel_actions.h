#pragma once
// Keep adjacent detents separate so identical shortcuts get a key-up between taps.
struct wheel_events {
    uint8_t slots[32];
    unsigned front,count;
};
static struct wheel_events pending_wheel;
static int route_detent(int step){
    if(step!=1 && step!=-1)return 0;
    unsigned slot=step>0?WHEEL_UP:WHEEL_DOWN;
    const uint8_t *a=programs[slot];
    if(!a)return step;
    if(le16(a+1) && pending_wheel.count<sizeof pending_wheel.slots){
        unsigned tail=(pending_wheel.front+pending_wheel.count)%sizeof pending_wheel.slots;
        pending_wheel.slots[tail]=slot;
        pending_wheel.count++;
    }
    return 0;
}
static uint16_t wheel_inputs(unsigned *buttons){
    uint16_t mask=0;
    if(programs[MIDDLE_CLICK] && (*buttons&4)){
        *buttons&=~4u;
        mask|=1u<<MIDDLE_CLICK;
    }
    if(pending_wheel.count && !player[WHEEL_UP].running && !player[WHEEL_DOWN].running){
        unsigned slot=pending_wheel.slots[pending_wheel.front];
        if(!player[slot].was){
            mask|=1u<<slot;
            pending_wheel.front=(pending_wheel.front+1)%sizeof pending_wheel.slots;
            pending_wheel.count--;
        }
    }
    return mask;
}
