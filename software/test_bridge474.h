// Exercise the actual receiver dispatcher and TX store without the radio driver.
#include <errno.h>
struct esb_payload {int pipe,length;uint8_t data[32];};
struct device{int unused;};
struct usb_setup_packet{int wValue;};
static int64_t clock_ms=100;
#define k_uptime_get() clock_ms
#define irq_lock() 0
#define irq_unlock(k) (void)(k)
#define sys_put_le32 put32
#define sys_get_le32 le32

static bool authenticate(uint8_t *msg,uint8_t *nonce,bool sign){
 assert(sign&&!memcmp(nonce,"CFG4",5));return true;
}
#include "Nano432/rx/src/bridge.h"
static int exchange(unsigned op,unsigned off,const void*d,int len){
 static unsigned token;
 uint8_t b[32]={4,'O','M','4'},*p=b,frame[32]={0x81};
 struct usb_setup_packet setup={0x304};int size=32;
 put32(++token,b+4);b[8]=op;b[9]=off;b[10]=off>>8;
 if(len)memcpy(b+11,d,len);
 assert(!feature_set(NULL,&setup,&size,&p));
 bridge_poll();assert(prepared&&waiting);
 put32(request_id-1,frame+2);bridge_frame(frame);assert(waiting);
 put32(request_id,frame+2);frame[1]=execute(command.data,frame+6);
 bridge_frame(frame);assert(!waiting);
 assert(feature_get(NULL,&setup,&size,&p)==32);
 assert(le32(b+4)==token&&b[24]);memcpy(out,b+11,10);return b[23];
}
static void test_bridge(void){
 uint8_t hello[32]={0x80,2};bridge_frame(hello);

 uint8_t report[32],*buf=report,vis[32]={0x83},bat[32]={0x82,0x83,0x44,0x0f};
 int size=32;
 bridge_frame(bat);
 struct esb_payload fallback={0}, *notice;
 uint8_t req[32]={4,'O','M','4',0,0,0,0,7,1},*rq=req;
 assert(viewer_ack(&fallback)==&fallback);
 assert(!feature_set(NULL,NULL,&size,&rq));
 assert(!pending[0] && !host[23]);
 waiting=true;assert(viewer_ack(&fallback)==&fallback);waiting=false;
 notice=viewer_ack(&fallback);
 assert(notice!=&fallback && notice->data[0]==0x97 && notice->data[1]==1);
 assert(viewer_ack(&fallback)==&fallback);
 clock_ms+=450;assert(viewer_ack(&fallback)!=&fallback);
 req[9]=0;assert(!feature_set(NULL,NULL,&size,&rq));
 notice=viewer_ack(&fallback);
 assert(notice!=&fallback && !notice->data[1]);
 clock_ms+=50;assert(viewer_ack(&fallback)!=&fallback);
 clock_ms+=50;assert(viewer_ack(&fallback)==&fallback);
 req[9]=1;assert(!feature_set(NULL,NULL,&size,&rq));
 assert(viewer_ack(&fallback)->data[1]);
 clock_ms+=1101;assert(!viewer_active());
 assert(viewer_ack(&fallback)!=&fallback && !notice->data[1]);
 assert(!feature_set(NULL,NULL,&size,&rq));
 puts("PASS hidden by default, renewal, stop, lost app, profile command priority");
 for(unsigned i=0;i<16384;i++){
   vis[1]=i;vis[2]=i>>8;bridge_frame(vis);
   assert(feature_get(NULL,NULL,&size,&buf)==32);
   assert(le16(report+30)==(0x8000|i));
   assert(report[26]==0xb4 && !memcmp(report+27,bat+1,3));
 }
 clock_ms+=1650;feature_get(NULL,NULL,&size,&buf);assert(!le16(report+30));
 bridge_frame(vis);hello[1]++;bridge_frame(hello);
 feature_get(NULL,NULL,&size,&buf);assert(!le16(report+30));
 puts("PASS all 16384 physical button combinations, battery coexistence, expiration and restart");
 unsigned hash=crc(blob,n);
 assert(!exchange(1,0,NULL,0)&&le16(out+4)==86);
 assert(!exchange(2,n,&hash,4));
 for(int i=0;i<n;i+=12)assert(!exchange(3,i,blob+i,n-i<12?n-i:12));
 assert(!exchange(4,0,&hash,4)&&out[6]&&le32(out)==hash);
 for(int i=0;i<n;i+=10){assert(!exchange(5,i,NULL,0));assert(!memcmp(out,blob+i,n-i<10?n-i:10));}
 assert(!exchange(6,0,NULL,0)&&!out[6]);
 memcpy(pending,host,32);bridge_poll();clock_ms+=5000;bridge_poll();assert(host[23]==9&&!waiting);
 memcpy(pending,host,32);bridge_poll();hello[1]++;bridge_frame(hello);assert(host[23]==10&&!waiting);
 puts("PASS - receiver reports, request IDs, full transfer, restore, timeout, restart");
}
