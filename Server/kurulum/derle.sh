#!/bin/bash
# Bu bilgisayarda: sunucu programını Library/SunucuPaket klasörüne derler.
# İçindekiler sshAlperen ile gönderilip /opt/savas/app içine açılır, sonra: docker restart -t 30 savas-sunucu
set -euo pipefail
cd "$(dirname "$0")/../.."
DN=${DOTNET:-~/.config/dunyasavasi/arac/dotnet10/sdk10/dotnet}
case "$("$DN" --version)" in 10.*) ;; *) echo ".NET 10 gerek: $DN"; exit 1;; esac
export DOTNET_CLI_TELEMETRY_OPTOUT=1 DOTNET_NOLOGO=1
rm -rf Library/SunucuPaket
"$DN" publish Server -c Release -v q -o Library/SunucuPaket -p:BaseIntermediateOutputPath="$PWD/Library/SunucuPaketAra/" -p:UseAppHost=false -p:DebugType=none
ls -R Library/SunucuPaket
