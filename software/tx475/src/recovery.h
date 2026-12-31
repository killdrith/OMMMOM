#pragma once
// Only the main loop owns SPI. Keep the first failing sample across retries.
struct fault {
    uint32_t number, at, idle;
    int target, axis, repeat, id, repeat_id, x, y, mot, post;
};
static struct fault history[4];
static uint32_t faults, resets, recovered, failed_resets;
static int64_t last_motion, check, last_config=-1;
static int streak;
static bool tracking;
static uint8_t id;
static int bad;

static int read_pair(uint8_t reg){
    int low=rd(reg);
    return low+256*rd(reg+1);
}
static void fault_sample(int64_t now,int axis){
    if(!streak){
        struct fault *f=&history[faults%4];
        faults++;
        f->number=faults;
        f->at=now;
        f->idle=now-last_motion;
        f->target=dpi;
        f->id=id;
        f->axis=axis;
        f->repeat_id=rd(0);
        f->repeat=rd(AXIS_REG);
        f->x=read_pair(0x48);
        f->y=read_pair(0x4a);
        f->mot=nrf_gpio_pin_read(MOT_N);
        f->post=-1;
    }
    streak++;
    tracking=false;
    check=now+10;
}
static void check_sensor(int64_t now){
    if(now<check)return;
    if(streak<3){
        id=rd(0);
        if(id==0x51 && axis_valid()){
            tracking=true;
            streak=0;
            check=now+100;
            return;
        }
        if(id!=0x51)bad++;
        fault_sample(now,id==0x51?axis_now:-1);
        struct fault *f=&history[(faults-1)%4];
        // Only attempt one direct repair per episode, after recording the fault.
        if(streak==1 && id==0x51 && f->repeat_id==0x51 && f->repeat!=AXIS_TARGET){
            wr(AXIS_REG,AXIS_TARGET);
            fixes++;
            f->post=rd(AXIS_REG);
        }
        if(streak<3)return;
    }
    // Inhibit movement until the complete setup (including active DPI) succeeds.
    resets++;
    if(start_sensor() && axis_valid()){
        recovered++;
        tracking=true;
        streak=0;
        id=0x51;
        check=k_uptime_get()+100;
    }else{
        failed_resets++;
        tracking=false;
        check=k_uptime_get()+2000;
    }
}
static void show_history(void){
    for(unsigned i=0;i<4;i++){
        const struct fault *f=&history[i];
        if(!f->number)continue;
        printk("FAULT #%u at_ms=%u since_motion_ms=%u id=%02x/%02x axis=%d/%d dpi=%d resXY=%d/%d MOTpin=%d postwrite=%d\n",
               f->number,f->at,f->idle,f->id,f->repeat_id,f->axis,f->repeat,
               f->target,f->x,f->y,f->mot,f->post);
    }
}

