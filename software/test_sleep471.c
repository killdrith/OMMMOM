#include <stdio.h>
#include <stdint.h>
#include <stdbool.h>
#include <string.h>
#include <assert.h>
#define HOST_TEST
#define __attribute__(x)
static uint8_t mem[98304],fallback[86],blob[16352];
static int fail,steps,n;
static uint32_t crc(const uint8_t*p,unsigned len){
 uint32_t c=~0u;
 while(len--){c^=*p++;for(int i=0;i<8;i++)c=(c>>1)^((c&1)?0xedb88320u:0);}
 return ~c;
}
static unsigned le16(const uint8_t*p){return *p+256*p[1];}
static unsigned le32(const uint8_t*p){return le16(p)+(le16(p+2)<<16);}
static void put32(unsigned v,uint8_t*p){memcpy(p,&v,4);}
static bool storage_open(void){return true;}
static int get_bytes(unsigned off,void *p,unsigned len){assert(off+len<=sizeof(mem));memcpy(p,mem+off,len);return 0;}
static int write_bytes(unsigned off,const void*p,unsigned len){
 assert(off+len<=sizeof(mem)&&!(off%4)&&!(len%4));
 if(++steps==fail){memcpy(mem+off,p,len/2);return -1;}
 memcpy(mem+off,p,len);return 0;
}
static int erase_slot(unsigned off){if(++steps==fail)return -1;memset(mem+off,255,16384);return 0;}
static bool set_resolution(int d){return d!=900;}
static void changed(void){}
static unsigned default_size(void){return 86;}
static uint8_t *default_data(void){return fallback;}
#include "tx471/src/store.h"
#include "tx471/src/actions.h"
static void boot(void){
 generation=0;bank=-1;temporary=false;expected=0;
 boot_store(fallback,86);
}
static uint8_t out[10];
static int run(unsigned op,unsigned off,const void *data,int len){
 uint8_t q[20]={0x90|op,off,off>>8};
 if(len)memcpy(q+3,data,len);
 return execute(q,out);
}
static int send(int persist,int broken){
 uint32_t hash=crc(blob,n)^broken;
 assert(!run(2,n,&hash,4));
 assert(run(3,12,0,0)==3);
 for(int i=0;i<n;i+=12)assert(!run(3,i,blob+i,n-i<12?n-i:12));
 steps=0;
 return run(4,persist,&hash,4);
}
#include "test_bridge44.h"
#include "tx471/src/wheel_actions.h"
#include "tx471/src/controls.h"
static void wheel_profile(const char *path){
 FILE *fp=fopen(path,"rb");assert(fp);n=fread(blob,1,sizeof(blob),fp);fclose(fp);
 assert(!send(1,0));boot();assert(size_live==n&&!memcmp(live,blob,n));
 memset(player,0,sizeof player);
}
static void check_wheel(void){
 unsigned buttons=7;
 assert(route_detent(1)==1&&route_detent(-1)==-1&&wheel_inputs(&buttons)==0&&buttons==7);
 wheel_profile("test424/wheel-profile.bin");
 assert(!valid_blob(blob,n-4,false));
 struct controls c={0};
 sample(&c,0,0,0);sample(&c,0,1,1);sample(&c,0,3,2);
 sample(&c,0,2,3);sample(&c,0,0,4);
 sample(&c,0,2,5);sample(&c,0,3,6);
 assert(!c.scroll && pending_wheel.count==3);
 int a=0,b=0,prev=0;
 for(int t=0;t<160;t+=2){
   unsigned raw=t<100?7:3;
   uint16_t inputs=wheel_inputs(&raw);
   assert(raw==3);
   uint8_t data[16]={3};
   collect(inputs,t,data);
   assert(data[0]==3);
   assert((data[4]&2)==(t<100?2:0));
   if(data[6]==4){assert(data[4]&1);if(!prev)a++;}
   if(data[6]==5){assert(a==2);if(!prev)b++;}
   prev=data[6];
 }
 assert(a==2&&b==1&&!prev&&!pending_wheel.count);
 wheel_profile("test424/wheel-mixed.bin");
 assert(route_detent(1)==1&&route_detent(-1)==0&&!pending_wheel.count);
 uint8_t report[16]={0};buttons=4;
 collect(wheel_inputs(&buttons),0,report);assert(!buttons&&report[0]==4);
 memset(report,0,16);collect(wheel_inputs(&buttons),10,report);assert(!report[0]);
 use_blob(fallback,86);buttons=4;
 assert(route_detent(1)==1&&route_detent(-1)==-1&&wheel_inputs(&buttons)==0&&buttons==4);
 puts("PASS wheel detents, shortcut release, macro, held middle, simultaneous buttons, disabled, native, saved and legacy profiles");
}
int main(void){
 FILE *f=fopen("test424/profile.bin","rb");assert(f);n=fread(blob,1,sizeof(blob),f);fclose(f);
 memset(mem,255,sizeof(mem));
 put32(MAGIC,fallback);put32(1250+(500<<16),fallback+4);fallback[8]=2;
 fallback[12]='{';fallback[13]='}';
 for(int i=14;i<86;i+=8){fallback[i+1]=1;fallback[i+4]=1;fallback[i+5]=104+(i-14)/8;}
 boot();test_bridge();assert(valid_blob(live,86,false));assert(!send(0,0)&&temporary);
 assert(!run(6,0,NULL,0)&&!temporary&&size_live==86);
 assert(send(1,1)==4);assert(!send(1,0));boot();assert(bank==0&&generation==1&&!memcmp(live,blob,n));
 uint8_t mapped[16]={0};collect(1,0,mapped);assert(mapped[4]==1&&mapped[6]==6);
 for(int i=0;i<n;i+=10){assert(!run(5,i,NULL,0));assert(!memcmp(out,blob+i,n-i<10?n-i:10));}
 blob[4]=900&255;blob[5]=900>>8;assert(send(1,0)==6);
 blob[4]=800&255;blob[5]=800>>8;
 for(fail=1;fail<=4;fail++){int codes[]={0,26,27,28,33};assert(send(1,0)==codes[fail]);boot();assert(generation==1&&le16(live+4)==1250);memset(mem+SLOT,255,SLOT);}
 fail=0;assert(!send(1,0));boot();assert(generation==2&&le16(live+4)==800);
 mem[SLOT+32+50]^=2;boot();assert(generation==1&&bank==0);
 uint8_t req[12]={0};
 assert(!run(1,0x7a00,NULL,0)&&out[0]==VALID_SLOT&&out[1]==1);
 memcpy(req,out+2,4);memcpy(req+4,"REPAIR47",8);
 assert(run(1,0x7a20,req,12)==39);
 assert(!run(1,0x7a01,NULL,0)&&out[0]==DAMAGED_SLOT&&out[1]==0);
 uint8_t backup[SLOT];
 for(int j=0;j<SLOT;j+=10){
  uint8_t pos[2]={j,j>>8};assert(!run(1,0x7a11,pos,2));
  memcpy(backup+j,out,SLOT-j<10?SLOT-j:10);
 }
 assert(!memcmp(backup,mem+SLOT,SLOT));
 put32(crc(backup,SLOT),req);req[3]^=1;
 assert(run(1,0x7a21,req,12)==39);req[3]^=1;
 assert(!run(1,0x7a21,req,12)&&out[0]==EMPTY_SLOT);
 assert(run(1,0x7a21,req,12)==39);
 assert(run(1,0x7a26,req,12)==38);
 boot();assert(bank==0&&generation==1);
 mem[SLOT]=0;assert(!run(1,0x7a01,NULL,0)&&out[0]==UNKNOWN_SLOT);
 memcpy(req,out+2,4);assert(run(1,0x7a21,req,12)==39);
 puts("PASS slot scan, full backup, stale backup rejection, valid and unknown protections, verified erase, replay and bounds");
 assert(!send(1,0));boot();assert(bank==2&&mem[SLOT]==0);
 // First slot occupied, no existing OMMMOM profile. Preserve even a single nonempty byte.
 memset(mem,255,sizeof mem);mem[SLOT-1]=17;boot();
 assert(bank==-1&&!send(1,0));boot();assert(bank==1&&generation==1);
 for(int k=0;k<8;k++){
   assert(!send(1,0));boot();
   assert(bank==(k%2?1:2)&&generation==2+k&&mem[SLOT-1]==17&&!memcmp(live,blob,n));
 }
 // Both original slots occupied. Interrupted updates leave the previous profile usable.
 memset(mem,255,sizeof mem);mem[0]=4;mem[SLOT+80]=90;boot();
 assert(!send(1,0));boot();assert(bank==2&&generation==1);
 for(fail=1;fail<=4;fail++){
   int codes[]={0,26,27,28,33};assert(send(1,0)==codes[fail]);boot();
   memset(mem+3*SLOT,255,SLOT);assert(bank==2&&generation==1&&mem[0]==4&&mem[SLOT+80]==90);
 }
 fail=0;assert(!send(1,0));boot();assert(bank==3&&generation==2);
 assert(!run(6,0,NULL,0)&&!memcmp(live,blob,n));
 memset(mem,0x72,sizeof mem);boot();assert(send(1,0)==37&&steps==0);
 for(unsigned i=0;i<sizeof mem;i++)assert(mem[i]==0x72);
 assert(run(1,0x7a32,NULL,0)==39);
 memset(mem+SLOT,255,SLOT);boot();assert(!send(1,0));boot();
 assert(bank==1&&send(1,0)==37);
 assert(run(1,0x7a30,NULL,0)==39&&run(1,0x7a31,NULL,0)==39);
 assert(!run(1,0x7a32,NULL,0));memcpy(req,out,4);memcpy(req+4,"FREE471!",8);
 assert(run(1,0x7a42,req,12)==39);
 for(int j=0;j<SLOT;j+=10){
   uint8_t pos[2]={j,j>>8};assert(!run(1,0x7a12,pos,2));
 }
 mem[2*SLOT]^=1;assert(run(1,0x7a42,req,12)==39);mem[2*SLOT]^=1;
 assert(!run(1,0x7a42,req,12));assert(run(1,0x7a42,req,12)==39);
 assert(run(1,0x7a33,NULL,0)==39);
 for(int k=0;k<6;k++){assert(!send(1,0));boot();assert(bank==(k%2?1:2)&&generation==2+k);}
 for(unsigned i=0;i<sizeof mem;i++)if(i<SLOT||i>=3*SLOT)assert(mem[i]==0x72);
 puts("PASS full storage recovery, partial backup refusal, stale guard, repeated saves and reboot");
 puts("PASS occupied first and both legacy banks, repeated saves, interrupted reserve writes, reboot, restore, full storage unchanged");
 memset(mem,255,sizeof mem);boot();check_wheel();
 use_blob(fallback,86);
 assert(idle_stage(59999)==0&&idle_stage(60000)==1&&idle_stage(300000)==2&&idle_stage(900000)==3&&idle_stage(3600000)==4);
 wheel_profile("test424/quick.bin");
 assert(idle_stage(4999)==0&&idle_stage(5000)==1&&idle_stage(10000)==2&&idle_stage(20000)==3&&idle_stage(30000)==4);
 blob[12+le16(blob+8)-6]=1;assert(send(1,0)==4);boot();assert(idle_stage(10000)==2);
 puts("PASS saved stages, legacy defaults and invalid threshold rejection");
 puts("PASS - app profile, shortcut, readback, temporary restore, CRC, DPI rejection, four interrupted saves, power cycle, corrupt bank fallback, unknown storage");
}


