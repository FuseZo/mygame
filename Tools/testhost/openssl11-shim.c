/*
 * libssl.so.1.1 / libcrypto.so.1.1 ปลอมสำหรับชุดทดสอบนอก Unity
 *
 * .NET Core 3.1 (ตัวที่ Tools/testhost/build.sh ใช้) เปิด libssl.so.1.1 หรือ libcrypto.so.1.1
 * ตอนเริ่มทำงาน แต่ Debian 12 มีแค่ OpenSSL 3 ซึ่งเปลี่ยนชื่อและลบฟังก์ชันบางอย่างออกไป
 * ไฟล์นี้จึงสร้าง library ที่
 *   - โยงไปยัง libssl.so.3 / libcrypto.so.3 จริง symbol ส่วนใหญ่จึงหาเจอเองตามปกติ
 *   - แกล้งบอกว่าตัวเองเป็น OpenSSL 1.1.1 (OpenSSL_version_num) ให้ .NET ยอมโหลด
 *   - คืนชื่อฟังก์ชันที่ OpenSSL 3 เปลี่ยนไป เป็น wrapper เล็ก ๆ
 *
 * ไม่ใส่ header ของ openssl เพราะเครื่องที่รันเทสต์มักไม่มี libssl-dev จึงประกาศ prototype เอง
 * ใช้เฉพาะชุดทดสอบที่ไม่ได้เข้ารหัสจริง (เทสต์อ่านไฟล์และคำนวณเท่านั้น)
 */

typedef struct evp_md_st EVP_MD;
typedef struct evp_cipher_st EVP_CIPHER;
typedef struct evp_pkey_st EVP_PKEY;
typedef struct hmac_ctx_st HMAC_CTX;

/* ของจริงใน OpenSSL 3 ให้ค่าขึ้นต้นด้วย 0x30 ซึ่ง .NET Core 3.1 ไม่รับ จึงรายงานเป็น 1.1.1t */
unsigned long OpenSSL_version_num(void)
{
    return 0x101010ffUL;
}

unsigned long SSLeay(int dummy)
{
    (void)dummy;
    return OpenSSL_version_num();
}

const char *OpenSSL_version(int which)
{
    (void)which;
    return "OpenSSL 1.1.1t (test-host shim over the installed OpenSSL 3)";
}

const char *SSLeay_version(int which)
{
    return OpenSSL_version(which);
}

/* EVP_MD_size กับพวกถูกเปลี่ยนชื่อเป็น *_get_* ใน OpenSSL 3 */
int EVP_MD_get_size(const EVP_MD *md);
int EVP_MD_get_block_size(const EVP_MD *md);
int EVP_MD_size(const EVP_MD *md) { return EVP_MD_get_size(md); }
int EVP_MD_block_size(const EVP_MD *md) { return EVP_MD_get_block_size(md); }

int EVP_CIPHER_get_key_length(const EVP_CIPHER *c);
int EVP_CIPHER_get_block_size(const EVP_CIPHER *c);
int EVP_CIPHER_get_iv_length(const EVP_CIPHER *c);
int EVP_CIPHER_get_cipher_nid(const EVP_CIPHER *c);
int EVP_CIPHER_get_flags(const EVP_CIPHER *c);
int EVP_CIPHER_key_length(const EVP_CIPHER *c) { return EVP_CIPHER_get_key_length(c); }
int EVP_CIPHER_block_size(const EVP_CIPHER *c) { return EVP_CIPHER_get_block_size(c); }
int EVP_CIPHER_iv_length(const EVP_CIPHER *c) { return EVP_CIPHER_get_iv_length(c); }
int EVP_CIPHER_nid(const EVP_CIPHER *c) { return EVP_CIPHER_get_cipher_nid(c); }
int EVP_CIPHER_flags(const EVP_CIPHER *c) { return EVP_CIPHER_get_flags(c); }

int EVP_PKEY_get_size(EVP_PKEY *pkey);
int EVP_PKEY_get_bits(const EVP_PKEY *pkey);
int EVP_PKEY_get_security_bits(const EVP_PKEY *pkey);
int EVP_PKEY_get_base_id(const EVP_PKEY *pkey);
int EVP_PKEY_size(EVP_PKEY *pkey) { return EVP_PKEY_get_size(pkey); }
int EVP_PKEY_bits(const EVP_PKEY *pkey) { return EVP_PKEY_get_bits(pkey); }
int EVP_PKEY_security_bits(const EVP_PKEY *pkey) { return EVP_PKEY_get_security_bits(pkey); }
int EVP_PKEY_base_id(const EVP_PKEY *pkey) { return EVP_PKEY_get_base_id(pkey); }

/* ERR_put_error ถูกถอดออกใน OpenSSL 3 แทนที่ด้วย ERR_new / ERR_set_debug / ERR_set_error */
void ERR_new(void);
void ERR_set_debug(const char *file, int line, const char *func);
void ERR_set_error(int lib, int reason, const char *format, ...);
void ERR_put_error(int lib, int func, int reason, const char *file, int line)
{
    (void)func;
    ERR_new();
    ERR_set_debug(file, line, 0);
    ERR_set_error(lib, reason, "%s", "test-host shim");
}

/* SSL_get_peer_certificate เปลี่ยนชื่อเป็น SSL_get1_peer_certificate ใน OpenSSL 3 */
void *SSL_get1_peer_certificate(void *ssl);
void *SSL_get_peer_certificate(void *ssl) { return SSL_get1_peer_certificate(ssl); }

/* HMAC_CTX_init / HMAC_CTX_cleanup ถูกเปลี่ยนชื่อไปแล้วใน OpenSSL รุ่นใหม่ */
int HMAC_CTX_reset(HMAC_CTX *ctx);
void HMAC_CTX_init(HMAC_CTX *ctx) { HMAC_CTX_reset(ctx); }
int HMAC_CTX_cleanup(HMAC_CTX *ctx) { return HMAC_CTX_reset(ctx) == 0; }
