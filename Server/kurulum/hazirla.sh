# Oyun sunucusunun kutusunu hazirlar. Bir kez, root olarak calisir.
# Sitelere, nginx'e, guvenlik duvarina dokunmaz; kullanici ya da anahtar acmaz; disariya port acmaz.
set -eu
IMAJ=mcr.microsoft.com/dotnet/aspnet:10.0
if docker inspect savas-sunucu >/dev/null 2>&1; then echo "Kutu zaten var, bir sey degistirmedim"; exit 1; fi
if ss -tlnH | awk '{print $4}' | grep -q ':5210$'; then echo "5210 dolu, bir sey degistirmedim"; exit 1; fi
if getent passwd 5210 || getent group 5210; then echo "5210 kimligi kullaniliyor, bir sey degistirmedim"; exit 1; fi

# Program root'un, kayitlar yalniz kutunun (5210 kimligi).
install -d -m 755 /opt/savas /opt/savas/app
install -d -m 700 -o 5210 -g 5210 /opt/savas/veri
install -d -m 700 /opt/savas/yedek

docker pull -q "$IMAJ"
# Yalniz 127.0.0.1'den ulasilir. En cok 512 MB bellek, bir cekirdek. Program yuklenene kadar baslatilmaz.
docker create --name savas-sunucu --restart unless-stopped \
  --user 5210:5210 --read-only --tmpfs /tmp:size=32m \
  --cap-drop ALL --security-opt no-new-privileges \
  --memory 512m --memory-swap 512m --cpus 1 --pids-limit 200 \
  --log-opt max-size=10m --log-opt max-file=3 \
  -p 127.0.0.1:5210:5210 \
  -e SAVAS_ADRES=http://0.0.0.0:5210 -e SAVAS_KLASOR=/veri -e DOTNET_EnableDiagnostics=0 \
  -v /opt/savas/app:/app:ro -v /opt/savas/veri:/veri \
  -w /app --entrypoint dotnet "$IMAJ" /app/sunucu.dll

# Her gece 04:17'de yedek, yedi gun saklanir.
cat > /etc/cron.d/savas-yedek <<'C'
SHELL=/bin/bash
17 4 * * * root tar -czf /opt/savas/yedek/$(date +\%u).tgz.yeni -C /opt/savas veri; [ $? -le 1 ] && mv /opt/savas/yedek/$(date +\%u).tgz.yeni /opt/savas/yedek/$(date +\%u).tgz
C
chmod 644 /etc/cron.d/savas-yedek
echo HAZIR
docker ps -a --filter name=savas-sunucu --format '{{.Names}} | {{.Status}}'
ls -ln /opt/savas
