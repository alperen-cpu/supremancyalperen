"""Natural Earth admin-1 verisinden oyun haritasını üretir.
Kullanım: python3 bake.py <shp klasörü> <çıktı.json> [dunya]   (dunya: bütün dünya, bkz. dunya.py)"""
import sys, math, json, collections
from shp import dbf, shp
from provinces import C, MERGE, CENTROID, OIL, STEEL
WORLD = sys.argv[3:] == ["dunya"]
# Başlangıç gelirinin katı: konumu zor ülke daha çok kazanır (botlu maçlarla ölçüldü)
INCOME = {"TUR": 1.6, "RUS": 1.225, "UKR": 0.795, "DEU": 0.853, "FRA": 0.94, "GBR": 0.975, "ITA": 0.82, "EGY": 1.55, "IRN": 1.475, "SAU": 1.855, "DZA": 1.035}
src, out = sys.argv[1], sys.argv[2]
if WORLD: from dunya import C, MERGE, OIL, STEEL, INCOME, EASY, GUARD, INLAND, proj as world, inv; CENTROID = set()
R = math.radians
# Lambert konformal konik; 1 birim = 100 km
p1, p2, l0, f0 = R(36), R(62), R(22), R(50)
t = lambda f: math.tan(math.pi/4+f/2)
n = math.log(math.cos(p1)/math.cos(p2))/math.log(t(p2)/t(p1)); F = math.cos(p1)*t(p1)**n/n; r0 = F/t(f0)**n
def proj(lon, lat):
    r = 63.71*F/t(R(lat))**n; a = n*(R(lon)-l0)
    return r*math.sin(a), 63.71*r0-r*math.cos(a)
if WORLD: proj = world
def area(P): return sum(a[0]*b[1]-b[0]*a[1] for a, b in zip(P, P[1:]+P[:1]))/2

provs = []; byc = {}
for ci, c in enumerate(C):
    byc[c[0]] = []
    for k, (nm, lo, la, *seed) in enumerate(c[7]):
        byc[c[0]].append(len(provs)); provs.append(dict(name=nm, country=ci, capital=k == 0, city=proj(lo, la), seed=proj(*(seed or (lo, la))), ll=seed or (lo, la)))
NP = len(provs); back = {}
base = src+"/ne_10m_admin_1_states_provinces"
edge = {}; used = collections.Counter()
SAHARA = 27.66667   # Fas'ın güney sınırı; ötesi, Batı Sahra, kimsenin değil
def cut(g):
    """Çizgiyi geçen kenarlara tam çizgide bir köşe koyar; iki komşuda da aynı yere düşer."""
    out = g[:1]
    for a, b in zip(g, g[1:]):
        if -20 < a[0] < -7 and -20 < b[0] < -7 and (a[1]-SAHARA)*(b[1]-SAHARA) < 0:
            u, v = min(a, b), max(a, b); out.append((round(u[0]+(v[0]-u[0])*(SAHARA-u[1])/(v[1]-u[1]), 5), SAHARA))
        out.append(b)
    return out
