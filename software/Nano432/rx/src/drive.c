#include <zephyr/kernel.h>
#include <zephyr/drivers/disk.h>
#include <zephyr/usb/class/usbd_msc.h>
#include <string.h>
USBD_DEFINE_MSC_LUN(control, "CONTROL", "OMMMOM", "Control 4.32", "4.32");
static const uint8_t image[]={
#include "drive.inc"
};
static int ok(struct disk_info *d){return 0;}
static int read_disk(struct disk_info *d,uint8_t *out,uint32_t start,uint32_t count){
    if(start>=1440 || count>1440-start)return -EINVAL;
    size_t offset=start*512, len=count*512;
    size_t used=offset<sizeof image?MIN(sizeof image-offset,len):0;
    if(used)memcpy(out,image+offset,used);
    memset(out+used,0,len-used);
    return 0;
}
static int no_write(struct disk_info *d,const uint8_t *in,uint32_t start,uint32_t count){
    return -EROFS;
}
static int ctrl(struct disk_info *d,uint8_t cmd,void *arg){
    switch(cmd){
        case DISK_IOCTL_GET_SECTOR_COUNT: *(uint32_t*)arg=1440;break;
        case DISK_IOCTL_GET_SECTOR_SIZE: *(uint32_t*)arg=512;break;
        case DISK_IOCTL_GET_ERASE_BLOCK_SZ: *(uint32_t*)arg=1;break;
        case DISK_IOCTL_CTRL_INIT: case DISK_IOCTL_CTRL_DEINIT: case DISK_IOCTL_CTRL_SYNC:break;
        default:return -EINVAL;
    }
    return 0;
}
static const struct disk_operations ops={.init=ok,.status=ok,.read=read_disk,.write=no_write,.ioctl=ctrl};
static struct disk_info drive={.name="CONTROL",.ops=&ops};
static int register_drive(void){return disk_access_register(&drive);}
SYS_INIT(register_drive,POST_KERNEL,90);
