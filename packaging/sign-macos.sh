#!/bin/bash
# Sign the finished bundle. Never fall back to ad-hoc for a release build.
set -euo pipefail
app=${1:?app bundle required}
if [[ ${MACOS_SIGNING:-adhoc} == adhoc ]]; then
  codesign --force --sign - "$app"
else
  [[ $MACOS_SIGNING == release ]] || exit 1
  : "${MACOS_P12_BASE64:?missing signing identity}" "${MACOS_P12_PASSWORD:?missing password}"
  identity=BFD46E4183FBC1E98DBB374C2DB0D8ADD7C60E21
  requirement="identifier \"com.github.hd2y.awa-screenshot\" and certificate leaf = H\"$identity\""
  umask 077
  tmp=$(mktemp -d)
  keychain="$tmp/signing.keychain-db"
  original=()
  while IFS= read -r path; do original+=("$path"); done < <(security list-keychains -d user | sed 's/^ *"//;s/"$//')
  trap 'security list-keychains -d user -s "${original[@]}"; security delete-keychain "$keychain" >/dev/null 2>&1 || true; rm -r "$tmp"' EXIT
  printf %s "$MACOS_P12_BASE64" | base64 -D > "$tmp/signing.p12"
  unset MACOS_P12_BASE64
  password=$(openssl rand -hex 32)
  security create-keychain -p "$password" "$keychain"
  security unlock-keychain -p "$password" "$keychain"
  security import "$tmp/signing.p12" -k "$keychain" -P "$MACOS_P12_PASSWORD" -T /usr/bin/codesign
  unset MACOS_P12_PASSWORD
  security set-key-partition-list -S apple-tool:,apple:,codesign: -s -k "$password" "$keychain" >/dev/null
  security list-keychains -d user -s "$keychain" "${original[@]}"
  codesign --force --keychain "$keychain" --sign "$identity" --timestamp=none \
    -r="designated => $requirement" "$app"
  codesign --verify -R="$requirement" "$app"
  codesign -dr- "$app"
fi
codesign --verify --strict --deep --verbose=2 "$app"
