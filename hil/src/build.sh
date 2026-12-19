#!/bin/bash
set -eu
cd "$(dirname "$0")"
for n in 4 8 16;do
 out=../firmware/TinyBrain-$n
 riscv64-unknown-elf-gcc -march=rv32ec_zicsr -mabi=ilp32e -DBRAIN_N=$n -Os -ffreestanding -fno-builtin -msmall-data-limit=0 -nostdlib -Wl,--build-id=none,-T,hil.ld start.S hil.c -lgcc -o $out.elf
 riscv64-unknown-elf-size $out.elf
 riscv64-unknown-elf-objcopy -O binary $out.elf $out.bin
 riscv64-unknown-elf-objcopy -O ihex --change-addresses 0x08000000 $out.elf $out.hex
 gcc -O2 -DHOST -DBRAIN_N=$n hil.c -o /tmp/test$n
done
