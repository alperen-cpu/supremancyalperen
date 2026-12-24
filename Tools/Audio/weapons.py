"""Silah ve uçak sesleri: basınç dalgası, frekansa göre sönen gürültü ve arazi yankısı modeli.
sounds.py'den sonra çalışır, aynı adlı seslerin yerine geçer.  Kullanım: python3 weapons.py -- <wav klasörü>"""
import os, sys
exec(open(os.path.join(os.path.dirname(os.path.abspath(__file__)), "sounds.py")).read().split("# --- Arayüz")[0])
rng = np.random.default_rng(21)
def low(x, hz): return band(x, 0, hz, .5)
def echoes(x, sec, n, first, damp, dark):
    """Tepelerden ve binalardan dönen, gittikçe boğuklaşan yankılar."""
    y = np.zeros(int(sec*SR)); k = min(len(x), len(y)); y[:k] += x[:k]; at = first
    for i in range(n):
        e = low(x, dark/(1+i*.7))*damp*np.exp(-i*.38)*rng.uniform(.6, 1.2); j = int(at*SR)
        if j >= len(y): break
        k = min(len(e), len(y)-j); y[j:j+k] += e[:k]; at += first*rng.uniform(.35, .95)
    return y
def rumble(sec, base, slope=.6, lo=28, hi=11000, tilt=.25):
    """Pes sesler uzun, tiz sesler kısa yaşar: patlamaların doğal gövdesi."""
    n = int(sec*SR); t = np.arange(n)/SR; x = np.zeros(n); f = lo
    while f < hi:
        d = base*(f/60)**-slope; b = band(rng.standard_normal(n), f, f*1.6, .12); b /= b.std(); x += b*np.exp(-t/d)*(f/60)**-tilt; f *= 1.6
    return x
def blast(T_, sec, base, crack=1., body=1.):
    n = int(sec*SR); t = np.arange(n)/SR; wave_ = (1-t/T_)*np.exp(-1.1*t/T_); ref = np.zeros(n); d = int(.0065*SR); ref[d:] = wave_[:-d]*.55
    r = rumble(sec, base); r *= np.minimum(1, t/.0012)/np.abs(r).max()
    return sat(wave_*2.2+ref+r*1.5*body+band(rng.standard_normal(n), 1800, 12000)*np.exp(-t/.006)*crack, 2.6)
def debris(sec, count, a=.2):
    x = np.zeros(int(sec*SR))
    for _ in range(count):
        i = int(min(.97, a+abs(rng.normal(0, .28)))*len(x)); k = min(len(x)-i, 1500); x[i:i+k] += (band(rng.standard_normal(1500), rng.uniform(500, 1500), rng.uniform(2500, 7000))*env(1500, .0005, rng.uniform(.003, .012)))[:k]*rng.uniform(.1, 1)**2
    return x
def stereo(x, pan=0., width=.004):
    d = int(width*SR); L, R = np.cos((pan+1)*np.pi/4), np.sin((pan+1)*np.pi/4); y = np.concatenate([np.zeros(d), x[:-d]]) if d else x
    return np.stack([x*L*1.2+low(y, 900)*.35, y*R*1.2+low(x, 900)*.35], 1)
def out(name, x, peak=.9, tail=.6): x = band(x, 24) if x.ndim == 1 else np.stack([band(x[:, 0], 24), band(x[:, 1], 24)], 1); n = len(x); f = np.minimum(1, (n-np.arange(n))/SR/tail)**1.5; save(name, x*(f[:, None] if x.ndim == 2 else f), peak)
# Tank topu: sert çatlama, göğse vuran basınç, uzun yankı, düşen kovan
for i in range(3):
    x = echoes(blast(.011*rng.uniform(.9, 1.2), 1.6, .42*rng.uniform(.9, 1.15), 1.3), 3.4, 6, .24, .5, 1500)
    for at, g in ((.95, .06), (1.12, .035)): c = clank(rng.uniform(900, 1300), .07, .4); j = int(at*SR); x[j:j+len(c)] += c*g
    out(f"tanktop{i+1}", stereo(x), .92, 1.2)
# Top atışı: uzak namlu sesi, ıslık, isabet
for i in range(3):
    b = np.zeros(int(5.2*SR)); g = echoes(low(blast(.018, 1.6, .5, .1), 520), 2.6, 5, .3, .55, 380); b[:len(g)] += g*.55
    n = int(1.15*SR); t = np.arange(n)/SR; u = t/t[-1]; f = 2100*(1-u)**.6+620; ph = 2*np.pi*np.cumsum(f)/SR; nz = band(rng.standard_normal(n), 700, 3200); w_ = (np.sin(ph+.6*low(rng.standard_normal(n), 60)*20)*.35+nz*.8)*u**2.6*.3; j = int(.75*SR); b[j:j+n] += w_
    x = echoes(blast(.016*rng.uniform(.9, 1.3), 2.0, .62*rng.uniform(.9, 1.2), .7), 3.2, 5, .31, .42, 900); x[:int(2.2*SR)] += debris(2.2, 90)*.22; j += n-int(.02*SR); k = min(len(x), len(b)-j); b[j:j+k] += x[:k]
    out(f"top{i+1}", stereo(b, rng.uniform(-.2, .2)), .9, 1.)
