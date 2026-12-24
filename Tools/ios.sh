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
    # Yazı tipi yedeğini Unity kendi kendine değiştirir, sayılmaz.
    [ -z "$(git status --porcelain -- . ':(exclude)Assets/TextMesh Pro/Resources/Fonts & Materials/LiberationSans SDF - Fallback.asset')" ] || { echo "Önce değişiklikleri commit et."; exit 1; }
    git fetch -q; [ "$(git rev-parse HEAD)" = "$(git rev-parse '@{u}')" ] || { echo "Önce GitHub'a gönder."; exit 1; }
fi
mkdir -p "$KOPYA/proje"
rsync -a --delete --exclude /Assets/Welcome --exclude /Assets/Welcome.meta --exclude /Assets/Game/Tests --exclude /Assets/Game/Tests.meta \
    --exclude /Packages/packages-lock.json --delete-excluded Assets Packages ProjectSettings "$KOPYA/proje/"
# Telefona yalnız oyunun kullandığı paketler gider; derleme de daha az bellek ister.
python3 - "$KOPYA/proje/Packages/manifest.json" <<'P'
import json, sys
m = json.load(open(sys.argv[1])); M = "com.unity.modules."
keep = {"com.unity.inputsystem", "com.unity.render-pipelines.universal", "com.unity.ugui", "com.unity.2d.sprite", "com.unity.services.authentication",
    "com.unity.services.cloudsave"} | {M+x for x in
    ("animation", "audio", "imageconversion", "imgui", "jsonserialize", "particlesystem", "physics2d", "ui", "uielements", "vectorgraphics")}
m["dependencies"] = {k: v for k, v in m["dependencies"].items() if k in keep}; json.dump(m, open(sys.argv[1], "w"), indent=2)
P
rm -rf "$KOPYA/xcode"
"$UNITY" -batchmode -nographics -projectPath "$KOPYA/proje" -buildTarget iOS -executeMethod Game.Editor.IosBuild.Export \
    -job-worker-count 2 -cikti "$KOPYA/xcode" -derleme "$NO" -logFile "$KOPYA/unity.log" &
IS=$!
# Bellek biterse sistem açık Unity'yi kapatabilir; ondan önce bu derleme durur.
while kill -0 $IS 2>/dev/null; do
    if [ "$(awk '/MemAvailable/{print int($2/1024)}' /proc/meminfo)" -lt 500 ]; then
        pkill -f -- "-projectPath $KOPYA/proje" || true
        echo "Bellek yetmedi. Açık programları (tarayıcı, Unity) kapatıp yeniden dene."; exit 1
    fi
    sleep 1
done
wait $IS || { grep -E "error CS|rror:|Exception" "$KOPYA/unity.log" | sort -u | head -20; echo "Kayıt: $KOPYA/unity.log"; exit 1; }
grep "^iOS: " "$KOPYA/unity.log"
tar czf "$KOPYA/xcode.tar.gz" -C "$KOPYA" xcode
du -h "$KOPYA/xcode.tar.gz" | cut -f1
[ "${1:-}" = gonder ] || exit 0
gh release create "ios-$NO" "$KOPYA/xcode.tar.gz" --target "$(git rev-parse HEAD)" --prerelease --title "iOS $NO" --notes "TestFlight'a gidecek Xcode projesi; yüklenince silinir."
echo "Yüklendi. İzlemek için: gh run list --workflow testflight.yml"
