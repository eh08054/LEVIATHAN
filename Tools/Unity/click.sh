#!/usr/bin/env bash
# Clicks a visible UI Toolkit button by its text in play mode: click.sh "다음"
S="$(dirname "$0")"
T="$(mktemp --suffix=.cs)"
sed "s/LABEL/$1/" "$S/click.cs.txt" > "$T"
"$S/exec.sh" "$T"
rm -f "$T"
