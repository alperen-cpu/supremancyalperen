"""Oyunun bütün seslerini hesapla üretir (kayıt kullanmaz).
Kullanım: blender -b --factory-startup --python sounds.py -- <wav klasörü>"""
import sys, os, wave
import numpy as np
OUT = sys.argv[sys.argv.index("--")+1]; SR = 44100; rng = np.random.default_rng(7)
def T(sec): return np.arange(int(sec*SR))/SR
def noise(sec): return rng.standard_normal(int(sec*SR))
def band(x, lo=0, hi=None, soft=.25):
    """Yumuşak kenarlı bant geçiren süzgeç."""
    X = np.fft.rfft(x); f = np.fft.rfftfreq(len(x), 1/SR); g = np.ones_like(f)
    if lo: g *= 1/(1+(lo/np.maximum(f, 1e-3))**(1/soft))
    if hi: g *= 1/(1+(f/hi)**(1/soft))
    return np.fft.irfft(X*g, len(x))
def env(n, a, d): t = np.arange(n)/SR; return np.minimum(1, t/max(a, 1e-4))*np.exp(-t/d)
def conv(x, ir): n = len(x)+len(ir)-1; m = 1 << (n-1).bit_length(); return np.fft.irfft(np.fft.rfft(x, m)*np.fft.rfft(ir, m), m)[:n]
def room(sec, lo=80, hi=2500, pre=.02):
    """Açık arazi yankısı: seyrek ilk yansımalar ve boğuklaşan kuyruk."""
    n = int(sec*SR); t = np.arange(n)/SR; a = band(rng.standard_normal(n), lo, hi)*np.exp(-t*5/sec); b = band(rng.standard_normal(n), lo, hi/4)*np.exp(-t*3/sec); ir = a+b*1.2
    ir[:int(pre*SR)] = 0; ir /= np.sqrt((ir**2).sum())
    for k in range(5): ir[int((.03+.11*k*rng.uniform(.7, 1.3))*SR) % n] += .35*.7**k*rng.choice([-1, 1])
    return ir
def wet(x, ir, mix): y = conv(x, ir)*mix; y[:len(x)] += x; return y
def add(buf, x, at, gain=1, pan=0.):
    i = int(at*SR); n = len(buf); L, R = np.cos((pan+1)*np.pi/4), np.sin((pan+1)*np.pi/4); idx = (i+np.arange(len(x))) % n   # taşan kuyruk başa sarar: kusursuz döngü
    np.add.at(buf[:, 0], idx, x*gain*L); np.add.at(buf[:, 1], idx, x*gain*R)
def sat(x, k=2.): return np.tanh(x*k)/np.tanh(k)
def save(name, x, peak=.85):
    x = np.asarray(x); x = x-x.mean(0); x = x/np.abs(x).max()*peak; ch = 1 if x.ndim == 1 else 2
    with wave.open(os.path.join(OUT, name+".wav"), "wb") as w: w.setnchannels(ch); w.setsampwidth(2); w.setframerate(SR); w.writeframes((x*32767).astype("<i2").tobytes())
def fade(x, a=.004, b=.05): x = x.copy(); n, m = int(a*SR), int(b*SR); x[:n] *= np.linspace(0, 1, n); x[-m:] *= np.linspace(1, 0, m)**2; return x

FIELD, FAR, HALL = room(2.6, 60, 1800), room(3.5, 40, 500, .06), room(2.8, 90, 3200)
def boom(size=1., far=0.):
    d = 1.6*size; n = int(d*SR); t = np.arange(n)/SR
    sub = np.sin(2*np.pi*(34*t+26*.12*(1-np.exp(-t/.12))))*env(n, .004, .38*size); body = band(noise(d), 40, 420)*env(n, .002, .22*size); roar = band(noise(d), 60, 1500)*env(n, .02, .3*size)*(1+.6*band(noise(d), 0, 14)*8)
    crack = band(noise(d), 900, 9000)*env(n, .0005, .02); deb = np.zeros(n)
    for _ in range(int(40*size)): i = int(rng.uniform(.15, .9)*n); k = min(n-i, 900); deb[i:i+k] += rng.uniform(.1, 1)*band(rng.standard_normal(900), 1200, 6000)[:k]*env(k, .0005, .004)
    x = sat(sub*1.5+body*2.2+roar*.9+crack*(1-far)*.7, 1.8)+deb*.05*(1-far)
    if far: x = band(x, 25, 1800*(1-far)+160)
    return wet(x, FAR if far > .5 else FIELD, .55+far*.6)
