"""Haritanın arazi resimleri (Assets/Game/Art/Arazi). Kaynak: Natural Earth "Natural Earth II with Shaded Relief" 1:50m (NE2_50M_SR), kamu malı.
Kullanım: python3 arazi.py yer <NE2_50M_SR.zip> <ara klasör>          (Pillow ister: haritanın izdüşümüne çevirir)
          <numpy'li python> arazi.py boya <ara klasör> <çıktı klasörü>  (Blender'ın python'unda numpy var)
Haritanın x -33..45, y -48..30 karesini kaplar; 1 birim = 100 km. Sona "dunya" eklenirse bütün dünyayı (dunya.py, KARE) çizer ve
yalnız ona ait iki resmi yazar: arazi-3.png, ortu-3.png."""
import sys, os, math, json, zlib, struct
X0, Y1, U, N = -33, 30, 78, 2048   # sol, üst, en (birim), en (nokta)
HERE = os.path.dirname(os.path.abspath(__file__)); H = N
WORLD = sys.argv[-1] == 'dunya'
if WORLD:
    sys.argv.pop(); sys.path.insert(0, HERE); import dunya
    X0, Y1, U, N = dunya.KARE[0], dunya.KARE[1]+dunya.KARE[3], dunya.KARE[2], 4096; H = N*dunya.KARE[3]//dunya.KARE[2]

