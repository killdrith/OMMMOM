#include <zephyr/kernel.h>
#include <zephyr/drivers/uart.h>
#include <zephyr/sys/byteorder.h>
#include <hal/nrf_gpio.h>
#include <cmsis_core.h>

#define CLK NRF_GPIO_PIN_MAP(1,0)
#define OUT_BIT 24
#define IN_BIT 22
#define SELECT_N NRF_GPIO_PIN_MAP(1,13)
#define RESET_N NRF_GPIO_PIN_MAP(1,15)
#define MOT_N 11

static bool connected(void)
{
    uint32_t dtr=0;
    return !uart_line_ctrl_get(DEVICE_DT_GET(DT_CHOSEN(zephyr_console)), UART_LINE_CTRL_DTR,&dtr) && dtr;
}

// SPI mode 3. Keep MOSI low during motion burst data.
static uint8_t exchange(uint8_t tx)
{
    uint8_t rx=0;
    for(int bit=7;bit>=0;bit--){
        nrf_gpio_pin_clear(CLK);
        nrf_gpio_pin_write(OUT_BIT,(tx>>bit)&1);
        k_busy_wait(1);
        nrf_gpio_pin_set(CLK);
        k_busy_wait(1);
        rx=(rx<<1)|nrf_gpio_pin_read(IN_BIT);
    }
    return rx;
}

static void transfer(uint8_t addr,uint8_t *data,int count)
{
    nrf_gpio_pin_clear(SELECT_N);
    k_busy_wait(2);
    exchange(addr);
    if(addr&128) exchange(*data);
    else {
        k_busy_wait(10);
        for(int i=0;i<count;i++) data[i]=exchange(0);
    }
    k_busy_wait(5);
    nrf_gpio_pin_set(SELECT_N);
    k_busy_wait((addr&128)?200:10);
}
static uint8_t rd(uint8_t reg){
    uint8_t x;
    transfer(reg,&x,1);
    return x;
}
static void wr(uint8_t reg,uint8_t x){transfer(reg|128,&x,1);}

