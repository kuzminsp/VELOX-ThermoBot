#define HOST
#define main serial_main
#include "hil.c"
#undef main
#include <assert.h>
int main(void){
 unsigned t=65510;
 assert(!led_tick(t,0));
 assert(led_tick(t,1));
 for(unsigned i=1;i<576;i++) assert(led_tick((t+i*6250)&65535,0));
 assert(!led_tick((t+3600000)&65535,0));
 assert(led_tick(50,1));
 assert(led_tick(55,0));
 assert(led_left==3599995);
 return 0;
}
