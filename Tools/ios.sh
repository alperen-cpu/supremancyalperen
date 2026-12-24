#!/bin/bash
# TestFlight'a sürüm hazırlar. Açık Unity'ye dokunmaz: projenin bir kopyasında çalışır.
#   Tools/ios.sh          yalnız Xcode projesini çıkarır
#   Tools/ios.sh gonder   çıkarır, GitHub'a yükler; oradaki Mac imzalayıp TestFlight'a gönderir
set -euo pipefail
cd "$(dirname "$0")/.."
KOPYA="${XDG_CACHE_HOME:-$HOME/.cache}/dunyasavasi-ios"
SURUM=$(sed -n 's/^m_EditorVersion: //p' ProjectSettings/ProjectVersion.txt)
UNITY="$HOME/Unity/Hub/Editor/$SURUM/Editor/Unity"
NO=$(date +%Y%m%d.%H%M)
if [ "${1:-}" = gonder ]; then
    [ -z "$(git status --porcelain)" ] || { echo "Önce değişiklikleri commit et."; exit 1; }
    git fetch -q; [ "$(git rev-parse HEAD)" = "$(git rev-parse '@{u}')" ] || { echo "Önce GitHub'a gönder."; exit 1; }
fi
mkdir -p "$KOPYA/proje"
rsync -a --delete Assets Packages ProjectSettings "$KOPYA/proje/"
rm -rf "$KOPYA/xcode"
"$UNITY" -batchmode -nographics -projectPath "$KOPYA/proje" -buildTarget iOS -executeMethod Game.Editor.IosBuild.Export \
    -cikti "$KOPYA/xcode" -derleme "$NO" -logFile "$KOPYA/unity.log" || { grep -E "error CS|rror:|Exception" "$KOPYA/unity.log" | sort -u | head -20; echo "Kayıt: $KOPYA/unity.log"; exit 1; }
grep "^iOS: " "$KOPYA/unity.log"
tar czf "$KOPYA/xcode.tar.gz" -C "$KOPYA" xcode
du -h "$KOPYA/xcode.tar.gz" | cut -f1
[ "${1:-}" = gonder ] || exit 0
gh release create "ios-$NO" "$KOPYA/xcode.tar.gz" --target "$(git rev-parse HEAD)" --prerelease --title "iOS $NO" --notes "TestFlight'a gidecek Xcode projesi; yüklenince silinir."
echo "Yüklendi. İzlemek için: gh run list --workflow testflight.yml"
