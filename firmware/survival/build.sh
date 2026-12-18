#!/usr/bin/env bash
set -euo pipefail
cd "$(dirname "$0")"
out="${1:-out}"
mkdir -p "$out"
names=(random table mlp reservoir still reservoir4 reservoir16 reservoir-decay pwm-test)
for i in 0 1 2 3 4 5 6 7 8; do
 name="${names[$i]}"
 n=8; if [[ "$i" == 5 ]]; then n=4; elif [[ "$i" == 6 ]]; then n=16; fi
 riscv64-unknown-elf-gcc -march=rv32ec_zicsr -mabi=ilp32e -Os -ffreestanding -fno-builtin -fno-pic -msmall-data-limit=0 -nostdlib -nostartfiles -Wl,--build-id=none,-T,link.ld,-Map,"$out/survival-$name.map" -DMODE="$i" -DBRAIN_N="$n" ../thermobot/start.S main.c ../thermobot/freestanding.c -o "$out/survival-$name.elf"
 riscv64-unknown-elf-objcopy -O binary "$out/survival-$name.elf" "$out/survival-$name.bin"
 riscv64-unknown-elf-size "$out/survival-$name.elf"
 test "$(wc -c < "$out/survival-$name.bin")" -le 16384
done
