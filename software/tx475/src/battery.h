#include <zephyr/drivers/adc.h>
#include <hal/nrf_saadc.h>
static const struct device *adc=DEVICE_DT_GET(DT_NODELABEL(adc));
static bool plugged(void){return (NRF_POWER->USBREGSTATUS & POWER_USBREGSTATUS_VBUSDETECT_Msk)!=0;}
static int measure(void){
 int16_t sample=0;
 struct adc_sequence seq={.channels=1,.buffer=&sample,.buffer_size=sizeof(sample),.resolution=12,.oversampling=4};
 int err=adc_read(adc,&seq);
 if(err)return -1;
 // VDDH/5, internal 600 mV reference, gain 1/2.
 return (sample*6000+2048)/4096;
}

static bool adc_ok;
static void battery_init(void){
 struct adc_channel_cfg cfg={.gain=ADC_GAIN_1_2,.reference=ADC_REF_INTERNAL,
  .acquisition_time=ADC_ACQ_TIME(ADC_ACQ_TIME_MICROSECONDS,40),
  .channel_id=0,.input_positive=NRF_SAADC_INPUT_VDDHDIV5};
 int err=device_is_ready(adc)?adc_channel_setup(adc,&cfg):-1;

 adc_ok=!err;
}
// Drop all samples across a radio-silent interval. Keep last for USB only.
static unsigned battery_count,battery_pos;
static void battery_reset(void){ battery_count=battery_pos=0; }
// The USB rail masks cell voltage. Only retain a previous reading in RAM.
static void battery_frame(uint8_t *d){
    static uint16_t history[4],last;

    bool usb=plugged();
    int mv=(!usb && adc_ok)?measure():-1;
    usb=usb||plugged();
    bool valid=!usb && mv>=2500 && mv<=4350;
    if(valid){
        history[battery_pos++ % 4]=mv;
        if(battery_count<4)battery_count++;
        unsigned sum=0;
        for(unsigned i=0;i<battery_count;i++)sum+=history[i];
        last=(sum+battery_count/2)/battery_count;
    }else battery_reset();
    memset(d,0,16);
    d[0]=0x82;
    d[1]=(usb?1:0)|(valid?2:0);
    sys_put_le16(valid||usb?last:0,d+2);
}
