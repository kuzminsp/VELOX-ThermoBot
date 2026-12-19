// SPDX-License-Identifier: MIT OR Apache-2.0
#include "brain.h"
typedef unsigned int u32;
typedef unsigned char byte;
static int sleeping;
static struct brain b;
static u32 rng,seq,t0,d0,e0,h0,a0;
static byte req[16],ans[16],last[16],cached[16];
static u32 crc(const byte *p,int n){
 u32 c=65535;
 while(n--){c^=(u32)*p++<<8;for(int j=0;j<8;j++)c=(c<<1)^((c&32768)?4129:0);}
 return c&65535;
}
static u32 get(int i){return req[i]+(req[i+1]<<8);}
static void put(int i,u32 v){ans[i]=v;ans[i+1]=v>>8;}
static int frame(void){
 if(req[0]!=0xa5||req[1]!=0x5a||req[3]!=15||get(14)!=crc(req,14))return 0;
 u32 n=get(4),t=get(6),d=get(8),e=get(10),h=get(12);
 if(req[2]==4||req[2]==5){
  if(n||seq==65535)return 0;
  if(req[2]==4){
   if(seq||req[12]<125||req[12]>249||req[13]!=BRAIN_N)return 0;
   for(int j=0;j<6;j++)if(req[6+j]>4)return 0;
   for(int j=0;j<8;j++)genes[j]=req[6+j];
  }
  for(int j=0;j<6;j++)ans[j]=req[j];
  ans[0]=90;ans[1]=165;
  for(int j=0;j<8;j++)ans[j+6]=genes[j];
  put(14,crc(ans,14));return 1;
 }
 // Stateless 8-byte blocks; even duplicate writes never train the brain.
 if(req[2]==2||req[2]==3){
  if(seq==65535||n>=sizeof b.w/8)return 0;
  byte *p=(byte*)b.w+8*n;
  if(req[2]==2){
   if(seq!=0)return 0;
   for(int i=6;i<14;i+=2)if((short)get(i)<-512||(short)get(i)>512)return 0;
   for(int i=0;i<8;i++)p[i]=req[i+6];
  }
  ans[0]=90;ans[1]=165;ans[2]=req[2];ans[3]=15;put(4,n);
  for(int i=0;i<8;i++)ans[6+i]=p[i];
  put(14,crc(ans,14));return 1;
 }
 if(req[2]==0&&n==0){
  for(int j=0;j<6;j++)genes[j]=2;
  genes[6]=187;genes[7]=BRAIN_N;
  sleeping=0;brain_reset(&b);seq=t0=d0=e0=h0=a0=0;rng=0x12345678;
 }else{
  int beacon=d>>10;d&=1023;if(beacon>4)return 0;
  if(req[2]!=1||!n||t>1023||d>1023)return 0;
  if(n==seq){for(int i=0;i<16;i++)if(last[i]!=req[i])return 0;for(int i=0;i<16;i++)ans[i]=cached[i];return 1;}
  if(n!=seq+1||seq==65535)return 0;
  int dt=seq?(int)t-(int)t0:0,dd=seq?(int)d-(int)d0:0;
  int x[8]={((int)t-512)/4,brain_clip(dt*4,-127,127),((int)d-512)/4,brain_clip(dd*2,-127,127),
            ((int)e-32768)/256,((int)h-32768)/256,(int)(a0&3)*64-96,(int)(a0>>2)*64-96};
  x[1]=brain_clip(x[1]*(2+genes[5])/4,-127,127);
  rng=brain_rng(rng);brain_encode(&b,x,1);int scores[16];brain_scores(&b,scores);
  int loss=(int)e0-(int)e,dh=(int)h-(int)h0;
  int r=seq?brain_clip(2+((t>=471&&t<=511)?12:0)+brain_clip(dh/8,-96,24)-(loss>0?loss/8:0)-(d<154?(154-(int)d)/16:0)-(e?0:128),-256,64):0;
  if(seq){brain_update(&b,a0,r,e?scores[brain_score_best(scores,rng)]:0);scores[a0]=brain_q(&b,a0,0);}
  a0=((((rng>>16)&3)*2+((rng>>18)&1))>=genes[0])?brain_score_best(scores,rng):(rng&15);
int eco=genes[6]%5,risk=(genes[6]/5)%5,wake=(genes[6]-125)/25;
   int hunger=14000+eco*1800-risk*1400-(int)e;
   int diff=t>491?t-491:491-t;
   int rest=diff<=(sleeping!=0?21+wake*4:19) && hunger<8500;
   if(beacon==4 && e<24000 && diff<100)rest=1;
   sleeping=rest;
   if(rest!=0)a0=0;
   else if(hunger>0 && beacon>0 && beacon<4){
    if(d<45)a0=12;
    else a0=beacon==1?3:beacon==2?15:12;
   }
   seq=n;t0=t;d0=d;e0=e;h0=h;put(8,r);
 }
 if(!seq)put(8,0);
 ans[0]=0x5a;ans[1]=0xa5;ans[2]=req[2];ans[3]=15;put(4,seq);ans[6]=a0|(sleeping<<7)|(genes[4]<<4);ans[7]=BRAIN_N;
 put(10,b.updates);put(12,crc((const byte*)b.w,sizeof b.w));put(14,crc(ans,14));
 for(int i=0;i<16;i++){last[i]=req[i];cached[i]=ans[i];}
 return 1;
}
// PC1 active high. Poll between UART characters, never inside a bit.
static u32 led_left,led_prev;
static int led_tick(u32 now,int birth){
 if(birth)led_left=3600000u; // 150 ms at 24 MHz
 else if(led_left){
  u32 delta=(now-led_prev)&65535u;
  led_left=delta>=led_left?0:led_left-delta;
 }
 led_prev=now;
 return led_left!=0;
}
#ifdef HOST
#include <stdio.h>
int main(void){seq=65535;while(fread(req,1,16,stdin)==16)if(frame()){fwrite(ans,1,16,stdout);fflush(stdout);}return 0;}
#else
#define REG(a) (*(volatile u32*)(a))
#define CNT REG(0x40000024)
#define SR REG(0x40013800)
#define DR REG(0x40013804)
static void pulse(int birth){
 if(birth||led_left){
  int on=led_tick(CNT,birth);
  if(birth||!on)REG(0x40011010)=on?2u:(2u<<16);
 }
}
// HSI 24 MHz, TIM2 prescaler 0. PC4 idles high. 625 timer ticks per bit.
static void send(byte v){
 u32 bits=((u32)v<<1)|512,start=CNT;
 for(int i=0;i<10;i++){
  REG(0x40011010)=(bits&1)?16u:(16u<<16);
  bits>>=1;start+=625;while(((CNT-start)&65535)>=32768){}
 }
}
void main(void){
 seq=65535;
 REG(0x40021004)=0;
 REG(0x40021018)|=(1<<14)|(1<<5)|(1<<4)|1;
 REG(0x4002101c)|=1;
 led_left=led_prev=0;
 REG(0x40011010)=16u|(2u<<16);
 REG(0x40011000)=(REG(0x40011000)&~0xf00f0u)|0x20020;
 REG(0x40011410)=64;
 REG(0x40011400)=(REG(0x40011400)&~0xf000000u)|0x8000000;
 REG(0x40000028)=0;REG(0x4000002c)=65535;REG(0x40000014)=1;REG(0x40000000)=1;
 REG(0x40013808)=625;REG(0x4001380c)=0x2004;
 int k=0;
 for(;;){
  pulse(0);
  u32 sr=SR;if(!(sr&47))continue;
  byte v=DR;if(sr&15){k=0;continue;}
  if(!k&&v!=165)continue;
  if(k==1&&v!=90){k=v==165;continue;}
  req[k++]=v;
  if(k==16){
   if(frame()){
    if(req[2]==0)pulse(1);
    for(int i=0;i<16;i++){send(ans[i]);pulse(0);}
    k=0;
   }
   else{
    int j=1;while(j<16&&req[j]!=165)j++;
    k=16-j;for(int i=0;i<k;i++)req[i]=req[i+j];
   }
  }
 }
}
#endif
