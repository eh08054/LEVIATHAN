#!/usr/bin/env bash
# Fast-forwards the game in play mode until a screen to check: ff.sh <event|scene|report|judgment|hearing|end> [yyyy-MM-dd] [1 = keep the city calm]
S="$(dirname "$0")"
T="$(mktemp --suffix=.cs)"
sed "s/\"STOP\"/\"$1\"/; s/\"AFTER\"/\"${2:-2071-01-01}\"/; s/\"GOOD\"/\"${3:-0}\"/" "$S/ff.cs.txt" > "$T"
"$S/exec.sh" "$T"
rm -f "$T"