# Patlama: yakın, molozlu
for i in range(3): x = echoes(blast(.017*rng.uniform(.8, 1.4), 2.2, .7*rng.uniform(.85, 1.25), .8), 3.4, 5, .27, .4, 1000); x[:int(2.4*SR)] += debris(2.4, 130)*.25; out(f"patlama{i+1}", stereo(x), .92, 1.2)
# Tüfek ve makineli serileri
for i, (rate, cnt, cal) in enumerate(((.088, 9, 1.), (.105, 6, 1.5), (.0, 5, .9))):
    b = np.zeros(int(2.6*SR)); at = .01
    for k in range(cnt):
        s = echoes(blast(.0011*cal, .5, .055*cal, 1.6, .8), 1.1, 5, .09, .3, 1700); j = int(at*SR); m = min(len(s), len(b)-j); b[j:j+m] += s[:m]*rng.uniform(.8, 1); at += (rate or rng.uniform(.14, .34))*rng.uniform(.96, 1.05)
    out(f"tufek{i+1}", stereo(b, rng.uniform(-.3, .3)), .8, .7)
# Savaş yatağı: yalnız uzaktan gelen boğuk çatışma, yakın sesleri oyun tek tek çalar
L = 16; b = np.zeros((L*SR, 2))
for _ in range(16):
    s = low(echoes(blast(.0012, .5, .07, .6), 1.4, 5, .16, .5, 700), 850); at, pan = rng.uniform(0, L), rng.uniform(-.9, .9)
    for k in range(rng.integers(3, 11)): add(b, s, at+k*.095+rng.normal(0, .003), rng.uniform(.25, .4), pan)
for _ in range(11): add(b, low(echoes(blast(.02, 2, .8, .1), 3.6, 5, .4, .5, 260), 300), rng.uniform(0, L), rng.uniform(.5, 1), rng.uniform(-.8, .8))
save("savas", b, .7)
# Jet geçişi: yerden yansımanın kayan tarağı, art yakıcı çatırtısı, geçtikten sonra uzun gürleme
def flyby(L, t0, fast):
    N = int(L*SR); t = np.arange(N)/SR; s = (t-t0)*fast; dist = np.sqrt(1+s*s); amp = 1/dist**1.5; after = 1/(1+np.exp(-(t-t0-.06)*14))
    c = rng.standard_normal(N); c = np.where(c > 0, c**2*.9, c*.75); c -= c.mean()   # sivri tepeler: çatırtı
    roar = band(c, 35, 700)*3.2*(.35+after)*amp**.75; mid = band(c, 600, 3200)*1.5*amp*(.55+.7*after*np.exp(-np.maximum(0, t-t0)*.9)); hiss = band(rng.standard_normal(N), 3000, 10000)*.55*amp**2
    dop = 1/(1+.72*s/dist); wh = sum(np.sin(2*np.pi*np.cumsum(f*dop)/SR)*g for f, g in ((1450, 1), (2230, .6), (2900, .35)))*.09*amp**1.6*(1-.75*after)
    x = roar+mid+hiss+wh; lag = (.0007+.0052/dist)*SR; i = np.arange(N)-lag; x = x+.62*np.interp(i, np.arange(N), x); x = sat(x/np.abs(x).max()*1.7, 1.5)
    x = x+conv(low(x, 500), room(2.8, 40, 420, .08))[:N]*.28; pan = np.clip(-s/3, -1, 1)*.85; f_ = np.minimum(1, np.minimum(t/.5, (L-t)/2.2))
    return np.stack([x*np.cos((pan+1)*np.pi/4), x*np.sin((pan+1)*np.pi/4)], 1)*f_[:, None]
