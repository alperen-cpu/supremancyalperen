#!/bin/bash
# İmza anahtarını, sertifikayı ve profili bu bilgisayardan GitHub'ın gizli değerlerine koyar. Ekrana hiçbir değer yazmaz.
set -euo pipefail
cd "$(dirname "$0")"; D="$HOME/.config/dunyasavasi/imza"
[ "$(openssl x509 -inform DER -in "$D/sertifika.cer" -noout -pubkey)" = "$(openssl pkey -in "$D/anahtar.pem" -pubout)" ] || { echo "Anahtar ile sertifika uyuşmuyor."; exit 1; }
gh secret set APPLE_DIST_KEY < "$D/anahtar.pem"
base64 -w0 "$D/sertifika.cer" | gh secret set APPLE_DIST_CERT
base64 -w0 "$D/profil.mobileprovision" | gh secret set APPLE_PROFILE
echo "Tamam, üç değer GitHub'da."
