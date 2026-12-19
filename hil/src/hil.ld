ENTRY(_start)
MEMORY {
 FLASH (rx) : ORIGIN = 0, LENGTH = 16K
 RAM (rw) : ORIGIN = 0x20000000, LENGTH = 2K
}
SECTIONS {
 .text : { KEEP(*(.init)) *(.text*) *(.rodata*) *(.srodata*) } > FLASH
 .data : { *(.data*) *(.sdata*) } > RAM AT>FLASH
 .bss (NOLOAD) : { *(.bss*) *(.sbss*) *(COMMON) } > RAM
 _stack = ORIGIN(RAM)+LENGTH(RAM);
 ASSERT(SIZEOF(.data)==0, "no data init")
 ASSERT(SIZEOF(.bss)<=1152, "insufficient stack")
}
