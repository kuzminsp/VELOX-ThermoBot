#!/bin/bash
cd "$(dirname "$0")/.."
set -e
bash src/build.sh
: "${MONO_PATH:=/usr/lib/mono/4.5}"
mono "$MONO_PATH/mcs.exe" -r:System.Drawing src/{Core,World,test}.cs -out:/tmp/check.exe
for n in 4 8 16; do mono /tmp/check.exe $n; /tmp/test$n </tmp/in$n >/tmp/real$n; cmp /tmp/out$n /tmp/real$n; done
gcc -O2 src/ledtest.c -o /tmp/check_led && /tmp/check_led
mono "$MONO_PATH/mcs.exe" -r:System.Drawing src/{Core,World,serialtest}.cs -out:/tmp/link.exe
python3 src/ptytest.py
