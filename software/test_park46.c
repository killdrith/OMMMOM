#include <stdint.h>
#include <stdbool.h>
#include <assert.h>
#include <stdio.h>
int thumb_state,online=1,thumb_watch=1,wake_press,parking,pad_event,parked,activity,resume_pad;
int startup_attempts,tracking,streak,check,usb,irq,busy,shut,awake,ok=1,hf=1,pulls=2;
struct { unsigned IN; } pins={~0u};
#define NRF_P0 (&pins)
#define CLICK_MASK (1u<<20)
#define IN_BIT 22
#define atomic_get(p) (*(p))
#define atomic_set(p,x) (*(p)=x)
#define atomic_clear(p) (*(p)=0)
#define K_FOREVER -1
#define k_sem_reset(p) (*(p)=0)
#define k_sem_give(p) (*(p)=1)
#define plugged() usb
#define keypad_pending() irq
#define esb_suspend() busy
#define z_nrf_clock_control_get_onoff(x) ((struct onoff_manager*)1)
#define onoff_release(mgr) (--hf)
#define hf_acquire() (++hf,0)
#define k_msleep(x) ((void)0)
#define k_uptime_get() 100
#define axis_valid() ok
#define start_sensor() (awake++,ok)
#define wr(a,b) do {assert(a==0x3b && b==0xb6);shut++;} while(0)
#define nrf_gpio_cfg_default(x) do {if(x!=22)pulls--;}while(0)
#define nrf_gpio_cfg_input(x,y) do {if(x!=22)pulls++;}while(0)
void k_sem_take(int *sem,int t){
 assert(t==-1 && parking);
 if(sem==&wake_press)assert(hf==0 && !pulls && shut==awake+1);
}
#include "tx46/src/standby.h"
int main(void){
 usb=1;assert(!standby()&&!parking&&resume_pad);usb=0;
 busy=1;assert(!standby());busy=0;
 thumb_state=1;assert(!standby());thumb_state=0;
 irq=1;assert(!standby());irq=0;
 pins.IN=0;assert(!standby());pins.IN=~0u;
 assert(!shut);
 for(int i=0;i<100;i++)assert(standby()&&!parking&&hf==1&&pulls==2&&tracking&&streak==0);
 ok=0;assert(standby()&&!tracking&&streak==3&&check==110);
 puts("PASS simulated standby guards, clock and pull restoration, 100 cycles, sensor retry");
}
