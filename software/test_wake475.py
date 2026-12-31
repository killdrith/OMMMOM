from pathlib import Path
import subprocess
def run(name,source):
    exe='tx475/'+name+'.exe'
    subprocess.run(['C:/msys64/ucrt64/bin/gcc.exe','-std=c11','-x','c','-','-o',exe],input=source,text=True,check=True)
    subprocess.run([exe],check=True)
bat=Path('tx475/src/battery.h').read_text()
test=Path('test_park46.c').read_text()
test=test.replace('unsigned IN;', 'unsigned IN, PIN_CNF[32];').replace('void k_sem_take',r"""
#define NRF_GPIO_PIN_PULLUP 3
#define NRF_GPIO_PIN_NOPULL 0
#define GPIO_PIN_CNF_PULL_Msk 3u
#define GPIO_PIN_CNF_PULL_Pos 0
#define GPIO_PIN_CNF_PULL_Pullup 3u
#define GPIO_PIN_CNF_SENSE_Msk 4u
#define GPIO_INT_EDGE_BOTH 4u
#define GPIO_INT_DISABLE 0
#define MOT_N 11
#define DEVICE_DT_GET(x) 0
struct { unsigned STATE,ENABLE; } hw;
#define NRF_RADIO (&hw)
#define NRF_SAADC (&hw)
#define NRF_TWI0 (&hw)
static int wake_ok=1,fail_disable,fail_enable;
int gpio_pin_interrupt_configure(int port,unsigned pin,unsigned mode){
 if(mode?fail_enable==pin:fail_disable==pin)return -1;
 pins.PIN_CNF[pin]=mode;
 return 0;
}
#undef nrf_gpio_cfg_input
#define nrf_gpio_cfg_input(x,y) do {if(x!=22)pulls++;pins.PIN_CNF[x]=y;}while(0)
void k_sem_take""").replace('if(sem==&wake_press)assert','if(sem==&wake_press)assert(pins.PIN_CNF[22]==3&&!pins.PIN_CNF[11]&&!pins.PIN_CNF[2]&&!pins.PIN_CNF[29]); if(sem==&wake_press)assert')
test=test.replace('assert(!shut);', 'fail_disable=2;assert(!standby()&&!shut&&!parking&&wake_ok&&pins.PIN_CNF[11]);fail_disable=0;')
test=test.replace('&&tracking&&streak==0','&&tracking&&streak==0&&restored&&sleep_pull&&sleep_miso&&!sleep_motion&&sleep_bus==3&&!pins.PIN_CNF[22]&&pins.PIN_CNF[11]&&pins.PIN_CNF[2]&&pins.PIN_CNF[29]').replace(' ok=0;', ' sleep_report();fail_enable=11;assert(standby()&&!wake_ok&&!restored);fail_enable=0;ok=0;')
test=test.replace('#include "tx46/src/standby.h"',r"""
#include <string.h>
#undef plugged
static bool plugged(void){return usb;}
struct { unsigned HFCLKSTAT,ENABLE; } status;
#define NRF_CLOCK (&status)
#define NRF_USBD (&status)
#define CLOCK_HFCLKSTAT_SRC_Msk 1
#define printk printf
#define sys_put_le16(v,p) do{(p)[0]=(v)&255;(p)[1]=(v)>>8;}while(0)
int adc_ok=1,sample_mv=4060;
int measure(void){return sample_mv;}
""" + bat[bat.index('// Drop all samples'):] + r"""
#include "tx475/src/standby.h"
int read_mv(void){
 uint8_t d[16]; battery_frame(d);
 return d[2]+256*d[3];
}
""")
test=test.replace(' usb=1;',"""
 for(int i=0;i<4;i++)assert(read_mv()==4060);
 sample_mv=3943;
 assert(read_mv()==4031);
 sample_mv=3999;
 assert(standby() && rest_mv==3999);
 sample_mv=3943;
 assert(read_mv()==3943);
 sample_mv=3941;
 assert(read_mv()==3942);
 sample_mv=-1;assert(read_mv()==0);
 sample_mv=3910;assert(read_mv()==3910);
 usb=1;assert(read_mv()==3910);usb=0;
 sample_mv=3900;assert(read_mv()==3900);
 shut=awake=0;
 usb=1;""")