// PixArt PAW3395DM-T6QU v0.8 section 6.2, register/value pairs
static const uint8_t init[][2]={
    {0x7F,0x07},
    {0x40,0x41},
    {0x7F,0x00},
    {0x40,0x80},
    {0x7F,0x0E},
    {0x55,0x0D},
    {0x56,0x1B},
    {0x57,0xE8},
    {0x58,0xD5},
    {0x7F,0x14},
    {0x42,0xBC},
    {0x43,0x74},
    {0x4B,0x20},
    {0x4D,0x00},
    {0x53,0x0E},
    {0x7F,0x05},
    {0x44,0x04},
    {0x4D,0x06},
    {0x51,0x40},
    {0x53,0x40},
    {0x55,0xCA},
    {0x5A,0xE8},
    {0x5B,0xEA},
    {0x61,0x31},
    {0x62,0x64},
    {0x6D,0xB8},
    {0x6E,0x0F},
    {0x70,0x02},
    {0x4A,0x2A},
    {0x60,0x26},
    {0x7F,0x06},
    {0x6D,0x70},
    {0x6E,0x60},
    {0x6F,0x04},
    {0x53,0x02},
    {0x55,0x11},
    {0x7A,0x01},
    {0x7D,0x51},
    {0x7F,0x07},
    {0x41,0x10},
    {0x42,0x32},
    {0x43,0x00},
    {0x7F,0x08},
    {0x71,0x4F},
    {0x7F,0x09},
    {0x62,0x1F},
    {0x63,0x1F},
    {0x65,0x03},
    {0x66,0x03},
    {0x67,0x1F},
    {0x68,0x1F},
    {0x69,0x03},
    {0x6A,0x03},
    {0x6C,0x1F},
    {0x6D,0x1F},
    {0x51,0x04},
    {0x53,0x20},
    {0x54,0x20},
    {0x71,0x0C},
    {0x72,0x07},
    {0x73,0x07},
    {0x7F,0x0A},
    {0x4A,0x14},
    {0x4C,0x14},
    {0x55,0x19},
    {0x7F,0x14},
    {0x4B,0x30},
    {0x4C,0x03},
    {0x61,0x0B},
    {0x62,0x0A},
    {0x63,0x02},
    {0x7F,0x15},
    {0x4C,0x02},
    {0x56,0x02},
    {0x41,0x91},
    {0x4D,0x0A},
    {0x7F,0x0C},
    {0x4A,0x10},
    {0x4B,0x0C},
    {0x4C,0x40},
    {0x41,0x25},
    {0x55,0x18},
    {0x56,0x14},
    {0x49,0x0A},
    {0x42,0x00},
    {0x43,0x2D},
    {0x44,0x0C},
    {0x54,0x1A},
    {0x5A,0x0D},
    {0x5F,0x1E},
    {0x5B,0x05},
    {0x5E,0x0F},
    {0x7F,0x0D},
    {0x48,0xDD},
    {0x4F,0x03},
    {0x52,0x49},
    {0x51,0x00},
    {0x54,0x5B},
    {0x53,0x00},
    {0x56,0x64},
    {0x55,0x00},
    {0x58,0xA5},
    {0x57,0x02},
    {0x5A,0x29},
    {0x5B,0x47},
    {0x5C,0x81},
    {0x5D,0x40},
    {0x71,0xDC},
    {0x70,0x07},
    {0x73,0x00},
    {0x72,0x08},
    {0x75,0xDC},
    {0x74,0x07},
    {0x77,0x00},
    {0x76,0x08},
    {0x7F,0x10},
    {0x4C,0xD0},
    {0x7F,0x00},
    {0x4F,0x63},
    {0x4E,0x00},
    {0x52,0x63},
    {0x51,0x00},
    {0x54,0x54},
    {0x5A,0x10},
    {0x77,0x4F},
    {0x47,0x01},
    {0x5B,0x40},
    {0x64,0x60},
    {0x65,0x06},
    {0x66,0x13},
    {0x67,0x0F},
    {0x78,0x01},
    {0x79,0x9C},
    {0x40,0x00},
    {0x55,0x02},
    {0x23,0x70},
    {0x22,0x01},
};
BUILD_ASSERT(ARRAY_SIZE(init)==137);


// Bank zero, PAW3395 AXIS_CONTROL. Keep INV_Y, clear INV_X and Swap_XY.


static int dpi=1250,hz=500;
static bool set_resolution(int d){
    int r=d/50-1;
    if(rd(0)!=0x51)return false;
    wr(0x5a,(rd(0x5a)&127)|(d>=9000?128:0));
    wr(0x48,r&255);wr(0x49,r>>8);wr(0x4a,r&255);wr(0x4b,r>>8);
    wr(0x47,1);k_msleep(2);
    return rd(0)==0x51 && rd(0x48)==(r&255) && rd(0x49)==(r>>8)
        && rd(0x4a)==(r&255) && rd(0x4b)==(r>>8);
}
static uint8_t factory[128];
static const uint8_t *default_data(void){return factory;}
static unsigned default_size(void){return 86;}
static void changed(void);
#include "store.h"
static void profile_load(void){
    put32(MAGIC,factory);
    sys_put_le16(1250,factory+4);sys_put_le16(500,factory+6);
    factory[8]=2;factory[12]='{';factory[13]='}';
    for(int i=0;i<9;i++){
        uint8_t *a=factory+14+8*i;
        a[1]=1;a[4]=1;a[5]=104+i;
    }
    boot_store(factory,default_size());changed();
}
#define AXIS_REG 0x5b
#define AXIS_TARGET 0x40
static int boot_axis=-1, axis_now=-1, fixes, startup_attempts;
static bool axis_valid(void)
{
    axis_now=rd(AXIS_REG);
    if(axis_now!=AXIS_TARGET)return false;
    axis_now=rd(AXIS_REG);
    return axis_now==AXIS_TARGET;
}

