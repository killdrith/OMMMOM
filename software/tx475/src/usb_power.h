#pragma once
#include <zephyr/usb/usbd.h>
#include <zephyr/sys/iterable_sections.h>

// Zephyr owns the static CDC context. Leave VBUS detection initialized,
// but release the UDC driver's independent HFXO request on battery.
static struct usbd_context *serial_ctx;
static atomic_t usb_running;
static void usb_sync(struct k_work *work){
    bool want=plugged();
    if(want==!!atomic_get(&usb_running))return;
    int rc=want?usbd_enable(serial_ctx):usbd_disable(serial_ctx);
    if(!rc || rc==-EALREADY)atomic_set(&usb_running,want);
}
static K_WORK_DEFINE(usb_work,usb_sync);
static void usb_power_check(void){
    if(serial_ctx && plugged()!=!!atomic_get(&usb_running))k_work_submit(&usb_work);
}
static void usb_event(struct usbd_context *ctx,const struct usbd_msg *msg){
    if(msg->type==USBD_MSG_VBUS_READY || msg->type==USBD_MSG_VBUS_REMOVED)
        k_work_submit(&usb_work);
}
static void usb_power_init(void){
    STRUCT_SECTION_FOREACH(usbd_context,ctx){
        if(ctx->dev!=DEVICE_DT_GET(DT_NODELABEL(zephyr_udc0)))continue;
        serial_ctx=ctx;
        usbd_msg_register_cb(ctx,usb_event);
        usb_power_check();
        break;
    }
}