run('wake_test',test)
run('profile_test',Path('test_sleep471.c').read_text().replace('tx471/','tx475/').replace('test_bridge44.h','test_bridge474.h'))

usb=Path('tx475/src/usb_power.h').read_text()
run('usb_test',r"""
#include <stdbool.h>
#include <assert.h>
#include <errno.h>
#include <stdio.h>
struct usbd_context {int dev;} mock={1};
enum {USBD_MSG_VBUS_READY,USBD_MSG_VBUS_REMOVED};
struct usbd_msg {int type;} msg;
struct k_work {void (*fn)(struct k_work *);};
#define K_WORK_DEFINE(n,f) struct k_work n={f}
#define k_work_submit(w) (w)->fn(w)
#define DEVICE_DT_GET(x) 1
#define STRUCT_SECTION_FOREACH(t,p) for(struct t *p=&mock;p;p=NULL)
#define usbd_msg_register_cb(c,f) ((void)0)
typedef int atomic_t;
#define atomic_set(p,x) (*(p)=x)
#define atomic_get(p) (*(p))
static int vbus,on,off,fail;
static bool plugged(void){return vbus;}
int usbd_enable(struct usbd_context *c){assert(c==&mock);on++;return fail;}
int usbd_disable(struct usbd_context *c){assert(c==&mock);off++;return fail;}
""" + usb[usb.index('// Zephyr'):] + r"""
int main(void){
 usb_power_init();assert(!on&&!off);
 for(int i=1;i<=100;i++){
   vbus=1;msg.type=USBD_MSG_VBUS_READY;usb_event(&mock,&msg);usb_power_check();
   assert(on==i&&usb_running);
   vbus=0;msg.type=USBD_MSG_VBUS_REMOVED;usb_event(&mock,&msg);usb_power_check();
   assert(off==i&&!usb_running);
 }
 vbus=1;fail=-EIO;usb_power_check();assert(!usb_running);
 fail=0;usb_power_check();assert(usb_running);
 puts("PASS simulated battery boot, 100 USB insertion/removal cycles and enable retry");
}
""")
# Exercise the TX lease branch and packet gate from the actual firmware.
main=Path('tx475/src/main.c').read_text()
handler=main.split('}else if(incoming[0]==0x97')[1].split('}else if(serial>=high')[0]
gate=main.split('bool show=')[1].split(';')[0]
run('lights_test',r"""
#include <assert.h>
#include <stdint.h>
#include <stdbool.h>
#include <string.h>
#include <stdio.h>
static int64_t now,viewer_until,visual_due,lit_until[14];
static uint16_t visual,visual_sent;
static int high,level;
static bool valid=true;
#define authenticate(a,b,c) valid
static void receive(int serial,int on){
 uint8_t incoming[32]={0x97,on};
 if(incoming[0]==0x97""" + handler + """
 }
}
static bool transmitting(void){return """+gate+""";}
int main(void){
 visual=0x3fff;
 assert(!transmitting());
 valid=false;receive(1,1);assert(!transmitting());
 valid=true;receive(1,1);assert(transmitting());
 now=1200;receive(2,1);
 now=1600;assert(transmitting());
 now=2700;assert(!transmitting());
 receive(2,1);assert(!transmitting());
 receive(3,1);assert(transmitting());
 receive(4,0);assert(!transmitting());
 for(visual=0;visual<16384;visual++)assert(!transmitting());
 puts("PASS mouse defaults off, renew, expiry while held, duplicate rejection, explicit stop and every hidden input");
}
""")
