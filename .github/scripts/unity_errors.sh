#!/usr/bin/env bash
# Shows Unity errors as annotations and collects the logs. Never fails by itself.
mkdir -p logs
sudo chmod -R a+rX build Library 2>/dev/null
cp build/Logs/* logs/ 2>/dev/null
# Compile errors are kept by Unity's build system, shader and Android errors by our own log.
sudo grep -rhoaE 'Assets/[A-Za-z0-9_/. ]+\([0-9]+,[0-9]+\): error CS[0-9]+: [^\\"]{0,220}' Library/Bee --include='*.json' --include='*.log' --include='*.txt' --include='*.dag*' 2>/dev/null | sort -u > logs/compile-errors.txt
n=0
while IFS= read -r line; do
  [ -z "$line" ] && continue
  file=$(sed -E 's/\(([0-9]+),.*//' <<<"$line"); at=$(sed -E 's/^[^(]*\(([0-9]+),.*/\1/' <<<"$line")
  echo "::error file=$file,line=$at::${line#*: }"
  n=$((n + 1)); [ $n -ge 9 ] && break
done < logs/compile-errors.txt
echo "$(wc -l < logs/compile-errors.txt) compile errors"
if [ -s logs/compile-errors.txt ]; then
  text=$(sed -E 's/%/%25/g' logs/compile-errors.txt | head -c 30000 | awk '{printf "%s%%0A", $0}')
  echo "::error title=All compile errors::$text"
fi
if [ -s logs/unity-errors.txt ]; then
  text=$(sed -E 's/%/%25/g' logs/unity-errors.txt | head -c 12000 | tr -d '\r' | awk '{printf "%s%%0A", $0}')
  echo "::error title=Unity errors::$text"
fi
exit 0