def shot(cal=1., far=0.):
    n = int(.28*SR); crack = band(noise(.28), 700/cal, 8500)*env(n, .0003, .011*cal); body = band(noise(.28), 110/cal, 900)*env(n, .0006, .035*cal); th = np.sin(2*np.pi*(95/cal)*T(.28))*env(n, .001, .03*cal)
    x = sat(crack*1.6+body*1.8+th, 2.4)
    if far: x = band(x, 60, 3600*(1-far)+350)
    return wet(x, FAR if far > .6 else FIELD, .3+far*.8)
def clank(f=900, d=.18, hard=1.):
    n = int(d*4*SR); t = np.arange(n)/SR; x = sum(rng.uniform(.4, 1)*np.sin(2*np.pi*f*r*t+rng.uniform(0, 6))*np.exp(-t/(d/(1+i*.45))) for i, r in enumerate((1, 1.51, 2.37, 3.19, 4.43, 5.9)))
    return x*.4+band(rng.standard_normal(n), 1500, 9000)*env(n, .0003, .006)*hard
def boot(heavy=1.):
    n = int(.2*SR); return band(noise(.2), 50, 260)*env(n, .004, .03)*2.4*heavy+band(noise(.2), 900, 5200)*env(n, .008, .035)*.45+np.concatenate([np.zeros(int(.05*SR)), band(noise(.15), 700, 4200)*env(int(.15*SR), .012, .03)*.4])[:n]
def drum(f=52, d=.7): n = int(d*2*SR); t = np.arange(n)/SR; return sat(np.sin(2*np.pi*(f*t+f*.05*(1-np.exp(-t/.03))))*env(n, .002, d*.45)*1.4+band(rng.standard_normal(n), 80, 900)*env(n, .001, .03)*1.6, 1.6)
def radio(sec): n = int(sec*SR); x = band(noise(sec), 700, 2600)*.5; return x*np.concatenate([np.ones(int(n*.9)), np.linspace(1, 0, n-int(n*.9))])

# --- Arayüz: küçük, mekanik ---
def mix(sec, *parts):
    x = np.zeros(int(sec*SR))
    for at, p in parts: i = int(at*SR); k = min(len(p), len(x)-i); x[i:i+k] += p[:k]
    return x
n = int(.05*SR); save("tik", fade(mix(.09, (0, band(noise(.05), 1800, 7000)*env(n, .0004, .004)), (0, clank(1900, .008, .3)*.25), (.028, band(noise(.05), 1200, 5000)*env(n, .0004, .005)*.6), (0, band(noise(.05), 120, 500)*env(n, .001, .012)*.5))), .5)
n = int(.26*SR); x = band(noise(.26), 350, 2600)*np.sin(np.pi*np.arange(n)/n)**2*.35; k = clank(420, .05, .5)[:int(.12*SR)]; x[-len(k):] += k*env(len(k), .0005, .03)*.7; save("panel", fade(x), .42)
x = np.zeros(int(.62*SR)); r = radio(.5); x[:len(r)] += r*.35
for at, f in ((.06, 1180), (.17, 1180)): q = T(.07); x[int(at*SR):int(at*SR)+len(q)] += np.sin(2*np.pi*f*q)*np.sin(np.pi*q/.07)**.5*.55
c = band(noise(.03), 800, 5000)*env(int(.03*SR), .0003, .005); x[:len(c)] += c*1.5; x[int(.5*SR):int(.5*SR)+len(c)] += c*1.6; save("emir", fade(sat(x, 1.5)), .5)
q = T(.34); x = band(np.sign(np.sin(2*np.pi*118*q)), 60, 1100)*(np.sin(2*np.pi*5.9*q) > -.2)*env(len(q), .004, .3); save("hata", fade(x), .42)
# --- Olaylar ---
b = np.zeros((int(1.9*SR), 2))
for i, at in enumerate((.02, .42, .8, 1.02)): add(b, wet(clank(rng.uniform(480, 640), .11, 1.4), HALL, .25), at, rng.uniform(.7, 1), rng.uniform(-.3, .3)); add(b, drum(90, .12), at, .5)
save("insaat", b*np.linspace(1, .0, len(b))[:, None]**.35, .6)
b = np.zeros((int(1.6*SR), 2)); add(b, wet(clank(310, .3, 1), HALL, .4), .0, 1); add(b, wet(clank(470, .22, .8), HALL, .4), .16, .7); add(b, drum(60, .4), 0, .9); save("insaatbitti", b*np.linspace(1, 0, len(b))[:, None]**.5, .6)
b = np.zeros((int(2.3*SR), 2))
for i in range(4):
    for _ in range(9): add(b, boot(rng.uniform(.6, 1)), .05+i*.5+rng.normal(0, .014), rng.uniform(.4, 1), rng.uniform(-.7, .7))
