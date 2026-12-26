# Sunucuda root olarak: hazirla.sh'nin yaptiklarini geri alir. Kayitlar ve yedekler /opt/savas icinde kalir.
docker rm -f savas-sunucu
rm -f /etc/cron.d/savas-yedek
echo "Kaldirildi. Kayitlar duruyor: /opt/savas"
