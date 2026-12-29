#!/bin/bash
# Đóng gói thành ứng dụng macOS (máy chip Apple) chạy ngay, không cần cài .NET.
# Dùng: ./dong_goi.sh [thư mục đích, mặc định là thư mục hiện tại]
set -euo pipefail
dest="$(cd "${1:-.}" && pwd)"
cd "$(dirname "$0")"
app="$dest/QuanLyChuoiCafe.app"
tmp="$(mktemp -d)"
trap 'rm -rf "$tmp"' EXIT

"${DOTNET:-dotnet}" publish -c Release -r osx-arm64 --self-contained -p:PublishSingleFile=true \
    -p:DebugType=none -o "$tmp"

rm -rf "$app"
mkdir -p "$app/Contents/MacOS" "$app/Contents/Resources"
cp "$tmp/QuanLyChuoiCafeMac" "$tmp"/*.dylib "$app/Contents/MacOS/"
cp -R "$tmp/Database" "$app/Contents/Resources/"
cat > "$app/Contents/Info.plist" <<'PLIST'
<?xml version="1.0" encoding="UTF-8"?>
<!DOCTYPE plist PUBLIC "-//Apple//DTD PLIST 1.0//EN" "http://www.apple.com/DTDs/PropertyList-1.0.dtd">
<plist version="1.0">
<dict>
    <key>CFBundleName</key><string>Quản lý chuỗi cà phê</string>
    <key>CFBundleIdentifier</key><string>nhom73.quanlychuoicafe</string>
    <key>CFBundleExecutable</key><string>QuanLyChuoiCafeMac</string>
    <key>CFBundlePackageType</key><string>APPL</string>
    <key>CFBundleShortVersionString</key><string>1.0</string>
    <key>CFBundleVersion</key><string>1</string>
    <key>NSHighResolutionCapable</key><true/>
</dict>
</plist>
PLIST
codesign --force --sign - "$app"/Contents/MacOS/*.dylib "$app"
echo "Đã tạo $app"