save("birlik", wet(b[:, 0], FIELD, .2)[:len(b)]*np.linspace(1, 0, len(b))**.3, .6)
def siren(sec, top=520, rise=1.7):
    t = T(sec); f = np.where(t < rise, 150+(top-150)*(1-np.exp(-t/rise*3)), top); down = sec-2.2; f = np.where(t > down, top*np.exp(-(t-down)/1.9), f)*(1+.004*np.sin(2*np.pi*5*t)); ph = 2*np.pi*np.cumsum(f)/SR
    x = sum(a*np.sin(k*ph+p) for k, a, p in ((1, 1, 0), (2, .55, 1), (3, .42, 2), (4, .2, .5), (5, .16, 1.4), (7, .07, 0)))+.5*np.sin(1.2*ph)+.22*np.sin(2.4*ph); return band(x*np.minimum(1, t/.5)*np.minimum(1, (sec-t)/1.6), 120, 2600)
b = np.zeros((int(8*SR), 2)); add(b, wet(siren(6), FAR, .9)[:int(7.8*SR)], 0, .32); add(b, boom(1.3, .6), 1.1, .8, -.4); add(b, boom(1.1, .75), 2.5, .6, .5); add(b, boom(1.2, .7), 4.1, .6, .1); add(b, wet(drum(40, 1.4), HALL, .6), 0, 1.1); save("savasilani", b*np.minimum(1, (len(b)-np.arange(len(b)))/SR/1.5)[:, None], .8)
def brass(f, sec, a=.12):
    t = T(sec); v = 1+.003*np.sin(2*np.pi*4.8*t)*np.minimum(1, t/.6); ph = 2*np.pi*np.cumsum(f*v)/SR; e = np.minimum(1, t/a)*np.minimum(1, (sec-t)/.35); return sum(np.sin(k*ph)*e**(1+k*.22)/k**1.05 for k in range(1, 13))
b = np.zeros((int(4.6*SR), 2))
for f, g in ((174.6, 1), (220, .8), (261.6, .8)): add(b, wet(brass(f, 2.6, .35), HALL, .5)[:int(4.5*SR)], 0, g*.3, (f-220)/120)
save("baris", b*np.minimum(1, (len(b)-np.arange(len(b)))/SR)[:, None], .5)
b = np.zeros((int(4.4*SR), 2))
for i in range(26): at = i*.052; add(b, band(noise(.09), 180, 5200)*env(int(.09*SR), .0005, .022), at, .12+.5*(i/26)**2, .25)
for at in (1.36, 1.72): add(b, wet(drum(48, 1.), HALL, .5), at, 1.3)
for f in (130.8, 196, 261.6, 329.6): add(b, wet(brass(f, 1.5, .05), HALL, .45), 1.36, .2, (f-220)/200)
save("elegecirme", b*np.minimum(1, (len(b)-np.arange(len(b)))/SR/1.2)[:, None], .7)
# --- Savaş ---
for i in range(3): save(f"patlama{i+1}", fade(boom(rng.uniform(.9, 1.35)), .001, .8), .9)
L = 16; b = np.zeros((L*SR, 2))
for _ in range(15):   # makineli tüfek serileri
    at, pan, far, cal, rate = rng.uniform(0, L), rng.uniform(-.8, .8), rng.uniform(.15, .8), rng.uniform(.8, 1.5), rng.uniform(.07, .115); s = [shot(cal, far) for _ in range(3)]
    for k in range(rng.integers(4, 13)): add(b, s[k % 3], at+k*rate+rng.normal(0, .003), (1-far*.65)*rng.uniform(.4, .55), pan)
