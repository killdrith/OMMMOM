#pragma once
// Retain the most recent interval in RAM for the existing USB console.
static uint32_t sleep_seconds, sleep_hfxo, sleep_usb, sleep_cycles;
static int rest_mv;
static unsigned sleep_radio, sleep_adc, sleep_twi, sleep_motion, sleep_pull, sleep_miso, sleep_bus;
static bool restored;
static int set_edge(unsigned pin,bool active){
    return gpio_pin_interrupt_configure(DEVICE_DT_GET(DT_NODELABEL(gpio0)),pin,
                                       active?GPIO_INT_EDGE_BOTH:GPIO_INT_DISABLE);
}
static bool restore_edges(void){
    // Re-arm both phases too: cfg_default cleared their PORT sense bits.
    int a=set_edge(2,true), b=set_edge(29,true), motion=set_edge(MOT_N,true);
    return !(a || b || motion);
}
static void sleep_report(void){
    if(sleep_cycles)printk("SLEEP cycles=%u last_s=%u wake_hfxo=%u wake_usb=%u pre_radio_mv=%d radio=%u adc=%u twi=%u mot_sense=%u miso_pull=%u miso_high=%u bus=%u restored=%u\n",
        sleep_cycles,sleep_seconds,sleep_hfxo,sleep_usb,rest_mv,
        sleep_radio,sleep_adc,sleep_twi,sleep_motion,sleep_pull,sleep_miso,sleep_bus,(unsigned)restored);
}
// System ON idle preserves pairing, session counters and temporary profile.
// Both application threads block indefinitely. No periodic software wake.
static bool standby(void){
    if(atomic_get(&thumb_state) || (atomic_get(&online) &&
       (!atomic_get(&thumb_watch) || keypad_pending()!=0)))return false;
    k_sem_reset(&wake_press);
    atomic_set(&parking,1);
    k_sem_give(&pad_event);
    k_sem_take(&parked,K_FOREVER);
    bool slept=false;
    if(plugged() || atomic_get(&activity) || atomic_get(&thumb_state) ||
       (~NRF_P0->IN & CLICK_MASK) ||
       (atomic_get(&online) && keypad_pending()!=0) || esb_suspend())goto done;

    if(set_edge(MOT_N,false) || set_edge(2,false) || set_edge(29,false)){
        if(!restore_edges())wake_ok=false; // Fall back to polling.
        goto done;
    }
    // PixArt 6.2. No burst reads or health probes until hardware reset.
    wr(0x3b,0xb6);
    // PixArt table 10: bias the high-impedance MISO while in shutdown.
    nrf_gpio_cfg_input(IN_BIT,NRF_GPIO_PIN_PULLUP);
    // At alternate detents both phases are grounded. Remove their pull-ups.
    nrf_gpio_cfg_default(2);
    nrf_gpio_cfg_default(29);
    struct onoff_manager *mgr=z_nrf_clock_control_get_onoff(CLOCK_CONTROL_NRF_SUBSYS_HF);
    bool released=mgr && onoff_release(mgr)>=0;
    // The callback latches presses throughout entry, including very short taps.
    int64_t start=k_uptime_get();
    k_sem_take(&wake_press,K_FOREVER);
    // Snapshot BEFORE requesting the radio clock or restarting the sensor.
    sleep_hfxo=(NRF_CLOCK->HFCLKSTAT & CLOCK_HFCLKSTAT_SRC_Msk)!=0;
    sleep_usb=NRF_USBD->ENABLE!=0;
    sleep_radio=NRF_RADIO->STATE;
    sleep_adc=NRF_SAADC->ENABLE!=0;
    sleep_twi=NRF_TWI0->ENABLE!=0;
    sleep_motion=(NRF_P0->PIN_CNF[MOT_N]&GPIO_PIN_CNF_SENSE_Msk)!=0;
    sleep_pull=(NRF_P0->PIN_CNF[IN_BIT]&GPIO_PIN_CNF_PULL_Msk)==
               (GPIO_PIN_CNF_PULL_Pullup<<GPIO_PIN_CNF_PULL_Pos);
    unsigned levels=NRF_P0->IN;
    sleep_miso=(levels>>IN_BIT)&1u;
    sleep_bus=((levels>>6)&1u)|(((levels>>8)&1u)<<1);
    sleep_seconds=(k_uptime_get()-start)/1000;
    sleep_cycles++;
    battery_reset();
    rest_mv=adc_ok && !plugged()?measure():-1;
    if(plugged())rest_mv=-1;
    if(released)while(hf_acquire())k_msleep(10);
    nrf_gpio_cfg_input(2,NRF_GPIO_PIN_PULLUP);
    nrf_gpio_cfg_input(29,NRF_GPIO_PIN_PULLUP);
    nrf_gpio_cfg_input(IN_BIT,NRF_GPIO_PIN_NOPULL);
    startup_attempts++;
    tracking=start_sensor() && axis_valid();
    restored=restore_edges();
    if(!restored)wake_ok=false;
    streak=tracking?0:3;
    check=k_uptime_get()+(tracking?100:10);
    // Wait for a stable release before rearming the primary buttons.
    k_msleep(10);
    slept=true;
done:
    atomic_clear(&parking);
    k_sem_give(&resume_pad);
    return slept;
}
