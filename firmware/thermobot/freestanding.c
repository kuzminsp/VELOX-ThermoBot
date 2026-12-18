/* SPDX-License-Identifier: MIT OR Apache-2.0 */
/* GCC synthesizes aggregate-copy calls even with -fno-builtin. */
typedef __SIZE_TYPE__ size_t;
void *memcpy(void *dst,const void *src,size_t n){
    volatile unsigned char *d=dst;
    const volatile unsigned char *s=src;
    for(size_t i=0;i<n;i++)d[i]=s[i];
    return dst;
}
void *memset(void *dst,int v,size_t n){
    volatile unsigned char *d=dst;
    for(size_t i=0;i<n;i++)d[i]=(unsigned char)v;
    return dst;
}