for _ in range(26): far = rng.uniform(.2, .85); add(b, shot(rng.uniform(.9, 1.3), far), rng.uniform(0, L), (1-far*.6)*.5, rng.uniform(-.9, .9))
for _ in range(9): far = rng.uniform(.35, .9); add(b, boom(rng.uniform(.9, 1.4), far), rng.uniform(0, L), 1.25-far*.6, rng.uniform(-.7, .7))
for _ in range(3): add(b, shot(4.2, .35), rng.uniform(0, L), 1.1, rng.uniform(-.5, .5))   # tank topu
save("savas", sat(b/np.abs(b).max()*1.8, 1.2), .8)
# --- Yürüyüş döngüleri ---
L = 6; b = np.zeros((L*SR, 2))
for i in range(12):
    for _ in range(11): add(b, boot(rng.uniform(.6, 1)), i*.5+rng.normal(.02, .016) % L, rng.uniform(.3, 1), rng.uniform(-.8, .8))
    if rng.random() < .5: add(b, clank(rng.uniform(2200, 3600), .02, .3), i*.5+rng.uniform(.05, .3), .05, rng.uniform(-.6, .6))
save("yuruyus", b, .6)
L = 6; N = L*SR; t = np.arange(N)/SR; b = np.zeros((N, 2)); hz = 27; w = 1+.012*np.sin(2*np.pi*t/3)
ph = np.cumsum(hz*w)/SR; ph *= round(ph[-1])/ph[-1]; pulse = np.exp(-((ph % 1))*7)*(.75+.25*np.sin(2*np.pi*ph/6)); eng = band(pulse*(1+.5*rng.standard_normal(N)), 25, 420); ex = band(rng.standard_normal(N), 90, 900)*pulse; whine = np.sin(2*np.pi*round(612*L)/L*t)*.02+np.sin(2*np.pi*round(1224*L)/L*t)*.012
m = eng/np.abs(eng).max()+ex*.55+whine; b[:, 0] += m; b[:, 1] += np.roll(m, 160)
for i in range(int(L*8.5)): at = i/8.5; add(b, clank(rng.uniform(260, 420), .03, 1)*.5, at+rng.normal(0, .006) % L, rng.uniform(.1, .3), rng.uniform(-.4, .4))
for _ in range(5): q = T(.3); add(b, band(np.sin(2*np.pi*(1500*q+260*np.sin(2*np.pi*3*q)))*np.sin(np.pi*q/.3)**2, 600, 4000), rng.uniform(0, L), .05, rng.uniform(-.4, .4))
save("tank", sat(b/np.abs(b).max()*1.6, 1.2), .6)
# --- Uçak geçişi: yaklaşırken tiz, geçince boğuk ---
L = 9; N = L*SR; t = np.arange(N)/SR; near = 1/(1+((t-3.6)/1.05)**2); w_ = rng.standard_normal(N); hi = band(w_, 700, 5200)*near**1.7*np.where(t < 3.6, 1, np.exp(-(t-3.6)*1.1)); lo = band(rng.standard_normal(N), 45, 480)*(near**.8)*np.where(t < 3.6, .55, 1.25); cr = 1+.5*np.clip(band(rng.standard_normal(N), 0, 18)*14, -1, 1)
f_ = np.where(t < 3.6, 1, 1)*(1900-700/(1+np.exp(-(t-3.6)*3.2))); wh = np.sin(2*np.pi*np.cumsum(f_)/SR)*near**2*.12; j = (hi*.8+lo*2.6*cr)+wh*np.abs(hi).max()*.5; pan = np.clip((3.6-t)/3, -1, 1)*.8
save("ucak", np.stack([j*np.cos((pan+1)*np.pi/4), j*np.sin((pan+1)*np.pi/4)], 1)*np.minimum(1, np.minimum(t/1.2, (L-t)/2))[:, None], .75)
# --- Ortam: rüzgâr ve çok uzakta top sesleri ---
L = 24; N = L*SR; t = np.arange(N)/SR; b = np.zeros((N, 2))
for c in (0, 1):
    for lo, hi, g, k in ((60, 320, 1, 2), (300, 900, .4, 3), (900, 2400, .1, 5)): b[:, c] += band(rng.standard_normal(N), lo, hi)*g*(.6+.4*np.sin(2*np.pi*k*t/L+c*.8+g*5))*(.7+.3*np.sin(2*np.pi*(k+4)*t/L+c))
