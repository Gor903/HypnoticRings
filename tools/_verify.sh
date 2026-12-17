#!/usr/bin/env bash
# The questions verify_artifact.sh (bundle) and verify_apk.sh (APK) both ask. Each script
# only extracts its manifest text; the policy — SDK levels, the closed permission list,
# the ABI set — lives here once, so the two readers cannot drift apart.

PACKAGE_ID="com.gor903.hypnoticrings"
PROJECT_SETUP="$PROJECT_ROOT/Assets/_Project/Editor/ProjectSetup.cs"
WANT_MIN_SDK=$(grep -oP 'const int MinSdk = \K\d+' "$PROJECT_SETUP" 2>/dev/null)
WANT_TARGET_SDK=$(grep -oP 'const int TargetSdk = \K\d+' "$PROJECT_SETUP" 2>/dev/null)
ALLOWED_PERMISSIONS="android.permission.VIBRATE|com\..*DYNAMIC_RECEIVER_NOT_EXPORTED_PERMISSION"
problems=0

note()  { printf '  %-44s %s\n' "$1" "$2"; }
good()  { printf '  \033[32mok\033[0m    %-38s %s\n' "$1" "$2"; }
bad()   { printf '  \033[31mFAIL\033[0m  %-38s %s\n' "$1" "$2"; problems=$((problems+1)); }

check_sdk() {
  [ "$1" = "$WANT_MIN_SDK" ] && good "minSdkVersion" "$1" || bad "minSdkVersion" "$1 (want $WANT_MIN_SDK)"
  [ "$2" = "$WANT_TARGET_SDK" ] && good "targetSdkVersion" "$2" || bad "targetSdkVersion" "$2 (want $WANT_TARGET_SDK)"
}

# $1: the manifest text, $2: every declared permission name, one per line.
check_permissions() {
  local forbidden n unexpected
  for forbidden in INTERNET ACCESS_NETWORK_STATE AD_ID; do
    n=$(grep -c "permission.$forbidden" <<<"$1")
    [ "$n" -eq 0 ] && good "$forbidden absent" "0 occurrences" || bad "$forbidden present" "$n occurrence(s)"
  done
  n=$(grep -c "permission.VIBRATE" <<<"$1")
  [ "$n" -ge 1 ] && good "VIBRATE present" "haptics need it (G-09)" || bad "VIBRATE missing" "spec 11.4 needs it"

  unexpected=$(grep -vxE "$ALLOWED_PERMISSIONS" <<<"$2" | grep . || true)
  [ -z "$unexpected" ] && good "nothing rode along" "every permission is one we named" \
    || bad "unnamed permissions" "$(tr '\n' ' ' <<<"$unexpected")"

  echo
  echo "  every uses-permission line:"
  [ -n "$2" ] && sed 's/^/    /' <<<"$2" || echo "    (none)"
}

# $1: the native library folders found in the archive, one per line.
check_abis() {
  sed 's/^/    /' <<<"$1"
  if [ "$1" = "arm64-v8a" ]; then
    good "arm64-v8a only" "no second native library riding along"
  else
    bad "unexpected ABIs" "$(echo $1)"
  fi
}

# $1: the signer's owner line, $2: its SHA-256.
check_signer() {
  if [ -z "$1" ]; then
    bad "unsigned" "no signature"
  elif grep -qi "Android Debug" <<<"$1"; then
    bad "debug key" "$1"
  else
    good "signed by" "$1"
    note "SHA-256" "$2"
  fi
}

print_contents() {
  local total
  total=$(unzip -l "$1" | tail -1)
  note "entries" "$(echo "$total" | awk '{print $2}') files, $(echo "$total" | awk '{print $1}') bytes uncompressed"
  echo "  largest entries:"
  unzip -l "$1" | sort -rn | head -6 | awk '{printf "    %10s  %s\n", $1, $4}'
}
