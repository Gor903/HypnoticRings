#!/usr/bin/env bash
# Reads the exported Xcode project, not the build log.
#
#   tools/verify_ios_export.sh <folder>           settings and Info.plist keys
#   tools/verify_ios_export.sh <folder> --store   also refuses Google's test AdMob app id
set -uo pipefail
source "$(dirname "${BASH_SOURCE[0]}")/_common.sh"

folder="${1:-$BUILD_DIR/ios}"
plist="$folder/Info.plist"
project="$folder/Unity-iPhone.xcodeproj/project.pbxproj"
[ -f "$plist" ] && [ -f "$project" ] || { fail "no Xcode project in $folder"; exit 1; }

python3 - "$plist" "$project" "${2:-}" <<'PY'
import plistlib, re, sys

plist = plistlib.load(open(sys.argv[1], "rb"))
project = open(sys.argv[2], encoding="utf-8").read()
problems = 0


def check(name, good, value):
    global problems
    print(f"  {'ok   ' if good else 'FAIL '} {name:34} {value}")
    problems += not good


app = plist.get("GADApplicationIdentifier", "")
test = app.startswith("ca-app-pub-3940256099942544")
check("AdMob app id", app.startswith("ca-app-pub-") and "~" in app and not (test and sys.argv[3] == "--store"),
      "Google's test id" if test else app or "missing")
check("tracking prompt text", bool(plist.get("NSUserTrackingUsageDescription")),
      plist.get("NSUserTrackingUsageDescription", "missing"))
check("SKAdNetwork ids", len(plist.get("SKAdNetworkItems", [])) > 0, len(plist.get("SKAdNetworkItems", [])))
check("portrait only", plist.get("UISupportedInterfaceOrientations") == ["UIInterfaceOrientationPortrait"],
      plist.get("UISupportedInterfaceOrientations"))

families = set(re.findall(r'TARGETED_DEVICE_FAMILY = "?([\d,]+)"?;', project))
check("iPhone only", families == {"1"}, families)
bundles = set(re.findall(r'PRODUCT_BUNDLE_IDENTIFIER = "?([^";]+)"?;', project))
check("bundle id", "com.gor903.hypnoticrings" in bundles, bundles)
check("tracking framework linked", "AppTrackingTransparency.framework" in project, "")
check("native plugin present", "HypnoticRingsNative.mm" in project, "")
sys.exit(1 if problems else 0)
PY