b /= np.abs(b).max()
for _ in range(6): add(b, boom(1.5, .95), rng.uniform(0, L), .35, rng.uniform(-.8, .8))
save("ortam", b, .5)
# --- Giriş müziği: ağır savaş davulu, yaylı ve bakır ---
bpm = 72; beat = 60/bpm; bars = 16; L = bars*4*beat; N = int(L*SR); b = np.zeros((N, 2)); MIDI = lambda m: 440*2**((m-69)/12)
def strings(f, sec):
    t = T(sec); x = np.zeros(len(t)); e = np.minimum(1, t/1.1)*np.minimum(1, (sec-t)/1.3)
    for k in range(6): ph = 2*np.pi*np.cumsum(f*(1+rng.normal(0, .0035)+.0025*np.sin(2*np.pi*rng.uniform(4.6, 5.6)*t+rng.uniform(0, 6))))/SR+rng.uniform(0, 6); x += sum(np.sin(h*ph)/h**1.25 for h in range(1, 15))
    return band(x*e+band(rng.standard_normal(len(t)), 1800, 6000)*e*.12, 50, 2300)
CH = [(38, 50, 57, 62, 65), (34, 46, 53, 58, 65), (41, 48, 57, 60, 65), (36, 48, 55, 60, 64), (38, 50, 57, 62, 65), (34, 46, 53, 62, 65), (43, 50, 55, 58, 67), (33, 45, 52, 57, 61)]; two = 8*beat
for i, ch in enumerate(CH):
    for j, m_ in enumerate(ch): add(b, wet(strings(MIDI(m_), two+1.2), HALL, .35), i*two, (.09 if j else .15)*(.75+.25*(i > 3)), (j-2)*.28)
MEL = [(0, 62, 3), (3, 65, 1), (4, 64, 2), (6, 62, 2), (8, 58, 4), (12, 57, 4), (16, 60, 3), (19, 62, 1), (20, 65, 4), (24, 64, 6)]
for rep in (0, 1):
    for at, m_, d in MEL:
        for o, g in ((0, .16), (-12, .12)): 
            if rep or o: add(b, wet(brass(MIDI(m_+o), d*beat*.98, .1), HALL, .5), (rep*32+at)*beat, g*(1.15 if rep else .8), -.15)
for bar in range(bars):
    hard = bar >= 8
    for at, g in ((0, 1), (1.5, .55), (2, .8), (3.5, .5)) if hard else ((0, .9), (2.5, .45)): add(b, wet(drum(44, 1.1), HALL, .55), (bar*4+at)*beat, g*.85, 0)
    if hard:
        for k in range(16): add(b, band(noise(.07), 200, 4800)*env(int(.07*SR), .0005, .016), (bar*4+k/4)*beat+rng.normal(0, .003), (.16 if k % 4 == 0 else .07), .25)
    if bar in (7, 15):
        for k in range(24): add(b, drum(70, .25), (bar*4+2+k/12)*beat, .1+.3*k/24, .1)
for _ in range(4): add(b, boom(1.5, .92), rng.uniform(0, L), .3, rng.uniform(-.8, .8))
save("muzik", sat(b/np.abs(b).max()*1.5, 1.1), .75)
# --- Gemi düdüğü: iki tok boru, limanda yankı --- (sona eklendi ki önceki sesler değişmesin)
def horn(sec):
    n = int(sec*SR); t = np.arange(n)/SR; x = np.zeros(n)
    for f, g in ((98, 1), (123.5, .8), (147, .35)):
        w = f*(1+.012*np.exp(-t/.12))+.35*np.sin(2*np.pi*4.7*t); p = 2*np.pi*np.cumsum(w)/SR
        x += g*sum(np.sin(k*p+k)/k**1.05 for k in range(1, 14))
    return band(sat(x*.35+band(noise(sec), 150, 1800)*.12, 1.6), 60, 1900)*np.minimum(1, t/.09)*np.minimum(1, (sec-t)/.25)
save("gemi", fade(wet(mix(3.2, (0, horn(.7)), (1.0, horn(1.5))), room(3.4, 60, 1500, .09), .9), .01, .8), .7); print("tamam")
