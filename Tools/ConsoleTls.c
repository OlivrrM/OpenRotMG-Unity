/* One BearSSL context per HTTPS request. Only ciphertext crosses the socket.
 * The caller supplies OS entropy and a UTC timestamp. The service name is fixed.
 * ConsoleRoots.h was generated with brssl ta from the ISRG X1 and X2 roots. */
#include <stdlib.h>
#include <string.h>
#include "bearssl.h"
#include "ConsoleRoots.h"

typedef struct {
    br_ssl_client_context client;
    br_x509_trust_anchor roots[TAs_NUM];
    br_x509_minimal_context chain;
    unsigned char buf[BR_SSL_BUFSIZE_BIDI];
} Channel;

void TlsRelease(Channel *p) {
    if (p) {
        volatile unsigned char *b=(volatile unsigned char *)p;
        size_t k=sizeof *p;
        while(k--) *b++=0;
        free(p);
    }
}
Channel *TlsOpen(unsigned char *seed, int days, int seconds) {
    static const uint16_t suites[]={
        BR_TLS_ECDHE_ECDSA_WITH_AES_128_GCM_SHA256,
        BR_TLS_ECDHE_RSA_WITH_AES_128_GCM_SHA256,
        BR_TLS_ECDHE_ECDSA_WITH_CHACHA20_POLY1305_SHA256,
        BR_TLS_ECDHE_RSA_WITH_CHACHA20_POLY1305_SHA256
    };
    Channel *p=(Channel *)calloc(1,sizeof *p);
    br_ssl_engine_context *e;
    if (!p) return NULL;
    e=&p->client.eng;
    InitRoots(p->roots);
    br_ssl_client_init_full(&p->client,&p->chain,p->roots,TAs_NUM);
    br_ssl_engine_set_versions(e,BR_TLS12,BR_TLS12);
    br_ssl_engine_set_suites(e,suites,sizeof suites / sizeof *suites);
    br_x509_minimal_set_time(&p->chain,days,seconds);
    br_ssl_engine_set_buffer(e,p->buf,sizeof p->buf,1);
    br_ssl_engine_inject_entropy(e,seed,48);
    if (!br_ssl_client_reset(&p->client,"game.openrotmg.org",0)) { TlsRelease(p); return NULL; }
    return p;
}
int TlsState(Channel *p) {
    br_ssl_engine_context *e=&p->client.eng;
    int status=br_ssl_engine_current_state(e);
    return (status & BR_SSL_CLOSED) ? -br_ssl_engine_last_error(e) : status;
}
/* Application records and network records are deliberately distinct. */
int TlsRead(Channel *p,int app,unsigned char *dst,int max) {
    size_t n;
    br_ssl_engine_context *e=&p->client.eng;
    unsigned char *src=app ? br_ssl_engine_recvapp_buf(e,&n) : br_ssl_engine_sendrec_buf(e,&n);
    if (!src || max<=0) return 0;
    if (n>(size_t)max) n=max;
    memcpy(dst,src,n);
    if (app) br_ssl_engine_recvapp_ack(e,n); else br_ssl_engine_sendrec_ack(e,n);
    return (int)n;
}
int TlsWrite(Channel *p,int app,unsigned char *src,int count) {
    size_t n;
    br_ssl_engine_context *e=&p->client.eng;
    unsigned char *dst=app ? br_ssl_engine_sendapp_buf(e,&n) : br_ssl_engine_recvrec_buf(e,&n);
    if (!dst || count<=0) return 0;
    if(n>(size_t)count) n=count;
    memcpy(dst,src,n);
    if (app) { br_ssl_engine_sendapp_ack(e,n); br_ssl_engine_flush(e,0); }
    else br_ssl_engine_recvrec_ack(e,n);
    return (int)n;
}
