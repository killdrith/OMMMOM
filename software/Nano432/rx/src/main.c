/*
 * HID mouse over ESB:
 *  - USB HID mouse (device_next stack)
 *  - Receives MousePacket via ESB and turns it into HID reports
 */

#include <sample_usbd.h>

#include <string.h>

#include <zephyr/kernel.h>
#include <zephyr/device.h>
#include <zephyr/drivers/gpio.h>
#include <zephyr/sys/util.h>

#include <zephyr/usb/usb_device.h>
#include <zephyr/usb/usbd.h>
#include <zephyr/usb/class/usb_hid.h>

#include <nrf.h>
#include <esb.h>

#include <zephyr/drivers/clock_control.h>
#include <zephyr/drivers/clock_control/nrf_clock_control.h>

#include <nrf_erratas.h>

/* On-board LED */
static const struct gpio_dt_spec led0 = GPIO_DT_SPEC_GET(DT_ALIAS(led0), gpios);


#include "reports.h"
#include "auth.h"
K_MSGQ_DEFINE(mouse_msgq,32,32,1);
static K_SEM_DEFINE(ep_write_sem, 0, 1);
static struct esb_payload rx_payload;
/* --- Clock init for ESB (HFCLK) --- */
#if defined(CONFIG_CLOCK_CONTROL_NRF)
static int clocks_start(void)
{
    int err;
    int res;
    struct onoff_manager *clk_mgr;
    struct onoff_client clk_cli;

    clk_mgr = z_nrf_clock_control_get_onoff(CLOCK_CONTROL_NRF_SUBSYS_HF);
    if (!clk_mgr) {
        return -ENXIO;
    }

    sys_notify_init_spinwait(&clk_cli.notify);

    err = onoff_request(clk_mgr, &clk_cli);
    if (err < 0) {
        return err;
    }

    do {
        err = sys_notify_fetch_result(&clk_cli.notify, &res);
        if (!err && res) {
            return res;
        }
    } while (err);

    return 0;
}
#else
#error "This sample expects CONFIG_CLOCK_CONTROL_NRF"
#endif

/* --- ESB event handler: convert MousePacket -> HID report and enqueue --- */
static void esb_rx_handler(const struct esb_evt *event)
{
    if (event->evt_id != ESB_EVENT_RX_RECEIVED) {
        return;
    }

    while (esb_read_rx_payload(&rx_payload) == 0) {



        if(rx_payload.length==32 && rx_payload.pipe==0)k_msgq_put(&mouse_msgq,rx_payload.data,K_NO_WAIT);
    }
}
/* --- ESB init (same addresses as your PTX app) --- */
static int esb_initialize(void)
{
    int err;
    uint8_t base_addr_0[4] = {0xE7, 0xE7, 0xE7, 0xE7};
    uint8_t base_addr_1[4] = {0xC2, 0xC2, 0xC2, 0xC2};
    uint8_t addr_prefix[8] = {0xE7, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8};

    struct esb_config config = ESB_DEFAULT_CONFIG;

    config.protocol           = ESB_PROTOCOL_ESB_DPL;
    config.bitrate            = ESB_BITRATE_2MBPS;
    config.mode               = ESB_MODE_PRX;
    config.event_handler      = esb_rx_handler;
    config.selective_auto_ack = true;
    if (IS_ENABLED(CONFIG_ESB_FAST_SWITCHING)) {
        config.use_fast_ramp_up = true;
    }

    err = esb_init(&config);
    if (err) {
        return err;
    }

    err = esb_set_base_address_0(base_addr_0);
    if (err) {
        return err;
    }

    err = esb_set_base_address_1(base_addr_1);
    if (err) {
        return err;
    }

    err = esb_set_prefixes(addr_prefix, ARRAY_SIZE(addr_prefix));
    if (err) {
        return err;
    }

    return 0;
}

/* USB device_next helper (from sample_usbd) */
static int enable_usb_device_next(void)
{
    struct usbd_context *sample_usbd;
    int err;

    sample_usbd = sample_usbd_init_device(NULL);
    if (sample_usbd == NULL) {
        return -ENODEV;
    }

    err = usbd_enable(sample_usbd);
    if (err) {
        return err;
    }

    return 0;
}

