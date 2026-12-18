ENTRY(_start)
MEMORY { FLASH(rx) : ORIGIN = 0, LENGTH = 16K
 RAM(rw) : ORIGIN = 0x20000000, LENGTH = 2K }
SECTIONS {
 .text : { KEEP(*(.text.start)) *(.text*) *(.rodata*) } > FLASH
 .report (NOLOAD) : { KEEP(*(.report)) } > RAM
 .brain (NOLOAD) : { KEEP(*(.brain)) } > RAM
 .table (NOLOAD) : { KEEP(*(.table)) } > RAM
 .timing 0x200003c0 (NOLOAD) : { KEEP(*(.timing)) } > RAM
 .energy 0x200003fc (NOLOAD) : { KEEP(*(.energy)) } > RAM
 .data : { *(.data*) *(.sdata*) } > RAM AT> FLASH
 .bss (NOLOAD) : { *(.bss*) *(.sbss*) *(COMMON) } > RAM
 __stack_top = ORIGIN(RAM)+LENGTH(RAM);
 ASSERT(SIZEOF(.report)==64, "report ABI")
 ASSERT(SIZEOF(.brain)==0 || SIZEOF(.brain)==180 || SIZEOF(.brain)==316 || SIZEOF(.brain)==588, "brain ABI")
 ASSERT(SIZEOF(.table)==0 || SIZEOF(.table)==576, "table ABI")
 ASSERT(SIZEOF(.timing)==28, "timing ABI")
 ASSERT(ADDR(.timing)==ORIGIN(RAM)+960, "timing address")
 ASSERT(SIZEOF(.energy)==4, "energy ABI")
 ASSERT(ADDR(.energy)==ORIGIN(RAM)+1020, "energy address")
 ASSERT(SIZEOF(.data)==0 && SIZEOF(.bss)==0, "unexpected startup data")
 /DISCARD/ : { *(.comment) *(.eh_frame*) }
}
