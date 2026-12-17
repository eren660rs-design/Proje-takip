#!/bin/bash
# macOS için çift tıklanarak açılan "Proje Takip.app" üretir.
# Kullanım: ./build-mac.sh            (Apple Silicon)
#           ./build-mac.sh osx-x64    (Intel Mac)
set -euo pipefail
cd "$(dirname "$0")"

RID="${1:-osx-arm64}"
APP="dist/Proje Takip.app"

rm -rf "dist/publish" "$APP"
dotnet publish ProjeTakip.csproj -c Release -r "$RID" --self-contained true \
  -p:UseAppHost=true -o dist/publish

mkdir -p "$APP/Contents/MacOS" "$APP/Contents/Resources"
cp -R dist/publish/. "$APP/Contents/MacOS/"
cp packaging/Info.plist "$APP/Contents/Info.plist"
[ -f packaging/ProjeTakip.icns ] && cp packaging/ProjeTakip.icns "$APP/Contents/Resources/"
chmod +x "$APP/Contents/MacOS/ProjeTakip"

# İmzasız uygulamanın açılabilmesi için yerel (ad-hoc) imza
codesign --force --deep -s - "$APP"
rm -rf dist/publish

echo "Hazır: $APP"
