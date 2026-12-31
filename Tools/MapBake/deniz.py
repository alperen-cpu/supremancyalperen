"""Denizin resimleri (Assets/Game/Art/Arazi): deniz.png kıyıya uzaklık, dalga.png döşenen dalga.
Kullanım: python3 deniz.py kiyi <ara klasör>                             (Pillow ister: karayı haritadan çizer)
          <numpy'li python> deniz.py boya <ara klasör> <çıktı klasörü>   (Blender'ın python'unda numpy var)
Haritanın x -33..45, y -48..30 karesini kaplar (arazi.py gibi); 1 birim = 100 km. Sona "dunya" eklenirse bütün dünyanın kıyısını deniz-3.png'ye çizer."""
import sys, os, json, zlib, struct
X0, Y1, U, N = -33, 30, 78, 4096
H = N; NAME = 'europe.json'
if sys.argv[-1] == 'dunya':
    sys.argv.pop(); sys.path.insert(0, os.path.dirname(os.path.abspath(__file__))); from dunya import KARE
    X0, Y1, U, N = KARE[0], KARE[1]+KARE[3], KARE[2], 8192; H = N*KARE[3]//KARE[2]; NAME = 'europe-3.json'
FAR, HALF = 4, .6   # en uzak ölçülen birim; resim d/(d+HALF) saklar, kıyıda ince ölçer
HERE = os.path.dirname(os.path.abspath(__file__))

def kiyi(tmp):
    from PIL import Image, ImageDraw
    d = json.load(open(os.path.join(HERE, '../../Assets/Game/Map', NAME))); m = Image.new('L', (N, H)); g = ImageDraw.Draw(m); k = N/U
    for v, t in [(d['backVerts'], d['backTris'])]+[(p['verts'], p['tris']) for p in d['provinces']]:
        q = [((v[i]-X0)*k-.5, (Y1-v[i+1])*k-.5) for i in range(0, len(v), 2)]
        for i in range(0, len(t), 3): g.polygon([q[t[i]], q[t[i+1]], q[t[i+2]]], fill=255)
    os.makedirs(tmp, exist_ok=True); m.save(os.path.join(tmp, 'kara.pgm'))

def boya(tmp, out):
    import numpy as np
    def png(name, a):
        a = (np.clip(a, 0, 1)*255+.5).astype(np.uint8); h, w, c = a.shape
        raw = np.zeros((h, 1+w*c), np.uint8); raw[:, 0] = 2; f = a.reshape(h, -1); raw[0, 1:] = f[0]; raw[1:, 1:] = f[1:]-f[:-1]
        k = lambda t, d: struct.pack('>I', len(d))+t+d+struct.pack('>I', zlib.crc32(t+d))
        open(os.path.join(out, name), 'wb').write(b'\x89PNG\r\n\x1a\n'+k(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, {1: 0, 4: 6}[c], 0, 0, 0))+k(b'IDAT', zlib.compress(raw.tobytes(), 9))+k(b'IEND', b''))
        print(name, a.shape)
    # Kıyıya uzaklık: önce sütun boyunca, sonra satır boyunca en yakın kara.
    land = np.frombuffer(open(os.path.join(tmp, 'kara.pgm'), 'rb').read()[-N*H:], np.uint8).reshape(H, N) > 128
    R = int(FAR*N/U); c = np.where(land, np.float32(0), np.float32(R))
    for i in range(1, H): np.minimum(c[i], c[i-1]+1, out=c[i])
    for i in range(H-2, -1, -1): np.minimum(c[i], c[i+1]+1, out=c[i])
    c *= c; o = c.copy()
    for y in range(0, H, 64):   # dar şeritler: bellek yormaz
        a, b = c[y:y+64], o[y:y+64]
        for d in range(1, R+1):
            t = a+np.float32(d*d); np.minimum(b[:, d:], t[:, :-d], out=b[:, d:]); np.minimum(b[:, :-d], t[:, d:], out=b[:, :-d])
    d = np.sqrt(o).reshape(H//2, 2, N//2, 2).mean((1, 3))*U/N
    p = np.pad(d, 1, mode='edge'); d = (p[1:-1, 1:-1]*4+(p[:-2, 1:-1]+p[2:, 1:-1]+p[1:-1, :-2]+p[1:-1, 2:])*2+p[:-2, :-2]+p[:-2, 2:]+p[2:, :-2]+p[2:, 2:])/16
    png('deniz-3.png' if H != N else 'deniz.png', (d/(d+HALF))[:, :, None])
    if H != N: return
    # dalga.png: kırmızı 64 hücrelik gürültü, yeşil ve mavi onun eğimi, saydamlık 16 hücreden başlayan dört katlı gürültü.
    rnd = np.random.default_rng(7); M = 512
    def noise(cells):
        g = rnd.random((cells, cells)); x = (np.arange(M)+.5)*cells/M; i = x.astype(int); f = x-i; j = (i+1) % cells
        s = f*f*f*(f*(f*6-15)+10); e = 30*f*f*(f*(f-2)+1); X, Y = s[None], s[:, None]
        a, b, c, d = (g[np.ix_(q, p)] for q, p in ((i, i), (i, j), (j, i), (j, j)))
        return a+(b-a)*X+(c-a)*Y+(a-b-c+d)*X*Y, ((b-a)+(a-b-c+d)*Y)*e[None], ((c-a)+(a-b-c+d)*X)*e[:, None]
    n, dx, dy = noise(64); soft = sum(noise(16 << k)[0]*.5**(k+1) for k in range(4))
    png('dalga.png', np.stack([n, .5+dx/4, .5+dy/4, soft], 2)[::-1])

if __name__ == '__main__': {'kiyi': kiyi, 'boya': boya}[sys.argv[1]](*sys.argv[2:])