static bool start_sensor(void)
{
    nrf_gpio_pin_clear(SELECT_N);
    k_busy_wait(5);
    nrf_gpio_pin_set(SELECT_N);
    nrf_gpio_pin_clear(RESET_N);
    k_msleep(1);
    nrf_gpio_pin_set(RESET_N);
    k_msleep(10);
    uint8_t id=rd(0), check=rd(0), rev=rd(1);
    if(connected())printk("PAW3395 ID 0x%02x / 0x%02x  revision 0x%02x\n",id,check,rev);
    if(id!=0x51 || check!=id){
        if(connected())printk("ID mismatch. Configuration skipped. Disconnect USB and check wiring.\n");
        return false;
    }
    CoreDebug->DEMCR |= CoreDebug_DEMCR_TRCENA_Msk;
    DWT->CTRL |= DWT_CTRL_CYCCNTENA_Msk;
    uint32_t t=DWT->CYCCNT;
    k_busy_wait(5);
    if(t==DWT->CYCCNT){
        if(connected())printk("Cycle counter unavailable\n");
        return false;
    }
    for(int i=0;i<ARRAY_SIZE(init);i++) wr(init[i][0],init[i][1]);
    // 64 MHz nRF52840. Time from read start to read start.
    k_busy_wait(1000);
    bool ready=false;
    for(int i=0;i<60;i++){
        unsigned key=irq_lock();
        t=DWT->CYCCNT;
        ready=rd(0x6c)==0x80;
        irq_unlock(key);
        if(ready) break;
        while((uint32_t)(DWT->CYCCNT-t)<64000U) {}
    }
    if(!ready){
        wr(0x7f,0x14); wr(0x6c,0); wr(0x7f,0);
        if(connected())printk("Startup poll timeout. Using PixArt fallback.\n");
    }
    wr(0x22,0); wr(0x55,0); wr(0x7f,7); wr(0x40,0x40); wr(0x7f,0);
    for(int reg=2;reg<=6;reg++) rd(reg);
    if(rd(0)!=0x51){
        if(connected())printk("Sensor lost during setup\n");
        return false;
    }
    k_msleep(2);
    int initial=rd(AXIS_REG);
    if(boot_axis<0) boot_axis=initial;
    if(initial!=AXIS_TARGET && startup_attempts==1) return false;
    wr(AXIS_REG,AXIS_TARGET);
    if(!axis_valid()) return false;

    if(!set_resolution(dpi))return false;
    if(connected())printk("Sensor ready. Move lens over mouse pad.\n");
    return true;
}

#include "recovery.h"
static void setup_pins(void)
{
    nrf_gpio_cfg_input(IN_BIT,NRF_GPIO_PIN_NOPULL);
    nrf_gpio_cfg_input(MOT_N,NRF_GPIO_PIN_PULLUP);
    nrf_gpio_pin_set(SELECT_N);
    nrf_gpio_pin_set(RESET_N);
    nrf_gpio_pin_set(CLK);
    nrf_gpio_pin_clear(OUT_BIT);
    nrf_gpio_cfg_output(SELECT_N);
    nrf_gpio_cfg_output(RESET_N);
    nrf_gpio_cfg_output(CLK);
    nrf_gpio_cfg_output(OUT_BIT);
}

#include <zephyr/drivers/clock_control/nrf_clock_control.h>
#include <esb.h>
#include "packet.h"
#include "actions.h"
#include "wheel_actions.h"
#include "controls.h"
#include "auth.h"

static bool reset_keys;
static void changed(void){
    last_config=k_uptime_get();
    dpi=le16(live+4);hz=le16(live+6);reset_keys=true;
    pending_wheel=(struct wheel_events){0};
    memset(player,0,sizeof(player));memset(previous,0,sizeof(previous));
}
K_MSGQ_DEFINE(challenges,32,8,1);


static atomic_t busy,acked,failed,queue_errors;

static void event(const struct esb_evt *evt)
{
    switch(evt->evt_id){
    case ESB_EVENT_TX_SUCCESS:
        atomic_inc(&acked);
        atomic_clear(&busy);
        break;
    case ESB_EVENT_TX_FAILED:
        esb_flush_tx();
        atomic_inc(&failed);
        atomic_clear(&busy);
        break;
    case ESB_EVENT_RX_RECEIVED:
        {
            struct esb_payload ack;
            while(!esb_read_rx_payload(&ack))
                if(ack.length==20 || ack.length==32){
                    if(ack.length==20)memset(ack.data+20,0,12);
                    k_msgq_put(&challenges,ack.data,K_NO_WAIT);
                }
        }
        break;
    default: break;
    }
}