for rec, rings in zip(dbf(base+".dbf"), shp(base+".shp")):
    if not rings: continue
    keep = []; a3 = rec["adm0_a3"]
    if WORLD:
        if a3 == "ATA": continue
        # Tarih değiştirme çizgisinin ötesi haritanın sağ ucuna gelir; Aleutların ucu ve kutbun ötesi atılır.
        far = lambda g: sum(p[0] for p in g)/len(g) < -169.5
        rings = [g if not far(g) else [(x+360, y) for x, y in g] for g in rings if not (a3 == "USA" and (far(g) or sum(p[0] for p in g)/len(g) > 0)) and max(p[1] for p in g) < 83.8]
    for g in rings:
        xs = [p[0] for p in g]; ys = [p[1] for p in g]
        if not WORLD and ((max(xs) < -12 and max(ys) < 45) or max(xs) < -26 or min(xs) > 80 or max(ys) < 4 or min(ys) > 71.3 or (min(ys) > 70 and min(xs) > 45)): continue
        keep.append(g)
    if not keep: continue
    big = max(keep, key=lambda g: abs(area(g)))
    lo = sum(p[0] for p in big)/len(big); la = sum(p[1] for p in big)/len(big)
    a3 = MERGE.get(rec["adm0_a3"], rec["adm0_a3"])
    if a3 in CENTROID:
        q = big[:-1]; w = [a[0]*b[1]-b[0]*a[1] for a, b in zip(q, q[1:]+q[:1])]; W = 3*sum(w)
        lo = sum((a[0]+b[0])*k for a, b, k in zip(q, q[1:]+q[:1], w))/W; la = sum((a[1]+b[1])*k for a, b, k in zip(q, q[1:]+q[:1], w))/W
    if a3 == "RUS" and 32 < lo < 36.7 and 44 < la < 46.3: a3 = "UKR"
    if WORLD and a3 == "FRA" and lo < -20: a3 = "GUY" if lo > -55 else "XX"
    if WORLD and (a3 == "FRA" and lo > 20 or a3 == "USA" and lo < -154 and la < 25): a3 = "XX"
    if a3 == "KAB": lo, la = 65, 44.5
    ok = a3 in byc if WORLD else a3 in byc and not (a3 in ("ESP", "PRT") and la < 35.9) and not (a3 == "RUS" and lo > 60.5)
    if ok:
        c = proj(lo, la); near = (lambda i: math.hypot((provs[i]["ll"][0]-lo)*math.cos(R(la)), provs[i]["ll"][1]-la)) if WORLD else lambda i: math.dist(provs[i]["seed"], c)
        rid = min(byc[a3], key=near); used[rid] += 1
    else:
        rid = -(2+back.setdefault(a3, len(back)))
    for g in keep:
        g = cut([(round(x, 5), round(y, 5)) for x, y in g])
        lower = -(2+back.setdefault("SAH", len(back))) if a3 == "MAR" else rid
        if a3 == "MAR" and rid < 0: rid = min(byc[a3], key=lambda i: math.dist(provs[i]["seed"], proj(lo, SAHARA)))
        for a, b in zip(g, g[1:]):
            if a != b: edge[(a, b)] = rid if a[1]+b[1] >= 2*SAHARA else lower
        if lower == rid: continue
        # Çizgi boyunca: kuzeyi Fas, güneyi harita dışı (halkalar saat yönünde)
        on = sorted({b for a, b, c in zip(g[-2:-1]+g, g, g[1:]+g[1:2]) if b[1] == SAHARA and (a[1]-SAHARA)*(c[1]-SAHARA) < 0})
        for a, b in zip(on[::2], on[1::2]): edge[(b, a)] = rid; edge[(a, b)] = lower
empty = [provs[i]["name"] for i in range(NP) if not used[i]]
if empty: print("BOŞ EYALET:", empty)

# Sınır kenarları: iki yanı farklı bölge
bd = {e: r for e, r in edge.items() if edge.get((e[1], e[0])) != r}
SEA = -1
pair = {}; adj = collections.defaultdict(set)
for (a, b), r in bd.items():
    o = edge.get((b, a), SEA); k = (min(a, b), max(a, b))
    pair[k] = (max(r, o), min(r, o)); adj[a].add(b); adj[b].add(a)
def key(a, b): return (min(a, b), max(a, b))
node = {v for v, s in adj.items() if len(s) != 2 or len({pair[key(v, w)] for w in s}) != 1}
P = {v: proj(*v) for v in adj}
TOL = .028 if WORLD else .035; kept = set(node); arcs = []
def dp(ch):
    st = [(0, len(ch)-1)]; ks = {0, len(ch)-1}
    while st:
        i, j = st.pop()
        if j-i < 2: continue
        (ax, ay), (bx, by) = P[ch[i]], P[ch[j]]; L = math.hypot(bx-ax, by-ay); m = -1; mi = 0
        for q in range(i+1, j):
            x, y = P[ch[q]]
            d = abs((bx-ax)*(y-ay)-(by-ay)*(x-ax))/L if L > 1e-9 else math.hypot(x-ax, y-ay)
            if d > m: m, mi = d, q
        if m > TOL: ks.add(mi); st += [(i, mi), (mi, j)]
    return [ch[i] for i in sorted(ks)]
