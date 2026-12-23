#!/usr/bin/env bash
# Run at the repository root with the output of dotnet publish.
set -euo pipefail
rid=${1:?runtime identifier required}
version=${2:?version required}
publish=${3:-artifacts/publish}
out=artifacts/packages
stage=$(mktemp -d)
trap 'rm -r "$stage"' EXIT
mkdir -p "$out"
name=AwAScreenshot-v$version-$rid
exe=$publish/AwAScreenshot

case "$rid" in
  linux-x64|linux-arm64)
    "${STRIP:-strip}" --strip-unneeded "$exe"
    arch=${rid#linux-}
    if [[ $arch == x64 ]]; then arch=amd64; fi
    tar -cf - README.md LICENSE THIRD-PARTY-NOTICES.txt -C "$publish" AwAScreenshot |
      xz -9e -T1 > "$out/$name.tar.xz"
    mkdir -p "$stage/DEBIAN" "$stage/usr/share/applications" "$stage/usr/share/doc/awa-screenshot"
    install -Dm755 "$exe" "$stage/usr/bin/awa-screenshot"
    cp LICENSE THIRD-PARTY-NOTICES.txt "$stage/usr/share/doc/awa-screenshot/"
    cat > "$stage/DEBIAN/control" <<CONTROL
Package: awa-screenshot
Version: ${version/-/\~}
Architecture: $arch
Maintainer: hd2y <hd2y@outlook.com>
Section: graphics
Priority: optional
Depends: libc6, libx11-6 | libwayland-client0, imagemagick | gnome-screenshot | spectacle | grim
Recommends: dbus-bin, curl, fonts-noto-cjk, wl-clipboard, zenity
Homepage: https://github.com/hd2y/awa-screenshot
Description: AwAScreenshot desktop capture and annotation tool
CONTROL
    cat > "$stage/usr/share/applications/awa-screenshot.desktop" <<'DESKTOP'
[Desktop Entry]
Type=Application
Name=AwAScreenshot
Name[zh_CN]=轻截图
Exec=awa-screenshot --show
Icon=camera-photo
Terminal=false
Categories=Graphics;Utility;
Actions=Capture;Paste;Settings;

[Desktop Action Capture]
Name=Capture screen
Name[zh_CN]=开始截图
Exec=awa-screenshot --capture

[Desktop Action Paste]
Name=Pin clipboard image
Name[zh_CN]=贴出剪贴板图片
Exec=awa-screenshot --paste

[Desktop Action Settings]
Name=Settings
Name[zh_CN]=设置
Exec=awa-screenshot --settings
DESKTOP
    chmod 755 "$stage"
    dpkg-deb -Zxz -z9 --root-owner-group --build "$stage" "$out/$name.deb"
    ;;
  osx-x64|osx-arm64)
    contents="$stage/AwAScreenshot.app/Contents"
    mkdir -p "$contents/MacOS" "$contents/Resources"
    install -m755 "$exe" "$contents/MacOS/AwAScreenshot"
    cp LICENSE THIRD-PARTY-NOTICES.txt "$contents/Resources/"
    install -m644 Snap.Desktop/snap.icns "$contents/Resources/AwAScreenshot.icns"
    cat > "$contents/Info.plist" <<PLIST
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0"><dict>
  <key>CFBundleIdentifier</key><string>com.github.hd2y.awa-screenshot</string>
  <key>CFBundleExecutable</key><string>AwAScreenshot</string>
  <key>CFBundleIconFile</key><string>AwAScreenshot.icns</string>
  <key>CFBundleName</key><string>AwAScreenshot</string>
  <key>CFBundleDisplayName</key><string>轻截图</string>
  <key>CFBundlePackageType</key><string>APPL</string>
  <key>CFBundleVersion</key><string>${version%%-*}</string>
  <key>CFBundleShortVersionString</key><string>${version%%-*}</string>
  <key>NSHighResolutionCapable</key><true/>
</dict></plist>
PLIST
    plutil -lint "$contents/Info.plist"
    bash packaging/sign-macos.sh "$stage/AwAScreenshot.app"
    unset MACOS_P12_BASE64 MACOS_P12_PASSWORD
    ln -s /Applications "$stage/Applications"
    hdiutil create -volname AwAScreenshot -srcfolder "$stage" -format ULMO -ov "$out/$name.dmg"
    ;;
  *) echo "Unsupported RID: $rid" >&2; exit 1 ;;
esac