static int hf_acquire(void)
{
    static struct onoff_client client;
    struct onoff_manager *mgr=z_nrf_clock_control_get_onoff(CLOCK_CONTROL_NRF_SUBSYS_HF);
    if(!mgr) return -ENODEV;
    sys_notify_init_spinwait(&client.notify);
    int result,rc=onoff_request(mgr,&client);
    if(rc<0) return rc;
    while(sys_notify_fetch_result(&client.notify,&result)) k_msleep(1);
    return result;
}
static int radio_start(void){
    int rc=hf_acquire();
    if(rc)return rc;
    struct esb_config cfg=ESB_DEFAULT_CONFIG;
    cfg.protocol=ESB_PROTOCOL_ESB_DPL;
    cfg.bitrate=ESB_BITRATE_2MBPS;
    cfg.mode=ESB_MODE_PTX;
    cfg.selective_auto_ack=true;
    cfg.retransmit_count=3;
    cfg.event_handler=event;
    uint8_t a[]={0xe7,0xe7,0xe7,0xe7},b[]={0xc2,0xc2,0xc2,0xc2};
    uint8_t prefix[]={0xe7,0xc2,0xc3,0xc4,0xc5,0xc6,0xc7,0xc8};
    if((rc=esb_init(&cfg)) || (rc=esb_set_base_address_0(a)) ||
       (rc=esb_set_base_address_1(b))) return rc;
    return esb_set_prefixes(prefix,ARRAY_SIZE(prefix));
}


#include "keypad.h"
#include <zephyr/drivers/gpio.h>
K_SEM_DEFINE(input_event,0,1);
K_SEM_DEFINE(pad_event,0,1);
static atomic_t stage_now,activity;
static const unsigned wait_ms[]={0,2,10,35,100};
static struct gpio_callback wake_cb[2];
static bool wake_ok;
static atomic_t parking, thumb_watch;
K_SEM_DEFINE(parked,0,1);
K_SEM_DEFINE(resume_pad,0,1);
K_SEM_DEFINE(wake_press,0,1);
#define CLICK_MASK (BIT(20)|BIT(17)|BIT(31))
static void wake_input(const struct device *port,struct gpio_callback *cb,uint32_t pins){
    if(atomic_get(&parking)){
        if(cb==&wake_cb[1] || (pins&CLICK_MASK)) k_sem_give(&wake_press);
        return;
    }
    if(cb==&wake_cb[1])k_sem_give(&pad_event);
    // Only count actual sensor deltas as activity.
    if(cb==&wake_cb[1] || (pins & ~BIT(MOT_N)))atomic_set(&activity,1);
    k_sem_give(&input_event);
}
static bool watch(const struct device *port,int index,uint32_t mask){
    gpio_init_callback(&wake_cb[index],wake_input,mask);
    if(gpio_add_callback(port,&wake_cb[index]))return false;
    for(unsigned i=0;i<32;i++)if(mask&BIT(i)){
        if(gpio_pin_interrupt_configure(port,i,index?GPIO_INT_EDGE_FALLING:GPIO_INT_EDGE_BOTH))return false;
    }
    return true;
}
static atomic_t thumb_state,online,errors;
static void thumb_task(void *a,void *b,void *c){
    k_msleep(500);
    while(true){
        if(atomic_get(&parking)){
            k_sem_give(&parked);
            k_sem_take(&resume_pad,K_FOREVER);
        }
        int rc=keypad_init();
        static bool watched;
        if(!rc && !watched)watched=watch(DEVICE_DT_GET(DT_NODELABEL(gpio1)),1,BIT(4));
        atomic_set(&thumb_watch,watched);
        uint16_t raw,stable=0,candidate=0;
        int64_t since=0,poll=0;
        bool armed=false;
        while(!rc && !atomic_get(&parking)){
            int64_t now=k_uptime_get();
            if(now>=poll || candidate!=stable || keypad_pending()>0){
                rc=keypad_read(&raw);
                if(rc) break;
                atomic_set(&online,1);
                poll=now+25;
                uint16_t sample=keypad_decode(raw);
                if(!sample) armed=true;
                if(armed && sample!=candidate){ candidate=sample; since=now; }
                if(candidate!=stable && now-since>=6){
                    stable=candidate;
                    atomic_set(&thumb_state,stable);
                    atomic_set(&activity,1);
                    k_sem_give(&input_event);
                    if(connected()){
                        char names[10]={0};
                        int n=0;
                        for(int i=0;i<9;i++) if(stable&BIT(i)) names[n++]=49+i;
                        printk("THUMB %s\n",stable?names:"released");
                    }
                }
            }
            unsigned level=atomic_get(&stage_now);
            if(level && watched && !candidate && !stable)
                k_sem_take(&pad_event,K_MSEC(wait_ms[level]));
            else k_msleep(1);
        }
        if(!rc)continue; // Resume with fresh debounce state and require key-up.
        atomic_clear(&online);
        atomic_clear(&thumb_state);
        atomic_inc(&errors);
        k_sem_take(&pad_event,K_MSEC(1500));
    }
}
K_THREAD_DEFINE(thumb_tid,2048,thumb_task,NULL,NULL,NULL,6,0,0);

