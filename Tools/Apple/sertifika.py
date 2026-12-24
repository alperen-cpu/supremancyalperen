"""Apple'dan kalıcı dağıtım sertifikası ve App Store profili alır; yalnız sertifika.yml çalıştırır.
Kullanım: sertifika.py <istek.csr> <uygulama kimliği> <çıktı klasörü>. ASC_KEY_ID, ASC_ISSUER_ID, ASC_KEY_P8 ortamdan gelir.
Aynı anahtarla açılmış sertifika varsa yenisini açmaz; hiçbir sertifikayı silmez.
Uygulama kimliğinde "Apple ile giriş" yetkisi yoksa açar; bu yüzden geçersizleşen kendi profilini yeniler."""
import base64, json, os, subprocess, sys, tempfile, time, urllib.error, urllib.parse, urllib.request
CSR, APP, OUT = sys.argv[1:4]; NAME = "Dunya Savasi App Store"

def b64(b): return base64.urlsafe_b64encode(b).rstrip(b"=").decode()
def token():
    now = int(time.time()); head = {"alg": "ES256", "kid": os.environ["ASC_KEY_ID"].strip(), "typ": "JWT"}
    body = {"iss": os.environ["ASC_ISSUER_ID"].strip(), "iat": now, "exp": now+600, "aud": "appstoreconnect-v1"}
    text = ".".join(b64(json.dumps(x).encode()) for x in (head, body))
    with tempfile.NamedTemporaryFile("w", suffix=".p8") as f:   # yalnız sahibi okur
        f.write(os.environ["ASC_KEY_P8"].strip()+"\n"); f.flush()
        der = subprocess.run(["openssl", "dgst", "-sha256", "-sign", f.name], input=text.encode(), capture_output=True, check=True).stdout
    i = 2; raw = b""   # DER: 30 len 02 len r 02 len s
    for _ in range(2):
        n = der[i+1]; raw += int.from_bytes(der[i+2:i+2+n], "big").to_bytes(32, "big"); i += 2+n
    return text+"."+b64(raw)
TOKEN = token()
def api(method, path, data=None):
    q = urllib.request.Request("https://api.appstoreconnect.apple.com/v1/"+path, method=method, data=json.dumps({"data": data}).encode() if data else None,
        headers={"Authorization": "Bearer "+TOKEN, "Content-Type": "application/json"})
    try:
        with urllib.request.urlopen(q, timeout=60) as r: return json.loads(r.read() or b'{"data": null}')["data"]
    except urllib.error.HTTPError as e: sys.exit(f"Apple {e.code}: {e.read().decode()[:1500]}")
def pub(kind, data):   # açık anahtar
    a = ["openssl", kind, "-noout", "-pubkey"]+(["-inform", "DER"] if kind == "x509" else [])
    return subprocess.run(a, input=data, capture_output=True, check=True).stdout

csr = open(CSR, "rb").read(); mine = pub("req", csr)
cert = next((c for c in api("GET", "certificates?limit=200") if c["attributes"].get("certificateContent")
             and pub("x509", base64.b64decode(c["attributes"]["certificateContent"])) == mine), None)
print("Sertifika zaten var." if cert else "Sertifika açılıyor.")
cert = cert or api("POST", "certificates", {"type": "certificates", "attributes": {"certificateType": "DISTRIBUTION", "csrContent": csr.decode()}})
ids = [b for b in api("GET", "bundleIds?limit=200&filter[identifier]="+urllib.parse.quote(APP)) if b["attributes"]["identifier"] == APP]
if not ids: sys.exit(APP+" kimliği Apple'da yok")
caps = api("GET", f"bundleIds/{ids[0]['id']}/bundleIdCapabilities")
if not any(c["attributes"]["capabilityType"] == "APPLE_ID_AUTH" for c in caps):
    api("POST", "bundleIdCapabilities", {"type": "bundleIdCapabilities", "attributes": {"capabilityType": "APPLE_ID_AUTH",
        "settings": [{"key": "APPLE_ID_AUTH_APP_CONSENT", "options": [{"key": "PRIMARY_APP_CONSENT"}]}]},
        "relationships": {"bundleId": {"data": {"type": "bundleIds", "id": ids[0]["id"]}}}})
    print("Apple ile giriş yetkisi açıldı.")
name = f"{NAME} {cert['id']}"
old = [p for p in api("GET", "profiles?limit=200&filter[name]="+urllib.parse.quote(name)) if p["attributes"]["name"] == name]
prof = next((p for p in old if p["attributes"]["profileState"] == "ACTIVE"), None)
if not prof:
    for p in old: api("DELETE", "profiles/"+p["id"])   # yalnız bu betiğin açtığı, artık geçersiz profil
prof = prof or api("POST", "profiles", {"type": "profiles", "attributes": {"name": name, "profileType": "IOS_APP_STORE"}, "relationships": {
    "bundleId": {"data": {"type": "bundleIds", "id": ids[0]["id"]}}, "certificates": {"data": [{"type": "certificates", "id": cert["id"]}]}}})
os.makedirs(OUT, exist_ok=True)
open(OUT+"/sertifika.cer", "wb").write(base64.b64decode(cert["attributes"]["certificateContent"]))
open(OUT+"/profil.mobileprovision", "wb").write(base64.b64decode(prof["attributes"]["profileContent"]))
print("Tamam. Sertifika bitişi:", cert["attributes"]["expirationDate"], "profil bitişi:", prof["attributes"]["expirationDate"])
