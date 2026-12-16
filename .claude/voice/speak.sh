#!/bin/bash
# usage: speak.sh <text file> <out.html>
# Reads the text in Kokoro voice af_nicole (speed 1.125, volume x2 with limiter)
# and writes an HTML page with an autoplay audio element. Send it with
# SendUserFile display "render".
set -euo pipefail
in="$1"; out="$2"
venv="${NICOLE_VENV:-$HOME/.cache/nicole-voice}"
dir="$(cd "$(dirname "$0")" && pwd)"
tmp="$(mktemp -d)"
"$venv/bin/python" "$dir/say.py" "$in" "$tmp/a.wav" 2>/dev/null
ffmpeg -y -loglevel error -i "$tmp/a.wav" -af "volume=2.0,alimiter=limit=0.95" -b:a 64k "$tmp/a.mp3"
printf '<!DOCTYPE html><html><body style="background:#111"><audio controls autoplay src="data:audio/mpeg;base64,%s"></audio></body></html>' "$(base64 -w0 "$tmp/a.mp3")" > "$out"
rm -rf "$tmp"