static int startup_error(const char *stage,int code){
    for(;;){
        if(connected())printk("TX v4.7.5 STOP %s code %d\n",stage,code);
        k_msleep(750);
    }
    return code;
}
#include "battery.h"
#include "usb_power.h"
#include "standby.h"
int main(void)
{
    usb_power_init();
    battery_init();
    profile_load();
    int status=pair_init();if(status)return startup_error("pair",status);
    uint8_t nonce[16]={0},incoming[32];
    uint32_t seq=0;

    uint8_t cfg_nonce[16]={'C','F','G','4',0},reply[16]={0},previous_req[20]={0};
    status=psa_generate_random(cfg_nonce+5,11);if(status)return startup_error("random",status);
    uint32_t high=0;
    int64_t hello=0,burst=0,battery_due=1000;
    bool respond=false,turn=false;
    setup_pins();
    const unsigned pins[]={20,17,31,2,29};
    for(int i=0;i<5;i++) nrf_gpio_cfg_input(pins[i],NRF_GPIO_PIN_PULLUP);
    wake_ok=watch(DEVICE_DT_GET(DT_NODELABEL(gpio0)),0,
        BIT(20)|BIT(17)|BIT(31)|BIT(2)|BIT(29)|BIT(MOT_N));
    struct controls controls={0};
    k_msleep(100);
    bool sensor=false;
    for(int i=0;i<3 && !sensor;i++){
        startup_attempts++;
        sensor=start_sensor();
        if(!sensor) k_msleep(60);
    }
    tracking=sensor;
    if(!sensor){streak=3;check=k_uptime_get()+2000;}
    int rc=radio_start();
    struct esb_payload packet={.pipe=0,.length=32,.noack=false};
    int carry[2]={0};
    int64_t next=0;
    int sx=0,sy=0,tx=0,ty=0,mot=0,reads=0,frames=0;
    int64_t show_at=0;
    uint32_t shown=0,reported=0;
    int64_t due=0;
    uint16_t last_thumb=0;
    int64_t active_at=k_uptime_get();
    unsigned level=0;
    int64_t park_at=0,visual_due=0,lit_until[14]={0},viewer_until=0;
    uint16_t visual_sent=0;
    while(true){
        int64_t now=k_uptime_get();
        uint32_t down=~NRF_P0->IN;
        int keys=(!!(down&BIT(20))) | (!!(down&BIT(17))<<1) | (!!(down&BIT(31))<<2);
        int ab=(!!(down&BIT(2))) | (!!(down&BIT(29))<<1);
        bool active=keys || controls.buttons || ab!=controls.enc.last ||
            atomic_get(&thumb_state) || pending_wheel.count || controls.scroll;
        for(int i=0;i<INPUT_COUNT;i++)active|=player[i].running;
        if(atomic_set(&activity,0)||active)active_at=now;
        unsigned target=idle_stage(now-active_at);
        if(target!=level){
            level=target;
            park_at=now+4000; // Advertise the final stage before radio silence.
            atomic_set(&stage_now,level);
            battery_due=now;
            due=0;
        }
        unsigned plus=controls.enc.plus,minus=controls.enc.minus;
        sample(&controls,keys,ab,now);
        // Tap the debounced hardware before routing macros or suppressing HID.
        uint16_t visual=0;
        if(now<viewer_until){
            uint16_t raw_mask=(reset_keys?0:atomic_get(&thumb_state)) |
                ((controls.buttons&3)<<12) | ((controls.buttons&4)<<9) |
                ((controls.enc.plus!=plus)<<9) | ((controls.enc.minus!=minus)<<10);
            visual=raw_mask;
            for(int i=0;i<14;i++){
                if(raw_mask & BIT(i))lit_until[i]=now+100;
                if(now<lit_until[i])visual|=BIT(i);
            }
        }

        check_sensor(now);
        now=k_uptime_get();
        if(now>=next){
            next=now+500;
            usb_power_check();
            if(connected()){
                if(faults!=shown || reported!=resets || now>=show_at){
                    show_history();
                    sleep_report();
                    shown=faults;reported=resets;show_at=now+10000;
                }
                printk("HEALTH uptime_ms=%u config_ms=%u faults=%u resets=%u recovered=%u failed=%u\n",
                    (uint32_t)now,(uint32_t)last_config,faults,resets,recovered,failed_resets);
            }else show_at=0;
            if(connected()) printk("TX v4.7.5 dpi %d hz %d thumb %d errors %d %s boot %02x axis %02x tries %d fixes %d id %02x bad %d reads %d MOT %d frames %d raw %d,%d sent %d,%d ACK %d noACK %d Q %d keys %u\n",
                dpi,hz,(int)atomic_get(&online),(int)atomic_get(&errors),tracking?"ON":"RECOVERING",boot_axis,axis_now,startup_attempts,fixes,id,bad,reads,mot,frames,sx,sy,tx,ty,
                (int)atomic_get(&acked),(int)atomic_get(&failed),(int)atomic_get(&queue_errors),controls.buttons);
            sx=sy=tx=ty=mot=reads=frames=0;
        }
        if(rc){ k_msleep(100); continue; }

        if(!atomic_get(&busy)){
            while(!k_msgq_get(&challenges,incoming,K_NO_WAIT)){
                uint32_t serial=le32(incoming+16);
                if(!memcmp(incoming+20,(uint8_t[12]){0},12)){
                    if(memcmp(nonce,incoming,16)){
                        viewer_until=0;
                        memcpy(nonce,incoming,16);seq=serial;hello=0;controls.dirty=true;
                    }else if(serial>seq)seq=serial;
                }else if(incoming[0]==0x97 && serial>high && authenticate(incoming,cfg_nonce,false)){
                    // Single-use signed lease. No command reply, burst or activity reset.
                    high=serial;
                    if(!incoming[1] || now>=viewer_until){
                        memset(lit_until,0,sizeof lit_until);
                        visual_due=visual_sent=0;
                    }
                    viewer_until=incoming[1]?now+1500:0;
                }else if(serial>=high && incoming[0]>=0x91 && incoming[0]<=0x96 &&
                         authenticate(incoming,cfg_nonce,false)){
                    if(serial>high){
                        high=serial;
                        memcpy(previous_req,incoming,20);
                        memset(reply,0,16);reply[0]=0x81;put32(high,reply+2);
                        reply[1]=execute(incoming,reply+6);
                    }
                    if(!memcmp(incoming,previous_req,20)){
                        respond=true;burst=now+400;
                    }
                }
            }
            if(level==4 && now>=park_at && wake_ok && !plugged() &&
               !active && !controls.dirty && !respond && now>=burst &&
               !atomic_get(&activity) && !k_msgq_num_used_get(&challenges)){
                if(standby()){
                    controls=(struct controls){.dirty=true};
                    carry[0]=carry[1]=0;
                    reset_keys=true;
                    last_thumb=0;
                    active_at=k_uptime_get();
                    level=0;
                    atomic_clear(&stage_now);
                    viewer_until=0;
                    hello=battery_due=due=visual_due=0;
                    turn=false;
                    continue;
                }
                park_at=k_uptime_get()+4000;
            }
            bool show=now<viewer_until && (visual!=visual_sent || (!level && now>=visual_due));
            if((!turn || k_uptime_ticks()<due) && (respond || now>=hello || now>=battery_due || show)){
                if(respond){memcpy(packet.data,reply,16);respond=false;}
                else if(now>=battery_due && now<hello){
                    battery_frame(packet.data);
                    packet.data[1]|=0x80|(level<<2);
                    battery_due=now+(level>=3?3000:1500);
                }else if(now<hello && show){
                    memset(packet.data,0,16);
                    packet.data[0]=0x83;
                    packet.data[1]=(uint8_t)visual;
                    packet.data[2]=(uint8_t)(visual>>8);
                    visual_due=now+(visual_sent!=visual?45:900);
                    visual_sent=visual;
                }else{
                    packet.data[0]=0x80;memcpy(packet.data+1,cfg_nonce+5,11);
                    put32(high,packet.data+12);hello=now+450;
                }
                put32(++seq,packet.data+16);
                if(!authenticate(packet.data,nonce,true))return startup_error("sign",2);
                atomic_set(&busy,1);
                if(esb_write_payload(&packet)){atomic_clear(&busy);atomic_inc(&queue_errors);}
                turn=true;
                k_usleep(350);continue;
            }
        }
        if(!atomic_get(&busy) && k_uptime_ticks()>=due){
            turn=false;
            if(now<burst)controls.refresh=now;
            due=k_uptime_ticks()+k_us_to_ticks_ceil64(1000000/hz);
            int x=0,y=0;
            if(tracking){
                mot+=!nrf_gpio_pin_read(MOT_N);
                reads++;
                uint8_t buf[6];
                transfer(0x16,buf,6);
                if(buf[0]&128){
                    id=rd(0);
                    if(id!=0x51){bad++; fault_sample(now,-1);}
                    else {
                        frames++;
                        x=(int16_t)sys_get_le16(buf+2);
                        y=(int16_t)sys_get_le16(buf+4);
                        if(x||y){
                            active_at=last_motion=now;
                            if(level){
                                level=0;atomic_clear(&stage_now);battery_due=now;
                            }
                        }
                        sx+=x; sy+=y;
                    }
                }
            }
            encode(packet.data,carry,x,y);
            
            uint16_t thumb=atomic_get(&thumb_state);

            if(reset_keys){controls.dirty=true;if(!thumb)reset_keys=false;thumb=0;}
            unsigned buttons=controls.buttons;
            uint16_t inputs=thumb|wheel_inputs(&buttons);
            uint8_t mapped[16]={buttons};
            if(collect(inputs,now,mapped)||thumb!=last_thumb)controls.dirty=true;
            if(add_controls(&controls,packet.data,now)){

                packet.data[0]=mapped[0];
                memcpy(packet.data+4,mapped+4,12);
                sys_put_le32(++seq,packet.data+16);
                if(!authenticate(packet.data,nonce,true))return startup_error("sign",2);
                
                
                atomic_set(&busy,1);
                if(esb_write_payload(&packet)){
                    atomic_inc(&queue_errors);
                    atomic_clear(&busy);
                } else {
                    tx+=(int8_t)packet.data[1];
                    ty+=(int8_t)packet.data[2];
                    last_thumb=thumb;
                    queued(&controls,now);
                    memcpy(previous,mapped,16);
                    if(thumb||extra_held(mapped)||mapped[0])controls.refresh=now+15;
                }
            }
        }
        // Keep the link responsive during transfers. GPIO edges interrupt the
        // timed wait. Periodic fallback reads also preserve sensor recovery.
        if(level && wake_ok && now>=burst && !atomic_get(&busy) && !respond &&
           !k_msgq_num_used_get(&challenges) &&
           !controls.dirty && !controls.scroll && !pending_wheel.count){
            k_sem_take(&input_event,K_MSEC(wait_ms[level]));
            due=0;
        }else k_usleep(350);
    }
}

