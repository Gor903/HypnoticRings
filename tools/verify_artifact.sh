#!/usr/bin/env bash
# Reads the artifact and says what is actually in it.
#
# Nothing here looks at a build log. Build tools report on themselves and get it
# wrong; the only thing that knows what shipped is the file that shipped. Every
# number this prints comes out of the .aab or the .apk.
#
#   tools/verify_artifact.sh [path]     .aab (store) or .apk (phone)
#
# Both formats get the same questions asked of them. The bundle is what reaches the
# store; the APK is what reaches a hand, and an unverified APK is how a throwaway
# key or a stray permission travels to a phone without anybody noticing.
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"
source "$(dirname "${BASH_SOURCE[0]}")/_verify.sh"

artifact="${1:-$BUILD_DIR/hypnoticrings.aab}"

[ -f "$artifact" ] || { fail "no artifact at $artifact"; exit 1; }

case "$artifact" in
  *.apk) exec "$(dirname "${BASH_SOURCE[0]}")/verify_apk.sh" "$artifact" ;;
esac

aab="$artifact"

AP="$ANDROID_PLAYER"
JAVA="$JAVA_BIN"
KEYTOOL="$KEYTOOL_BIN"
BT=$(ls "$AP"/Tools/bundletool-all-*.jar 2>/dev/null | head -1)

for tool in "$JAVA" "$KEYTOOL"; do
  [ -x "$tool" ] || { fail "missing $tool"; exit 1; }
done
[ -n "$BT" ] || { fail "no bundletool under $AP/Tools"; exit 1; }

echo "Artifact"
note "path" "${aab#$PROJECT_ROOT/}"
note "size" "$(du -h "$aab" | cut -f1)"
note "modified" "$(stat -c '%y' "$aab" | cut -c1-19)"

manifest=$("$JAVA" -jar "$BT" dump manifest --bundle="$aab" 2>/dev/null)
[ -n "$manifest" ] || { fail "bundletool could not read the manifest"; exit 1; }

echo
echo "Identity"
pkg=$(grep -oP 'package="\K[^"]+' <<<"$manifest" | head -1)
vcode=$(grep -oP 'versionCode="\K[^"]+' <<<"$manifest" | head -1)
vname=$(grep -oP 'versionName="\K[^"]+' <<<"$manifest" | head -1)
[ "$pkg" = "$PACKAGE_ID" ] && good "package" "$pkg" || bad "package" "$pkg"
note "versionCode" "$vcode"
note "versionName" "$vname"

echo
echo "SDK levels"
minsdk=$(grep -oP 'minSdkVersion="\K[^"]+' <<<"$manifest" | head -1)
tgtsdk=$(grep -oP 'targetSdkVersion="\K[^"]+' <<<"$manifest" | head -1)
check_sdk "$minsdk" "$tgtsdk"

echo
echo "Permissions"
check_permissions "$manifest" "$(grep -oP 'uses-permission[^>]*android:name="\K[^"]+' <<<"$manifest")"
appid=$(tr -s ' \n' ' ' <<<"$manifest" | grep -oP 'ads.APPLICATION_ID"[^>]*android:value="\K[^"]+' | head -1)
check_admob_app_id "$appid"
[ -n "$appid" ] || grep -n -A3 "meta-data" <<<"$manifest" | head -40 | sed 's/^/    /'

echo
echo "Orientation and packaging"
grep -qE 'screenOrientation="(portrait|1|0x1)"' <<<"$manifest" \
  && good "portrait locked" "from the manifest" \
  || note "screenOrientation" "$(grep -oP 'screenOrientation="\K[^"]+' <<<"$manifest" | head -1)"
grep -qiE 'extractNativeLibs="(false|0x0)"' <<<"$manifest" \
  && good "extractNativeLibs" "false — libraries stay compressed in place" \
  || bad "extractNativeLibs" "true; the install unpacks libs and doubles its footprint"

echo
grep -qiE 'resizeableActivity="(false|0x0)"' <<<"$manifest" \
  && good "resizeableActivity" "false — portrait game, no window mode" \
  || note "resizeableActivity" "true"

echo "Signature"
cert=$("$KEYTOOL" -printcert -jarfile "$aab" 2>/dev/null)
owner=$(grep -oP 'Owner: \K.*' <<<"$cert" | head -1)
sha=$(grep -oP 'SHA256: \K.*' <<<"$cert" | head -1)
check_signer "$owner" "$sha"
[ -n "$owner" ] && echo "    ^ the human compares this in Play Console after upload"

echo
echo "Contents"
print_contents "$aab"

echo
echo "Native libraries"
check_abis "$(unzip -l "$aab" | grep -oP 'lib/\K[^/]+' | sort -u)"

echo
echo "Delivery size"
apks=$(mktemp -u /tmp/hr-XXXX.apks)
if "$JAVA" -jar "$BT" build-apks --bundle="$aab" --output="$apks" --overwrite >/dev/null 2>&1; then
  "$JAVA" -jar "$BT" get-size total --apks="$apks" 2>/dev/null | sed 's/^/    /'
  rm -f "$apks"
else
  note "get-size" "bundletool could not build apks (needs a signing config)"
fi

echo
if [ "$problems" -eq 0 ]; then ok "artifact: clean"; exit 0; fi
fail "artifact: $problems problem(s)"; exit 1
