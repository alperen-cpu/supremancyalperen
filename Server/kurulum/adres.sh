# savas.alperensah.com/ws yolunu oyun kutusuna baglar. Site ve sertifika aaPanel'den acilir.
# Yalniz panelin bu site icin ayirdigi bos rewrite dosyasina yazar. nginx ayari bozulursa geri alir.
set -eu
F=/www/server/panel/vhost/rewrite/savas.alperensah.com.conf
if grep -q '[^[:space:]]' "$F"; then echo "$F bos degil, bir sey degistirmedim:"; cat "$F"; exit 1; fi
/www/server/nginx/sbin/nginx -t
cat > "$F" <<'C'
location = /ws {
    if ($scheme = http) { return 403; }
    proxy_pass http://127.0.0.1:5210;
    proxy_http_version 1.1;
    proxy_set_header Upgrade $http_upgrade;
    proxy_set_header Connection $connection_upgrade;
    proxy_set_header Host $host;
    proxy_set_header X-Forwarded-For $remote_addr;
    proxy_read_timeout 120s;
    proxy_send_timeout 120s;
    proxy_buffering off;
}
C
if /www/server/nginx/sbin/nginx -t; then /www/server/nginx/sbin/nginx -s reload; echo HAZIR; else : > "$F"; echo "Ayar bozuk, geri aldim"; exit 1; fi
