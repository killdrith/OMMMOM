#include <psa/crypto.h>
#if !defined(CONFIG_MBEDTLS_ENABLE_HEAP) || CONFIG_MBEDTLS_HEAP_SIZE < 8192
#error "The PSA key allocator needs the Mbed TLS heap"
#endif
#include <zephyr/sys/byteorder.h>
#include <string.h>
#define ALG PSA_ALG_TRUNCATED_MAC(PSA_ALG_HMAC(PSA_ALG_SHA_256),12)
static const volatile uint8_t pairing[48]="OMMMOMPAIRKEY001";
static psa_key_id_t pair_id;
static int pair_init(void){
    uint8_t key[32],any=0;
    for(int i=0;i<32;i++){key[i]=pairing[16+i];any|=key[i];}
    if(!any)return -1;
    int status=psa_crypto_init();if(status)return status;
    psa_key_attributes_t attrs=PSA_KEY_ATTRIBUTES_INIT;
    psa_set_key_usage_flags(&attrs,PSA_KEY_USAGE_SIGN_MESSAGE|PSA_KEY_USAGE_VERIFY_MESSAGE);
    psa_set_key_algorithm(&attrs,ALG);
    psa_set_key_type(&attrs,PSA_KEY_TYPE_HMAC);
    psa_set_key_bits(&attrs,256);
    int rc=psa_import_key(&attrs,key,sizeof(key),&pair_id);
    psa_reset_key_attributes(&attrs);
    if(rc)return rc;
    // Verify both operations locally before attempting radio traffic.
    static const uint8_t msg[]="OMMMOM startup check";
    uint8_t tag[12];size_t n=0;
    rc=psa_mac_compute(pair_id,ALG,msg,sizeof(msg),tag,sizeof(tag),&n);
    if(rc)return rc;
    if(n!=sizeof(tag))return -2;
    return psa_mac_verify(pair_id,ALG,msg,sizeof(msg),tag,n);
}
static bool authenticate(uint8_t *packet,const uint8_t *nonce,bool sign){
    uint8_t buf[36];size_t n=0;
    memcpy(buf,nonce,16);memcpy(buf+16,packet,20);
    if(sign)return psa_mac_compute(pair_id,ALG,buf,sizeof(buf),packet+20,12,&n)==PSA_SUCCESS && n==12;
    return psa_mac_verify(pair_id,ALG,buf,sizeof(buf),packet+20,12)==PSA_SUCCESS;
}
