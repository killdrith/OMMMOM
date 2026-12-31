// Vendor feature report 4: signature, host token, command, offset, 12 data bytes.
static uint8_t host[32]={4,'O','M','4'},pending[32];
static uint8_t mouse_nonce[16]={'C','F','G','4',0};
static uint32_t request_id;
static bool ready,waiting,prepared;
static int64_t until,seen,battery_until;
static uint8_t battery[3];
// Bits 0..8 thumb, 9/10 wheel, 11 middle, 12/13 left/right. Bit 15 valid.
static uint16_t physical;
static int64_t physical_until,viewer_until;
// Feature 7 updates only the local viewer lease, never the host command mailbox.
static bool viewer_active(void){
    unsigned key=irq_lock();
    bool active=k_uptime_get()<viewer_until;
    irq_unlock(key);
    return active;
}
static struct esb_payload command={.pipe=0,.length=32};
static int feature_get(const struct device *dev,struct usb_setup_packet *s,int32_t *len,uint8_t **buf){
    if(*len<32)return -ENOTSUP;
    unsigned key=irq_lock();
    memcpy(*buf,host,32);
    (*buf)[24]=ready && k_uptime_get()-seen<1800;
    memset(*buf+26,0,6);
    if((*buf)[24] && k_uptime_get()<viewer_until && k_uptime_get()<physical_until){
        (*buf)[30]=(uint8_t)physical;
        (*buf)[31]=(uint8_t)(physical>>8);
    }
    if((*buf)[24] && k_uptime_get()<battery_until){
        (*buf)[26]=0xb4;
        memcpy(*buf+27,battery,3);
    }
    irq_unlock(key);
    return 32;
}
static int feature_set(const struct device *dev,struct usb_setup_packet *s,int32_t *len,uint8_t **buf){
    uint8_t *p=*buf;
    if(!host[25] && *len==32 && !memcmp(p,"\004OM4",4) && p[8]==7 && p[9]<=1){
        unsigned key=irq_lock();
        int64_t now=k_uptime_get();
        if(!p[9] || now>=viewer_until)physical_until=0;
        viewer_until=p[9]?now+1100:0;
        irq_unlock(key);
        return 0;
    }
    if(host[25]||*len!=32||memcmp(p,"\004OM4",4)||p[8]<1||p[8]>6)return -EINVAL;
    unsigned key=irq_lock();
    memcpy(pending,p,32);
    memcpy(host,p,32);host[23]=1;
    irq_unlock(key);
    return 0;
}
// Only the main thread touches radio commands. Never sign in USB/ESB ISR context.
static void respond(uint8_t status,const uint8_t *data){
    unsigned key=irq_lock();
    if(!pending[0]){
        host[23]=status;
        if(data)memcpy(host+11,data,10);
    }
    irq_unlock(key);
    waiting=false;prepared=false;
}
static uint8_t request[32];
static void bridge_poll(void){
    unsigned key=irq_lock();
    if(pending[0]){
        memcpy(request,pending,32);pending[0]=0;
        waiting=true;prepared=false;until=k_uptime_get()+4500;
    }
    irq_unlock(key);
    if(!waiting)return;
    if(k_uptime_get()>until){respond(9,NULL);return;}
    if(prepared||!ready)return;
    uint8_t *d=command.data;
    memset(d,0,32);
    d[0]=0x90|request[8];
    memcpy(d+1,request+9,14);
    sys_put_le32(++request_id,d+16);
    if(!authenticate(d,mouse_nonce,true)){respond(8,NULL);return;}
    prepared=true;
}
// Called only for a verified uplink. Reuse an ACK slot, never interrupt
// an outstanding transfer. The mouse expires its own lease if a stop is lost.
static struct esb_payload *viewer_ack(struct esb_payload *fallback){
    static struct esb_payload notice={.pipe=0,.length=32};
    static int64_t refresh;
    static bool previous;
    static unsigned stops;
    if(!ready || waiting || prepared)return fallback;
    bool active=viewer_active();
    int64_t now=k_uptime_get();
    if(previous!=active){
        previous=active;
        stops=active?0:2;
        refresh=0;
    }
    if(now<refresh || (!active && !stops))return fallback;
    uint8_t *d=notice.data;
    memset(d,0,32);
    d[0]=0x97;d[1]=active;
    sys_put_le32(++request_id,d+16);
    if(!authenticate(d,mouse_nonce,true))return fallback;
    refresh=now+(active?400:40);
    if(!active)stops--;
    return &notice;
}
static void bridge_frame(uint8_t *frame){
    unsigned lock=irq_lock();
    seen=k_uptime_get();
    if(frame[0]==0x83 && ready){
        physical=0x8000 | frame[1] | ((frame[2]&0x3f)<<8);
        physical_until=seen+1600;
    }
    if(frame[0]==0x82 && ready){
        memcpy(battery,frame+1,3);
        battery_until=seen+5000;
    }
    if(frame[0]==0x80 && (!ready||memcmp(mouse_nonce+5,frame+1,11)))physical_until=battery_until=0;
    irq_unlock(lock);
    if(frame[0]==0x80){
        uint32_t high=sys_get_le32(frame+12);
        if(!ready||memcmp(mouse_nonce+5,frame+1,11)){
            if(ready&&waiting)respond(10,NULL);
            memcpy(mouse_nonce+5,frame+1,11);request_id=high;ready=true;
        }else if(high>request_id)request_id=high;
    }else if(frame[0]==0x81 && prepared && sys_get_le32(frame+2)==request_id){
        respond(frame[1],frame+6);
    }
}
