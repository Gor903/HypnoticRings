#!/usr/bin/env bash
# GitHub Actions only, inside the unityci/editor container: activate the licence, run one job, hand the licence back.
#
#   tools/ci_unity.sh tests [both|full]   tools/run_tests.sh under a CI licence
#   tools/ci_unity.sh release             bridge removed, signed .aab built, then read by verify_artifact.sh
#   tools/ci_unity.sh ios                 bridge removed, Xcode project exported, then read by verify_ios_export.sh
#   tools/ci_unity.sh shots [filter]      Art captures under Xvfb and Mesa, frames in $HR_ARTIFACTS/screenshots
#
# Activation mirrors GameCI: a Personal .ulf carries its serial in DeveloperData, and the serial
# activates through -serial like a paid one. See D-141.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

job="${1:-}"; shift || true
case "$job" in
  tests|release|ios|shots) ;;
  *) echo "usage: $0 tests [both|full] | release | ios | shots [filter]" >&2; exit 2 ;;
esac

need=""
for bin in python3 free pgrep git; do command -v "$bin" >/dev/null 2>&1 || need="$need $bin"; done
if [ -n "$need" ]; then
  say "installing into the container:$need"
  apt-get update -qq >/dev/null && apt-get install -y -qq python3 procps git >/dev/null || { fail "could not install$need"; exit 1; }
fi

serial="${UNITY_SERIAL:-}"
if [ -z "$serial" ] && [ -n "${UNITY_LICENSE:-}" ]; then
  serial=$(python3 -c '
import base64, os, re, sys
m = re.search(r"<DeveloperData Value=\"([^\"]+)\"", os.environ["UNITY_LICENSE"])
if not m:
    sys.exit("UNITY_LICENSE has no DeveloperData; it is not a .ulf file")
print(base64.b64decode(m.group(1)).decode("latin-1")[4:])
') || exit 1
fi
[ -n "$serial" ] && echo "::add-mask::$serial"

for v in UNITY_EMAIL UNITY_PASSWORD; do
  [ -n "${!v:-}" ] || { fail "secret $v is not set"; exit 1; }
done
[ -n "$serial" ] || { fail "neither UNITY_LICENSE nor UNITY_SERIAL is set"; exit 1; }

blank=$(mktemp -d)
mkdir -p "$blank/Assets"

licence() {
  "$UNITY_BIN" -batchmode -nographics -quit -logFile "$LOG_DIR/licence.log" -projectPath "$blank" \
    -username "$UNITY_EMAIL" -password "$UNITY_PASSWORD" "$@"
}

activated=0
for attempt in 1 2 3 4 5; do
  if licence -serial "$serial"; then activated=1; break; fi
  say "activation attempt $attempt failed; retrying in $((attempt * 15))s"
  sleep $((attempt * 15))
done
if [ "$activated" -ne 1 ]; then
  fail "Unity licence activation failed"
  grep -E "\[Error\]|fatal error|Aborting" "$LOG_DIR/licence.log" 2>/dev/null | tail -20
  exit 1
fi
ok "licence activated"
trap 'licence -returnlicense >/dev/null 2>&1 && say "licence returned"' EXIT

remove_mcp() {
  run_unity remove-mcp -nographics -executeMethod HR.Editor.PackageTool.RemoveMcp
  if grep -q '"com.coplaydev.unity-mcp"' "$PROJECT_ROOT/Packages/manifest.json"; then
    fail "the MCP bridge is still in the manifest; ReleaseTool would refuse"
    grep -E "\[HR\]|error CS|Exception" "$LOG_DIR/remove-mcp.log" | tail -20
    return 1
  fi
  ok "MCP bridge removed for this build"
}

ios() {
  remove_mcp || return 1
  run_unity export-ios -nographics -buildTarget iOS -executeMethod HR.Editor.IosExport.CIExport
  local code=$?
  grep -E -A4 "\[HypnoticRings\]" "$LOG_DIR/export-ios.log" | tail -30
  assert_log_clean "$LOG_DIR/export-ios.log" || code=1
  if [ "$code" -ne 0 ]; then
    grep -n -E "error CS|Exception|CocoaPods|pod " "$LOG_DIR/export-ios.log" | head -40
    return 1
  fi
  "$PROJECT_ROOT/tools/verify_ios_export.sh" "$BUILD_DIR/ios"
}

release() {
  remove_mcp || return 1

  local ks=/tmp/hr-signing/upload.keystore
  mkdir -p /tmp/hr-signing
  cp "$HYPNOTICRINGS_KEYSTORE" "$ks" && chmod 600 "$ks" || { fail "could not copy the upload key into the container"; return 1; }
  export HYPNOTICRINGS_KEYSTORE="$ks"
  local p1=empty p2=empty
  [ -n "${HYPNOTICRINGS_KEYSTORE_PASS:-}" ] && p1=set
  [ -n "${HYPNOTICRINGS_KEY_PASS:-}" ] && p2=set
  say "signing: $(stat -c '%s bytes, owner %U, mode %a' "$ks"), keystore password $p1, key password $p2"

  "$PROJECT_ROOT/tools/build_android.sh" release || {
    grep -E "\[HypnoticRings\]|\[HR\]|error CS|Exception" "$LOG_DIR/build-release.log" | tail -40
    grep -n -i -E "What went wrong|FAILURE:|BuildFailedException|Gradle build failed|error:|Could not (resolve|find)|> " "$LOG_DIR/build-release.log" \
      | grep -v -i "pass[a-z]*[:=]" | head -60
    grep -i -E "keystore|keyalias|signing" "$LOG_DIR/build-release.log" | grep -v -i "pass[a-z]*[:=]" | head -30
    grep -n -B40 -A5 "build target was unsupported" "$LOG_DIR/build-release.log" | grep -v -i "pass[a-z]*[:=]" | head -60
    grep -n -i -E "error CS[0-9]+|switching platform|SwitchActiveBuildTarget|PlaybackEngines|AndroidPlayer|not installed" "$LOG_DIR/build-release.log" | head -30
    return 1
  }
  "$PROJECT_ROOT/tools/verify_artifact.sh" "$BUILD_DIR/hypnoticrings.aab"
}

shots() {
  local filter="${1:-HR.Tests.PlayMode.UiScreenshotTests}"
  apt-get update -qq >/dev/null && apt-get install -y -qq xvfb libgl1-mesa-dri libglu1-mesa >/dev/null \
    || { fail "could not install Xvfb and Mesa"; return 1; }
  Xvfb :99 -screen 0 1280x1024x24 >/dev/null 2>&1 &
  export DISPLAY=:99
  sleep 2

  run_unity screenshots-ci -force-glcore -runTests -testPlatform PlayMode -testFilter "$filter" \
    -testResults "$PROJECT_ROOT/.artifacts/tests/screenshots-ci.xml"
  local code=$?
  find "$SHOTS_DIR" -name '*.png' | sort | sed "s|^|  frame  |"
  grep -E "\[HR\]|Exception|Assert" "$LOG_DIR/screenshots-ci.log" | tail -30
  [ "$(find "$SHOTS_DIR" -name '*.png' | wc -l)" -gt 0 ] || { fail "no frames were written"; return 1; }
  return $code
}

case "$job" in
  tests)   "$PROJECT_ROOT/tools/run_tests.sh" "${1:-both}" ;;
  release) release ;;
  ios)     ios ;;
  shots)   shots "${1:-}" ;;
esac