def blunt(s):
    """Dünyada dar koy ve fiyortlar yakından kördüğüm olur: sivri ve ufak köşeleri en küçüğünden başlayarak siler."""
    s = list(s); least = 5 if s[0] == s[-1] else 2
    while len(s) > least:
        best = None
        for i in range(1, len(s)-1):
            (ax, ay), (bx, by), (cx, cy) = P[s[i-1]], P[s[i]], P[s[i+1]]; ux, uy, vx, vy = ax-bx, ay-by, cx-bx, cy-by
            big = abs(ux*vy-uy*vx)/2; turn = abs(math.degrees(math.atan2(ux*vy-uy*vx, ux*vx+uy*vy)))
            if (big < .0035 or turn < 48 and big < .12) and (best is None or big < best[0]): best = big, i
        if not best: break
        s.pop(best[1])
    return s
seen = set()
def walk(a, b):
    ch = [a, b]; seen.add(key(a, b))
    while ch[-1] not in node:
        v = ch[-1]; nx = [w for w in adj[v] if key(v, w) not in seen]
        if not nx: break
        seen.add(key(v, nx[0])); ch.append(nx[0])
    return ch
def add(ch):
    pr = pair[key(ch[0], ch[1])]
    if ch[0] == ch[-1]:
        m = max(range(len(ch)), key=lambda i: math.dist(P[ch[i]], P[ch[0]])); s = dp(ch[:m+1])[:-1]+dp(ch[m:])
        if len(s) < 4:
            q = max(1, m//2); s = [ch[0], ch[q], ch[m], ch[0]]
    else: s = dp(ch)
    if bd.get((ch[0], ch[1])) != pr[0]: s = s[::-1]   # a bölgesi hep yolun sağında
    if WORLD and SEA in pr: s = blunt(s)
    kept.update(s); arcs.append((pr, s))
for v in node:
    for w in list(adj[v]):
        if key(v, w) not in seen: add(walk(v, w))
for v in adj:
    for w in list(adj[v]):
        if key(v, w) not in seen: add(walk(v, w))

# Bölge halkaları
nxt = collections.defaultdict(lambda: collections.defaultdict(list))
for (a, b), r in bd.items(): nxt[r][a].append(b)
def rings_of(r):
    N = nxt[r]; res = []
    for s in list(N):
        while N[s]:
            a, b = s, N[s].pop(); ring = [a]
            while b != s:
                ring.append(b); opts = N[b]
                if not opts: ring = None; break
                if len(opts) == 1: c = opts.pop()
                else:
                    ux, uy = P[b][0]-P[a][0], P[b][1]-P[a][1]
                    def turn(w):
                        vx, vy = P[w][0]-P[b][0], P[w][1]-P[b][1]; return math.atan2(ux*vy-uy*vx, ux*vx+uy*vy)
                    c = min(opts, key=turn); opts.remove(c)
                a, b = b, c
            if ring:
                k = [v for v in ring if v in kept]
                if len(k) > 2: res.append(k)
    return res

def inside(p, G):
    x, y = p; c = False
    for (ax, ay), (bx, by) in zip(G, G[1:]+G[:1]):
        if (ay > y) != (by > y) and x < (bx-ax)*(y-ay)/(by-ay)+ax: c = not c
    return c
def cr(a, b, c): return (b[0]-a[0])*(c[1]-a[1])-(b[1]-a[1])*(c[0]-a[0])
def earclip(G):  # saat yönünün tersi
    I = list(range(len(G))); T = []; guard = 0; i = 0
    while len(I) > 3:
        if guard >= len(I):   # sadeleştirme kendine değdiyse en küçük dışbükey köşeyi kes
            m = len(I); w = [(cr(G[I[k-1]], G[I[k]], G[I[(k+1) % m]]), k) for k in range(m)]; pos = [x for x in w if x[0] > 0]
            if not pos: break
            k = min(pos)[1]; T += [I[k-1], I[(k+1) % m], I[k]]; I.pop(k); guard = 0; continue
        m = len(I); a, b, c = I[i % m-1], I[i % m], I[(i+1) % m]; A, B, D = G[a], G[b], G[c]; k = cr(A, B, D); ear = k > 0
        if ear:
            x0, x1 = min(A[0], B[0], D[0]), max(A[0], B[0], D[0]); y0, y1 = min(A[1], B[1], D[1]), max(A[1], B[1], D[1])
            for q in I:
                p = G[q]
                if x0 <= p[0] <= x1 and y0 <= p[1] <= y1 and p != A and p != B and p != D and cr(A, B, p) >= 0 and cr(B, D, p) >= 0 and cr(D, A, p) >= 0: ear = False; break
        if ear or k == 0:
            if ear: T += [a, c, b]
            I.pop(i % m); guard = 0
        else: i += 1; guard += 1
    bad = len(I) > 3
    if len(I) == 3: T += [I[0], I[2], I[1]]
    return T, bad
def mesh(rs, minA):
    G = [[P[v] for v in r] for r in rs]; outer = []; holes = []
    for g in G: (outer if area(g) < 0 else holes).append(g)   # shapefile: dış halka saat yönünde
    outer.sort(key=area); outer = [o for i, o in enumerate(outer) if i == 0 or -area(o) > minA]
    V = []; T = []; tot = 0
    for o in outer:
        g = o[::-1]; hs = [h for h in holes if inside(((h[0][0]+h[1][0])/2, (h[0][1]+h[1][1])/2), o)]
        tot += area(g)-sum(area(h) for h in hs)
        for h in sorted(hs, key=lambda h: -max(p[0] for p in h)):
            h = h[::-1]; i = max(range(len(h)), key=lambda i: h[i][0]); H = h[i]
            def clear(q):
                for a, b in zip(g, g[1:]+g[:1]):
                    if a in (H, q) or b in (H, q): continue
                    if (cr(H, q, a) > 0) != (cr(H, q, b) > 0) and (cr(a, b, H) > 0) != (cr(a, b, q) > 0): return False
                return True
            j = next(j for j in sorted(range(len(g)), key=lambda j: math.dist(g[j], H)) if clear(g[j]))
            g = g[:j+1]+h[i:]+h[:i+1]+g[j:]
        tr, bad = earclip(g); s = sum(-cr(g[a], g[b], g[c])/2 for a, b, c in zip(tr[::3], tr[1::3], tr[2::3]))
        T += [x+len(V) for x in tr]; V += g
    got = sum(-cr(V[a], V[b], V[c])/2 for a, b, c in zip(T[::3], T[1::3], T[2::3]))
    return V, T, outer, holes, tot, got
def real(tot, ring):
    """Gerçek km²: düzlem kutuplara doğru büyütür."""
    from dunya import BOY
    y = sum(p[1] for p in ring)/len(ring); la = inv(0, y)[1]; tall = (proj(0, la+.5)[1]-proj(0, la-.5)[1])/BOY
    return tot/BOY**2*111.2**2*math.cos(R(la))/tall
fl = lambda pts: [round(c, 3) for p in pts for c in p]
nb = collections.defaultdict(set); coast = set()
for (a, b), _ in arcs:
    if b >= 0: nb[a].add(b); nb[b].add(a)
    if a >= 0 and b == SEA or b >= 0 and a == SEA: coast.add(max(a, b))
MINA = .03 if WORLD else .012; J = dict(countries=[], provinces=[], borders=[], backVerts=[], backTris=[]); worst = 0; dropped = set()
for i, p in enumerate(provs):
    rs = rings_of(i)
    if not rs: continue
    V, T, O, H, tot, got = mesh(rs, MINA); e = abs(got-tot)/tot; worst = max(worst, e)
    if e > .005: print("üçgenleme farkı", p["name"], round(e, 4))
    for r in rs:
        if area([P[v] for v in r]) < 0 and [P[v] for v in r] not in O: dropped.update(r)
    city = p["city"]
    if not any(inside(city, o) for o in O):
        ring = min((o for o in O if -area(o) > .3 or o is O[0]), key=lambda o: min(math.dist(q, city) for q in o)) if WORLD else O[0]
        q = min(ring, key=lambda q: math.dist(q, city)); cx = sum(v[0] for v in ring)/len(ring); cy = sum(v[1] for v in ring)/len(ring)
        print("şehir dışarıda:", p["name"], round(math.dist(q, city)*100), "km")
        for k in range(1, 40):
            c2 = (q[0]+(cx-q[0])*k/40, q[1]+(cy-q[1])*k/40)
            if inside(c2, ring) and min(math.dist(c2, w) for w in ring) > .08: city = c2; break
    J["provinces"].append(dict(name=p["name"], country=p["country"], capital=p["capital"], coast=i in coast and not (WORLD and p["name"] in INLAND), resource=2 if p["name"] in OIL else 1 if p["name"] in STEEL else 3, x=round(city[0], 3), y=round(city[1], 3),
        area=round(real(tot, O[0]) if WORLD else tot*10000), verts=fl(V), tris=T, rings=[dict(p=fl(o)) for o in O], neighbors=sorted(nb[i])))
sums = collections.defaultdict(lambda: [0, 0, 0])
if WORLD:
    for p in J["provinces"]:
        v = max(p["rings"], key=lambda r: len(r["p"]))["p"]; q = list(zip(v[::2], v[1::2])); w = abs(area(q)); s = sums[p["country"]]
        s[0] += w; s[1] += w*sum(a for a, _ in q)/len(q); s[2] += w*sum(b for _, b in q)/len(q)
for c in C:
    x, y = proj(c[4], c[5])
    if WORLD and c[7]:
        w, sx, sy = sums[C.index(c)]; c = c[:6]+(round(min(3, max(.2, .17*w**.5)), 2),)+c[7:]
        if (c[4], c[5]) == (0, 0): x, y = sx/w, sy/w
    J["countries"].append(dict(code=c[0], name=c[1], label=c[1].replace('i','İ').replace('ı','I').upper(), color=c[2], playable=bool(c[3]), income=INCOME.get(c[0], 1), x=round(x, 3), y=round(y, 3), size=c[6], **({} if not WORLD else dict(easy=EASY[c[0]]) if c[3] else dict(guard=GUARD[c[0]]) if c[0] in GUARD else {})))
for r in list(nxt):
    if r <= -2:
        V, T, *_ = mesh(rings_of(r), .05); o = len(J["backVerts"])//2; J["backVerts"] += fl(V); J["backTris"] += [t+o for t in T]
for (a, b), s in arcs:
    if a < 0 and b < 0 and SEA not in (a, b): continue
    if all(v in dropped for v in s): continue
    pts = [P[v] for v in s]
    if a < 0 and s[0] == s[-1] and abs(area(pts[:-1])) < .05: continue
    J["borders"].append(dict(a=a, b=b, p=fl(pts)))
json.dump(J, open(out, "w"), ensure_ascii=False, separators=(",", ":"))
print("eyalet", len(J["provinces"]), "ülke", len(C), "sınır", len(J["borders"]), "köşe", sum(len(p["verts"])//2 for p in J["provinces"]), "arka", len(J["backVerts"])//2, "max fark", round(worst, 4))
print("komşusuz:", [p["name"] for p in J["provinces"] if not p["neighbors"]])
names = {p["name"] for p in J["provinces"]}
if (OIL | STEEL) - names or OIL & STEEL: print("UZMANLIK HATASI:", (OIL | STEEL) - names, OIL & STEEL)
for ci, c in enumerate(C):
    if c[3]:
        k = [sum(p["country"] == ci and p["resource"] == r for p in J["provinces"]) for r in (1, 2, 3)]
        print(c[1], "çelik/petrol/asker", k, "EKSİK" if 0 in k else "")
