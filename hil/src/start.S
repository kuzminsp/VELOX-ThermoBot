.section .init,"ax"
.global _start
_start:
  la sp, _stack
  call main
1: j 1b
