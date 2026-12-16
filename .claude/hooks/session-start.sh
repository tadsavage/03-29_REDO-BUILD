#!/bin/bash
# Installs the Kokoro voice (af_nicole) used to read replies aloud. Cloud sessions only.
# A voice failure must never block the session, so errors here only warn.
set -uo pipefail
[ "${CLAUDE_CODE_REMOTE:-}" = "true" ] || exit 0
cd "${CLAUDE_PROJECT_DIR:-.}"

venv="${NICOLE_VENV:-$HOME/.cache/nicole-voice}"
hashes="$venv/.session-start.sha256"

# apt packages, only if missing
for pair in "espeak-ng:espeak-ng" "ffmpeg:ffmpeg"; do
  cmd="${pair%%:*}"; pkg="${pair##*:}"
  if ! command -v "$cmd" >/dev/null 2>&1; then
    (apt-get update -qq && apt-get install -y -qq "$pkg") >/dev/null 2>&1 || echo "[voice] could not install $pkg" >&2
  fi
done

# Python venv + kokoro, only if this script or say.py changed since the last good install
if ! sha256sum --check --status "$hashes" 2>/dev/null; then
  rm -f "$hashes"
  if python3 -m venv "$venv" \
     && "$venv/bin/pip" install -q --only-binary=:all: kokoro soundfile \
     && echo "Voice check." > /tmp/voice-warm.txt \
     && "$venv/bin/python" .claude/voice/say.py /tmp/voice-warm.txt /tmp/voice-warm.wav >/dev/null 2>&1; then
    sha256sum .claude/hooks/session-start.sh .claude/voice/say.py > "$hashes"
  else
    echo "[voice] Kokoro setup failed. Needs huggingface.co, cas-server.xethub.hf.co and us.aws.cdn.hf.co allowed on the environment. Voice replies are off this session." >&2
  fi
fi
exit 0
