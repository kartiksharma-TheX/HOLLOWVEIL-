#!/usr/bin/env bash
set -euo pipefail
if ! adb install -r HOLLOWVEIL_debug.apk > /tmp/install.log 2>&1; then
  echo "::error title=APK install failed::$(tr '\n' ' ' < /tmp/install.log | head -c 500)"
  exit 1
fi
AAPT="$(find "$ANDROID_HOME/build-tools" -name aapt -type f | sort -V | tail -1)"
PACKAGE="$($AAPT dump badging HOLLOWVEIL_debug.apk | sed -n "s/^package: name='\([^']*\)'.*/\1/p")"
test -n "$PACKAGE"
adb shell input keyevent 224
adb shell wm dismiss-keyguard || true
adb shell input keyevent 82
adb shell settings put system screen_off_timeout 600000
adb shell pm clear "$PACKAGE" >/dev/null
adb shell monkey -p "$PACKAGE" -c android.intent.category.LAUNCHER 1
sleep 90
echo "::notice title=App process::$(adb shell pidof "$PACKAGE" || true)"
echo "::notice title=Foreground activity::$(adb shell dumpsys activity activities | grep -m 1 'mResumedActivity\|topResumedActivity' || true)"
adb logcat -d -s Unity:E AndroidRuntime:E DEBUG:E > /tmp/runtime-errors.log || true
python3 - <<'PYLOG'
for line in open('/tmp/runtime-errors.log', errors='replace').read().splitlines()[-15:]:
    print('::notice title=Runtime log::' + line[-400:])
PYLOG
adb exec-out screencap -p > /tmp/apk-screen.png
tesseract /tmp/apk-screen.png /tmp/apk-screen 2>/dev/null
python3 - <<'PY'
import re
text = open('/tmp/apk-screen.txt').read()
norm = re.sub(r'[^a-z0-9]+', ' ', text.lower())
print('::notice title=APK emulator OCR::' + ' '.join(text.split())[:700])
if 'no content packs available yet' not in norm:
    raise SystemExit('::error::No-content status not observed by OCR; runtime fetch unverified.')
if 'bootstrap metadata only 1' not in norm:
    raise SystemExit('::error::Catalog version not observed by OCR; runtime fetch unverified.')
print('::notice title=APK runtime result::Fresh APK displayed published catalog version and no-content status. Button states and physical phone not verified.')
PY
