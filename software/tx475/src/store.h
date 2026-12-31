#pragma once
#include <stdint.h>
#include <string.h>
#include <stdbool.h>
#ifndef HOST_TEST
#include <zephyr/storage/flash_map.h>
#include <zephyr/sys/crc.h>
#define crc(p,n) crc32_ieee(p,n)
#define le16 sys_get_le16
#define le32 sys_get_le32
#define put32 sys_put_le32
static const struct flash_area *area,*reserve;
BUILD_ASSERT(DT_REG_ADDR(DT_NODELABEL(code_partition))+DT_REG_SIZE(DT_NODELABEL(code_partition))==0xd0000);
static bool reserve_ready;
static bool storage_open(void){
 reserve_ready=flash_area_open(FIXED_PARTITION_ID(profile_reserve),&reserve)==0 &&
        reserve->fa_size==65536 && reserve->fa_off==0xd0000 &&
        device_is_ready(reserve->fa_dev) && flash_area_align(reserve)<=4;
 if(!reserve_ready)return false;
 return flash_area_open(FIXED_PARTITION_ID(storage_partition),&area)==0 &&
        area->fa_size==32768 && area->fa_off==0xec000 &&
        device_is_ready(area->fa_dev) && flash_area_align(area)<=4;
}
static int get_bytes(unsigned off,void *p,unsigned n){return flash_area_read(off<32768?area:reserve,off<32768?off:off-32768,p,n);}
static int write_bytes(unsigned off,const void *p,unsigned n){return flash_area_write(off<32768?area:reserve,off<32768?off:off-32768,p,n);}
static int erase_slot(unsigned off){return flash_area_erase(off<32768?area:reserve,off<32768?off:off-32768,16384);}
#endif
#include "idle.h"
#define CAP 16352
#define SLOT 16384
#define BANKS 6
#define COMMIT 0x344b4f21
#define MAGIC 0x344d4d4f
enum { WHEEL_UP=9, WHEEL_DOWN, MIDDLE_CLICK, INPUT_COUNT };
static const uint8_t *programs[INPUT_COUNT];
static uint8_t live[CAP] __attribute__((aligned(4))),stage[CAP] __attribute__((aligned(4)));
static uint32_t generation,live_crc;
static int bank=-1;
static unsigned size_live,expected,received;
static uint32_t expected_crc;
static bool writable,temporary;
static bool valid_blob(const uint8_t *p,unsigned n,bool install){
 if(n<48||n>CAP||le32(p)!=MAGIC)return false;
 unsigned d=le16(p+4),h=le16(p+6),j=le16(p+8);
 if(!d||d<100||d>26000||d%50||!(h==125||h==250||h==500||h==1000)||j<2||12+j>n)return false;
 if(!timings(p,j,install))return false;
 unsigned pos=12+j;
 for(int i=0;i<INPUT_COUNT;i++){
    // Nine-slot profiles and the factory profile use native wheel behavior.
    if(i==WHEEL_UP && pos==n){
        if(install)for(int k=i;k<INPUT_COUNT;k++)programs[k]=NULL;
        return true;
    }
    if(pos+4>n||p[pos]>(i<WHEEL_UP?1:2))return false;
    if(i>=WHEEL_UP && p[pos]==2 && le16(p+pos+1))return false;
    unsigned count=le16(p+pos+1);
    if(count>1023||pos+4+count*4>n)return false;
    if(install)programs[i]=p[pos]==2?NULL:p+pos;
    pos+=4;
    for(unsigned k=0;k<count;k++,pos+=4){
        unsigned op=p[pos],key=p[pos+1];
        if(op>2||key>=144||(!op&&(!le16(p+pos+2)||le16(p+pos+2)>10000)))return false;
    }
 }
 return pos==n;
}
static void use_blob(const uint8_t *p,unsigned n){
 memcpy(live,p,n);size_live=n;live_crc=crc(live,n);
 valid_blob(live,n,true);
}
static bool load_slot(int i,uint32_t *gen,unsigned *n){
 uint32_t head[5];
 if(get_bytes(i*SLOT,head,sizeof(head))||head[0]!=MAGIC||head[4]!=COMMIT||
    !head[1]||head[2]>CAP||get_bytes(i*SLOT+32,stage,head[2]))return false;
 if((crc(stage,head[2])^head[1])!=head[3]||!valid_blob(stage,head[2],false))return false;
 *gen=head[1];*n=head[2];return true;
}
static void boot_store(const uint8_t *defaults,unsigned length){
 use_blob(defaults,length);
 writable=storage_open();
 if(!writable)return;
 for(int i=0;i<BANKS;i++){
    uint32_t g;unsigned n;
    if(load_slot(i,&g,&n)&&g>generation){
        bank=i;generation=g;use_blob(stage,n);
    }
 }
}
#include "diagnostics.h"
static int store_blob(unsigned n){
 if(!writable)return 20;
 if(generation==UINT32_MAX)return 21;
 // Prefer legacy slots. Skip occupied slots and never erase the active copy.
 int i;
 unsigned off=0;
 uint32_t h[5]={MAGIC,generation+1,n,crc(stage,n)^(generation+1),COMMIT};
 uint32_t scratch[32];
 for(i=0;i<BANKS;i++){
    if(i==bank)continue;
    off=i*SLOT;
    int kind=inspect_slot(i);
    if(kind==READ_FAILED)return 22;
    if(kind==VALID_SLOT || kind==EMPTY_SLOT)break;
 }
 if(i==BANKS)return 37;
 if(erase_slot(off))return 26;
 if(write_bytes(off,h,16))return 27;
 if(write_bytes(off+32,stage,(n+3)&~3u))return 28;
 if(get_bytes(off,scratch,16))return 29;
 if(memcmp(scratch,h,16))return 30;
 for(unsigned j=0;j<n;j+=sizeof(scratch)){
    unsigned m=n-j<sizeof(scratch)?n-j:sizeof(scratch);
    if(get_bytes(off+32+j,scratch,m))return 31;
    if(memcmp(scratch,stage+j,m))return 32;
 }
 if(write_bytes(off+16,h+4,4))return 33;
 if(get_bytes(off+16,scratch,4))return 34;
 if(scratch[0]!=COMMIT)return 35;
 generation++;bank=i;return 0;
}
// 1 metadata, 2 begin, 3 data, 4 apply/save, 5 read, 6 restore saved copy.
static int execute(const uint8_t *q,uint8_t *out){
 unsigned op=q[0]&15,off=le16(q+1);
 const uint8_t *data=q+3;
 if(op==1 && (off&0xff00)==0x7a00)return diagnostics(off,data,out);
 if(op==2){
    received=expected=0;
    if(off<48||off>CAP)return 2;
    expected=off;expected_crc=le32(data);return 0;
 }
 if(op==3){
    if(off!=received||off>=expected)return 3;
    unsigned count=expected-off<12?expected-off:12;
    memcpy(stage+off,data,count);received+=count;return 0;
 }
 if(op==4){
    unsigned n=expected;expected=0;
    if(off>1||!n||n!=received||crc(stage,n)!=expected_crc||
       le32(data)!=expected_crc||!valid_blob(stage,n,false))return 4;
    if(!set_resolution(le16(stage+4))){set_resolution(le16(live+4));return 6;}
    int err=off?store_blob(n):0;
    if(err){set_resolution(le16(live+4));return err;}
    use_blob(stage,n);temporary=!off;changed();
 }else if(op==5){
    if(off>=size_live)return 2;
    memcpy(out,live+off,size_live-off<10?size_live-off:10);return 0;
 }else if(op==6){
    expected=0;
    unsigned n;uint32_t g;
    if(bank>=0){
        if(!load_slot(bank,&g,&n)||g!=generation)return 36;
    }else{n=default_size();memcpy(stage,default_data(),n);}
    if(!set_resolution(le16(stage+4))){set_resolution(le16(live+4));return 6;}
    use_blob(stage,n);temporary=false;changed();
 }else if(op!=1)return 2;
 put32(live_crc,out);out[4]=size_live;out[5]=size_live>>8;
 out[6]=temporary;out[7]=writable?3:0;out[8]=generation;out[9]=generation>>8;return 0;
}