def yer(pack, tmp):
    import zipfile, shutil
    from PIL import Image, ImageDraw
    Image.MAX_IMAGE_PIXELS = None
    R = math.radians; p1, p2, l0, f0 = R(36), R(62), R(22), R(50); t = lambda f: math.tan(math.pi/4+f/2)
    n = math.log(math.cos(p1)/math.cos(p2))/math.log(t(p2)/t(p1)); F = math.cos(p1)*t(p1)**n/n; r0 = F/t(f0)**n
    def inv(x, y):   # bake.py'deki proj'un tersi
        a = 63.71*r0-y; r = math.hypot(x, a); th = math.atan2(x, a)
        return math.degrees(th/n+l0), math.degrees(2*math.atan((63.71*F/r)**(1/n))-math.pi/2)
    os.makedirs(tmp, exist_ok=True); tif = os.path.join(tmp, 'ne2.tif')
    with zipfile.ZipFile(pack) as z, z.open('NE2_50M_SR/NE2_50M_SR.tif') as a, open(tif, 'wb') as b: shutil.copyfileobj(a, b)
    ox, oy = (180-60)*30, 5*30
    with Image.open(tif) as im:
        if WORLD:   # sağ uçta tarih değiştirme çizgisinin ötesi
            inv = dunya.inv; ox = oy = 0; s = Image.new('RGB', (im.width+600, im.height)); s.paste(im.convert('RGB'), (0, 0)); s.paste(s.crop((0, 0, 600, im.height)), (im.width, 0))
        else: s = im.crop((ox, oy, (180+110)*30, 88*30)).convert('RGB')
    os.remove(tif)
    def src(px, py):
        lo, la = inv(X0+px*U/N, Y1-py*U/N); return (lo+180)*30-ox, (90-la)*30-oy
    C = 32; M = []
    for y in range(0, H, C):
        for x in range(0, N, C): M.append(((x, y, x+C, y+C), sum((src(*q) for q in ((x, y), (x, y+C), (x+C, y+C), (x+C, y))), ())))
    s.transform((N, H), Image.MESH, M, Image.BICUBIC).save(os.path.join(tmp, 'yer.ppm'))
    # Şehirlere yakınlık: tarlalar oralarda.
    d = json.load(open(os.path.join(HERE, '../../Assets/Game/Map/europe-3.json' if WORLD else '../../Assets/Game/Map/europe.json'))); m = Image.new('L', (N//2, H//2)); k = N/2/U; g = ImageDraw.Draw(m)
    for p in d['provinces']:
        x, y = (p['x']-X0)*k, (Y1-p['y'])*k; g.ellipse((x-13, y-13, x+13, y+13), fill=255)
    m.save(os.path.join(tmp, 'sehir.pgm'))

def boya(tmp, out):
    import numpy as np
    def pnm(name):
        b = open(os.path.join(tmp, name), 'rb').read(); kind, w, h, _ = b.split(None, 4)[:4]; w, h = int(w), int(h); c = 3 if kind == b'P6' else 1
        return np.frombuffer(b[-w*h*c:], np.uint8).reshape(h, w, c).astype(np.float32)/255
    def png(name, a):
        a = (np.clip(a, 0, 1)*255+.5).astype(np.uint8); h, w, c = a.shape
        raw = np.zeros((h, 1+w*c), np.uint8); raw[:, 0] = 2; f = a.reshape(h, -1); raw[0, 1:] = f[0]; raw[1:, 1:] = f[1:]-f[:-1]
        k = lambda t, d: struct.pack('>I', len(d))+t+d+struct.pack('>I', zlib.crc32(t+d))
        open(os.path.join(out, name), 'wb').write(b'\x89PNG\r\n\x1a\n'+k(b'IHDR', struct.pack('>IIBBBBB', w, h, 8, {1: 0, 3: 2, 4: 6}[c], 0, 0, 0))+k(b'IDAT', zlib.compress(raw.tobytes(), 9))+k(b'IEND', b''))
        print(name, a.shape)
    fr = lambda a: a-np.floor(a)
    mix = lambda a, b, t: a+(b-a)*t
    def ss(a, b, x): t = np.clip((x-a)/(b-a), 0, 1); return t*t*(3-2*t)
    def h(x, y):
        x, y = fr(x*.1031), fr(y*.1030); d = x*(y+33.33)+y*(x+33.33); x, y = x+d, y+d; return fr((x+y)*x)
    def noise(x, y, per=None):
        i, j = np.floor(x), np.floor(y); f, g = x-i, y-j; f, g = f*f*(3-2*f), g*g*(3-2*g)
        w = (lambda v: np.mod(v, per)) if per else (lambda v: v)
        return mix(mix(h(w(i), w(j)), h(w(i+1), w(j)), f), mix(h(w(i), w(j+1)), h(w(i+1), w(j+1)), f), g)
    def f4(x, y): return noise(x, y)*.5+noise(x*2.1+3, y*2.1+3)*.27+noise(x*4.3+7, y*4.3+7)*.15+noise(x*8.7, y*8.7)*.08
    def t4(x, y, per):   # döşenen
        return sum(noise(x*k+o, y*k+o, per*k)*a for k, o, a in ((1, 0, .5), (2, 3, .27), (4, 7, .15), (8, 0, .08)))
    def blur(a, s):
        fy, fx = np.fft.fftfreq(a.shape[0])[:, None], np.fft.rfftfreq(a.shape[1])[None]
        return np.fft.irfft2(np.fft.rfft2(a)*np.exp(-2*(math.pi*s)**2*(fx*fx+fy*fy)), a.shape).astype(np.float32)
    lum = lambda a: a[..., 0]*.3+a[..., 1]*.59+a[..., 2]*.11
    V = lambda *v: np.array(v, np.float32)

    # 1) Uzaktan görünen arazi: renk, saydamlık kanalında dağların gölgesi
    t = pnm('yer.ppm'); L = lum(t); kab = L-blur(L, 11)
    x, y = np.meshgrid(X0+(np.arange(N, dtype=np.float32)+.5)*U/N+100, Y1-(np.arange(H, dtype=np.float32)+.5)*U/N+100)
    gr = t[..., 1]-t[..., 0]; green = ss(-.045, .075, gr); sand = ss(-.02, -.085, gr)*ss(.6, .8, L); snow = ss(.02, 0, abs(t[..., 0]-t[..., 2]))*ss(.80, .9, L)
    e = lambda a: a[..., None]
    z = mix(mix(V(.425, .425, .255), V(.72, .60, .41), e(sand)), V(.20, .31, .15), e(green))
    wood = green*ss(.38, .62, f4(x*1.1, y*1.1)+green*.18)
    z = mix(z, V(.13, .215, .11), e(wood*.75)); z = mix(z, V(.86, .88, .9), e(snow*.8)); z = z*e(.93+.22*f4(x*2.6, y*2.6))
    if WORLD:   # kaynakta Grönland'ın buzulu yok
        cx, cy = dunya.proj(-41, 73); wx, wy = x-100, y-100; gx, gy = wx-cx+(f4(x*.8, y*.8)-.5)*2.2, wy-cy+(f4(x*.8+40, y*.8+40)-.5)*2.2
        ice = ss(1, .72, np.hypot(gx/5.6, gy/5.2)); z = mix(z, V(.84, .87, .90)*e(.93+.14*f4(x*1.7, y*1.7)), e(ice*.95)); snow = np.maximum(snow, ice); wood = wood*(1-ice); sand = sand*(1-ice)
        png('arazi-3.png', np.concatenate([z, e(.5+kab*2)], 2)); half = lambda a: (a[::2, ::2]+a[1::2, ::2]+a[::2, 1::2]+a[1::2, 1::2])/4
        return png('ortu-3.png', np.stack([half(wood), blur(pnm('sehir.pgm')[..., 0], 5)*(1-half(snow)), half(sand)], 2))
    # Fas'ın ucu resmin batısından taşar ve orada son sütun uzar: kenara doğru pütür erir, leke olmaz.
    W = 24; k = ss(W, 0, np.arange(W, dtype=np.float32)); col = z[:, :W].mean(1); col = np.stack([np.convolve(np.pad(col[:, i], 40, 'edge'), np.ones(81)/81, 'valid') for i in range(3)], 1)
    z[:, :W] = mix(z[:, :W], col[:, None], k[None, :, None]); kab[:, :W] *= 1-k
    png('arazi.png', np.concatenate([z, e(.5+kab*2)], 2))
    # 2) Neresi orman, neresi tarla, neresi kum
    half = lambda a: (a[::2, ::2]+a[1::2, ::2]+a[::2, 1::2]+a[1::2, 1::2])/4
    town = blur(pnm('sehir.pgm')[..., 0], 5)
    png('ortu.png', np.stack([half(wood), town*(1-half(snow)), half(sand)], 2))

    # 3) Yakından görünen dokular; 4 birimde bir döşenir
    T = 1024; a = (np.arange(T, dtype=np.float32)+.5)/T; u, v = np.meshgrid(a, a)
    def cells(x, y, px, py):
        i, j = np.floor(x), np.floor(y); f, g = x-i, y-j; best = np.full(x.shape, 9, np.float32); second = best.copy(); idx = np.zeros_like(best); idy = idx.copy()
        for q in (-1, 0, 1):
            for p in (-1, 0, 1):
                a, b = np.mod(i+p, px), np.mod(j+q, py); dx, dy = p+h(a, b)*.75+.12-f, q+h(a+17.3, b+17.3)*.75+.12-g; d = dx*dx+dy*dy; near = d < best
                second = np.where(near, best, np.minimum(second, d)); best = np.where(near, d, best); idx = np.where(near, a, idx); idy = np.where(near, b, idy)
        return h(idx+.5, idy+.5), np.sqrt(second)-np.sqrt(best), np.sqrt(best)
    grain = t4(u*120, v*120, 120)
    # Sırtlar 2,2 kat büyütülerek örneklenir.
    def ridge(u, v): return 1-abs(2*t4(u*48+(noise(u*24, v*24, 24)-.5)*1.2, v*48+(noise(u*24+9, v*24+9, 24)-.5)*1.2, 48)-1)
    cliff = np.clip((ridge(u, v)-ridge(u-.0046, v-.0046))*3.4, -.42, .42)
    wx, wy = (noise(u*24, v*24, 24)-.5)*2, (noise(u*24+5, v*24+5, 24)-.5)*2
    def trees(o): return cells(u*136+wx-o, v*136+wy-o, 136, 136)
    i1, _, c1 = trees(0); _, _, c2 = trees(.31)
    tree = mix(.72, 1.28, i1)*(.72+.5*ss(.6, .05, c1))*(1+(c2-c1)*.8)*ss(-.1, .3, .62-c1)
    png('doku.png', np.stack([grain, .5+cliff, tree*.5, noise(u*9, v*9, 9)], 2))
    ex, ey = u*40+(noise(u*12, v*12, 12)-.5)*1.3, v*56+(noise(u*12+9, v*12+9, 12)-.5)*1.7
    ti, edge, _ = cells(ex, ey, 40, 56); way = ti*6.28; P = V((.66, .55, .27), (.33, .42, .17), (.45, .36, .22), (.52, .53, .25), (.25, .35, .15))
    kind = (ti > .3).astype(int)+(ti > .52)+(ti > .72)+(ti > .88)
    f = P[kind]*e(1+.13*np.sin((ex/10*np.cos(way)+ey/14*np.sin(way))*330))*e(mix(.72, 1, ss(.02, .08, edge)))
    png('tarla.png', f*.86)

    # 4) Savaş izi: kararmış toprak ve küçük çukurlar
    W = 256; a = ((np.arange(W, dtype=np.float32)+.5)/W-.5)*2; u, v = np.meshgrid(a, a); r = np.sqrt(u*u+v*v)*(.86+.28*noise(u*4+9, v*4+9))
    al = np.interp(r, [0, .55, 1], [.82, .55, 0]); c = np.stack([np.interp(r, [0, .55], [q/255, w/255]) for q, w in ((16, 26), (12, 19), (9, 13))], 2)
    rnd = lambda i, j: float(fr(np.float64(math.sin(i*127.1+j*311.7)*43758.5)))
    for i in range(30):
        g, m, b = rnd(i, 1)*6.3, rnd(i, 2)*.7, .016+rnd(i, 3)*.034; d = np.hypot(u-math.cos(g)*m, v-math.sin(g)*m)/b
        for col, k in ((V(.42, .35, .27), .45*ss(1.5, 1.2, d)), (V(.05, .04, .03), .7*ss(1.05, .9, d))): c = mix(c, col, e(k)); al = al+(1-al)*k*(d < 1.5)
    png('iz.png', np.concatenate([c, e(al)], 2))

{'yer': yer, 'boya': boya}[sys.argv[1]](*sys.argv[2:])
