#!/bin/bash
cd "$(dirname "$0")/.."
bash src/build.sh
set -e
mcs -r:System.Drawing src/{Core,World,test}.cs -out:/tmp/check.exe
for n in 4 8 16; do mono /tmp/check.exe $n; /tmp/test$n </tmp/in$n >/tmp/real$n; cmp /tmp/out$n /tmp/real$n; done