static void int_in_ready_cb(const struct device *dev)
{
    ARG_UNUSED(dev);
    k_sem_give(&ep_write_sem);
}

#include "bridge.h"
static const struct hid_ops ops = {
    .get_report=feature_get,.set_report=feature_set,
    .int_in_ready = int_in_ready_cb,
};

static int startup_error(int code){
    unsigned key=irq_lock();
    host[25]=code;
    irq_unlock(key);
    while(true){
        for(int i=0;i<code;i++){
            gpio_pin_set_dt(&led0,1);k_msleep(120);
            gpio_pin_set_dt(&led0,0);k_msleep(200);
        }
        k_msleep(1600);
    }
    return code;
}
int main(void)
{
    const struct device *hid_dev;
    int ret;

    if (!device_is_ready(led0.port)) {
        return 0;
    }

#if defined(CONFIG_USB_DEVICE_STACK_NEXT)
    hid_dev = DEVICE_DT_GET_ONE(zephyr_hid_device);
#else
#error "This app expects CONFIG_USB_DEVICE_STACK_NEXT"
#endif
    if (hid_dev == NULL) {
        return 0;
    }

    ret = gpio_pin_configure_dt(&led0, GPIO_OUTPUT_INACTIVE);
    if (ret < 0) {
        return 0;
    }

    /* Register HID descriptor and callbacks */
    usb_hid_register_device(hid_dev,
                            hid_report_desc, sizeof(hid_report_desc),
                            &ops);

    usb_hid_init(hid_dev);

    /* Enable USB device_next stack */
    ret = enable_usb_device_next();
    if (ret != 0) {
        return 0;
    }

    /* Start HF clock and ESB radio */
    ret = clocks_start();
    if (ret) {
        return startup_error(1);
    }

    ret = esb_initialize();
    if (ret) {
        return startup_error(2);
    }


    struct esb_payload challenge={.pipe=0,.length=20};
    if(pair_init())return startup_error(3);
    if(psa_generate_random(challenge.data,16)!=PSA_SUCCESS)return startup_error(4);
    if(esb_write_payload(&challenge)||esb_start_rx())return startup_error(5);
    UDC_STATIC_BUF_DEFINE(report,12);
    uint8_t frame[32],old[16]={0};
    uint32_t counter=0;
    int64_t last=0;
    while(true){
        bridge_poll();
        bool got=!k_msgq_get(&mouse_msgq,frame,K_MSEC(50));
        bool valid=false;
        if(got){
            struct esb_payload *ack=&challenge;
            uint32_t seq=sys_get_le32(frame+16);
            if(seq>counter && authenticate(frame,challenge.data,false)){
                counter=seq;
                bridge_frame(frame);
                valid=frame[0]<32;
                if(valid)last=k_uptime_get();
                sys_put_le32(seq,challenge.data+16);
                ack=viewer_ack(&challenge);
            }
            static unsigned tick;
            esb_write_payload(prepared && (++tick%12) ? &command : ack);
        }
        if(!valid){
            if(k_uptime_get()-last<250)continue;
            memset(frame,0,16);
        }
        for(int id=1;id<=3;id++){
            int sz=1;
            report[0]=id;
            if(id==1){
                if(old[0]==frame[0] && !(frame[1]|frame[2]|frame[3]))continue;
                memcpy(report+1,frame,4);sz=5;
            } else if(id==2){
                if(old[4]==frame[4] && !memcmp(old+6,frame+6,10))continue;
                report[1]=frame[4];memcpy(report+2,frame+6,10);sz=12;
            } else {
                if(old[5]==frame[5])continue;
                report[1]=frame[5];sz=2;
            }
            if(!hid_int_ep_write(hid_dev,report,sz,NULL)){
                k_sem_take(&ep_write_sem,K_FOREVER);
                if(id==1)old[0]=frame[0];
                if(id==2){old[4]=frame[4];memcpy(old+6,frame+6,10);}
                if(id==3)old[5]=frame[5];
            }
        }
    }
}