save("ucak", flyby(7.5, 2.3, 1.7), .8); save("ucak2", flyby(6.5, 1.7, 2.4)[:, ::-1], .8)
# Hava saldırısı: alçak geçiş ve ardı ardına bombalar
b = flyby(6.8, 1.1, 2.6)*.7
for k in range(4): x = stereo(echoes(blast(.02, 2, .75, .7), 3.2, 4, .3, .4, 850), -.3+.2*k); j = int((1.5+k*.21+rng.normal(0, .02))*SR); m = min(len(x), len(b)-j); b[j:j+m] += x[:m]*rng.uniform(.75, 1)
save("bomba", b*np.minimum(1, (len(b)-np.arange(len(b)))/SR/1.5)[:, None], .92)
# Tank kalkışı: dizel yüklenir, palet gıcırdar, uzaklaşır (döngü değil)
L = 3.6; N = int(L*SR); t = np.arange(N)/SR; hz = 24+20*np.minimum(1, t/.7)-7*np.clip((t-.9)/.5, 0, 1); ph = np.cumsum(hz)/SR; pulse = np.exp(-(ph % 1)*6)*(.7+.3*np.sin(2*np.pi*ph/6)); load = .5+.5*np.minimum(1, t/.5)
eng = band(pulse*(1+.7*rng.standard_normal(N)), 28, 330); x = eng/np.abs(eng).max()*load+band(rng.standard_normal(N), 150, 1400)*pulse*.5*load+np.sin(2*np.pi*np.cumsum(500+hz*13)/SR)*.018
at = .7
while at < L-.3: c = band(rng.standard_normal(int(.09*SR)), 700, 4200)*env(int(.09*SR), .002, .018)+clank(rng.uniform(280, 420), .02, .5)[:int(.08*SR)].mean(); j = int(at*SR); x[j:j+len(c)] += c*.4; at += .085*rng.uniform(.93, 1.07)
x = sat(x*1.2, 1.4); x = x+conv(x, room(1.2, 60, 900))[:N]*.12; save("tank", stereo(x*np.minimum(1, t/.08)*np.minimum(1, (L-t)/1.9)), .6)
# İnşaat emri: telsiz mandalı, yüklenen dizel, yere oturan beton blok ve dökülen çakıl. Çınlayan metal yok.
rng = np.random.default_rng(33)
def thud(sec, f, d):
    """Ağır ve sönük darbe: toprağın yuttuğu kütle."""
    n = int(sec*SR); t = np.arange(n)/SR
    m = band(rng.standard_normal(n), 160, 1100); m /= np.abs(m).max(); k = band(rng.standard_normal(n), 220, 520); k /= np.abs(k).max()   # telefon hoparlörünün duyurduğu kısım
    return sat(np.sin(2*np.pi*(f*t+f*.05*(1-np.exp(-t/.02))))*env(n, .003, d)*.7+m*env(n, .002, d*.45)*1.5+k*env(n, .004, d*.9)*1.1, 1.6)
L = 1.7; N = int(L*SR); t = np.arange(N)/SR; x = np.zeros(N)
def lay(p, at, g): j = int(at*SR); m = min(len(p), N-j); x[j:j+m] += p[:m]*g
k = int(.09*SR); lay(band(rng.standard_normal(k), 700, 2600)*env(k, .001, .03), 0, .3)
u = np.clip((t-.06)/.42, 0, 1); hz = 26+22*u-12*np.clip((t-.6)/.4, 0, 1); ph = np.cumsum(hz)/SR; pulse = np.exp(-(ph % 1)*5)
eng = band(pulse*(1+.6*rng.standard_normal(N)), 45, 260)*.5; e2 = band(pulse*rng.standard_normal(N), 180, 1300); eng = eng/np.abs(eng).max()*.6+e2/np.abs(e2).max(); x += eng/np.abs(eng).max()*np.minimum(1, t/.12)*np.exp(-np.maximum(0, t-.55)/.22)*.6
lay(thud(1., 62, .16), .58, 1.); lay(thud(.6, 60, .08), .74, .35)
g = np.zeros(int(.8*SR))
for _ in range(70): i = int(min(.9, abs(rng.normal(0, .3)))*len(g)); m = min(len(g)-i, 700); g[i:i+m] += (band(rng.standard_normal(700), 500, 2800)*env(700, .001, .004))[:m]*rng.uniform(.1, 1)
lay(g/np.abs(g).max(), .62, .3)
x = x+conv(low(x, 700), room(.9, 50, 600))[:N]*.14; save("insaat", stereo(x*np.minimum(1, (L-t)/.5)), .62)
# İnşaat bitti: boğuk trampet, iki vuruş ve ağır bir kapanış
L = 1.5; N = int(L*SR); t = np.arange(N)/SR; x = np.zeros(N)
def snare(g_): k = int(.2*SR); return (np.sin(2*np.pi*178*np.arange(k)/SR)*env(k, .001, .03)*.7+band(rng.standard_normal(k), 300, 3600)*env(k, .001, .045))*g_
for at, v in ((0, .25), (.055, .32), (.11, .8), (.36, 1.)): lay(snare(v), at, .75)
lay(thud(.9, 66, .13), .36, .6)
x = x+conv(low(x, 1800), room(.8, 80, 1200))[:N]*.16; save("insaatbitti", stereo(x*np.minimum(1, (L-t)/.5)), .55)
print("tamam")
