#pragma once
// Authenticated metadata subcommands. RX 4.3 already forwards the 16-bit offset.
enum { EMPTY_SLOT, VALID_SLOT, DAMAGED_SLOT, UNKNOWN_SLOT, READ_FAILED };
static uint32_t inspection[SLOT/4];
static int inspect_slot(unsigned i){
 if(i>=BANKS || !writable || get_bytes(i*SLOT,inspection,SLOT))return READ_FAILED;
 uint32_t *h=inspection;
 if(h[0]!=MAGIC){
    for(unsigned j=0;j<SLOT/4;j++)if(h[j]!=UINT32_MAX)return UNKNOWN_SLOT;
    return EMPTY_SLOT;
 }
 // A magic word alone is insufficient proof of ownership.
 if(!h[1] || h[2]<48 || h[2]>CAP || (h[4]!=COMMIT && h[8]!=MAGIC))return UNKNOWN_SLOT;
 const uint8_t *blob=(const uint8_t *)(h+8);
 if(h[4]!=COMMIT || (crc(blob,h[2])^h[1])!=h[3])return DAMAGED_SLOT;
 // Preserve intact records of an unsupported format.
 return valid_blob(blob,h[2],false)?VALID_SLOT:UNKNOWN_SLOT;
}
// Last-resort reclaim is separate from repair. Only allow a single reserve
// when a valid current profile exists and every alternative is unknown.
static int reclaim_check(unsigned i){
 if(i<2 || i>=BANKS || bank<0 || (int)i==bank || expected)return 39;
 for(unsigned j=0;j<BANKS;j++){
    int kind=inspect_slot(j);
    if(kind==READ_FAILED)return 38;
    if((int)j==bank){
       if(kind!=VALID_SLOT || inspection[1]!=generation)return 39;
    }else if(kind!=UNKNOWN_SLOT)return 39;
 }
 if(inspect_slot(i)!=UNKNOWN_SLOT || inspection[0]==MAGIC ||
    inspection[4]==COMMIT || inspection[8]==MAGIC)return 39;
 return 0;
}
static int diagnostics(unsigned off,const uint8_t *data,uint8_t *out){
 static int exported=-1;
 static unsigned next_byte;
 static uint32_t exported_sum;
 unsigned i=off&15,cmd=off>>4;
 if(i>=BANKS||!writable)return 38;
 if(cmd==0x7a3 || cmd==0x7a4){
    int rc=reclaim_check(i);
    if(rc)return rc;
    uint32_t digest=crc((const uint8_t *)inspection,SLOT);
    if(cmd==0x7a3){
        exported=i;next_byte=0;exported_sum=digest;
        put32(digest,out);memcpy(out+4,"BACKUP",6);
        return 0;
    }
    if(exported!=(int)i || next_byte!=SLOT || digest!=exported_sum ||
       le32(data)!=digest || memcmp(data+4,"FREE471!",8))return 39;
    exported=-1;
    if(erase_slot(i*SLOT))return 40;
    if(inspect_slot(i)!=EMPTY_SLOT)return 41;
    return 0;
 }
 if(cmd==0x7a1){
    unsigned pos=le16(data);
    if(pos>=SLOT)return 2;
    memset(out,0,10);
    unsigned count=SLOT-pos<10?SLOT-pos:10;
    if(get_bytes(i*SLOT+pos,out,count))return 38;
    if(exported==(int)i && pos==next_byte)next_byte+=count;
    return 0;
 }
 if(cmd!=0x7a0 && cmd!=0x7a2)return 2;
 int kind=inspect_slot(i);
 if(kind==READ_FAILED)return 38;
 uint32_t sum=crc((const uint8_t *)inspection,SLOT);
 if(cmd==0x7a2){
    if(kind!=DAMAGED_SLOT || bank==(int)i || expected || le32(data)!=sum ||
       memcmp(data+4,"REPAIR47",8))return 39;
    if(erase_slot(i*SLOT))return 40;
    kind=inspect_slot(i);
    if(kind!=EMPTY_SLOT)return 41;
    sum=crc((const uint8_t *)inspection,SLOT);
 }
 out[0]=kind;out[1]=bank==(int)i;put32(sum,out+2);
 out[6]=i;out[7]=0x47;out[8]='S';out[9]='D';
 return 0;
}
