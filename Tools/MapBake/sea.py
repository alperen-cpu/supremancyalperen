"""Kıyı eyaletleri arasındaki deniz yollarını çıkarır: su ızgarasında en kısa yol, sonra düz parçalara indirgeme.
Kullanım: python3 sea.py <europe.json> <çıktı sea.json> [önizleme.png|-] [dunya]"""
import sys, json, math, heapq
from multiprocessing import Pool
S = .1            # ızgara adımı; 1 birim = 100 km
WORLD = sys.argv[4:] == ["dunya"]
FAR = 2800 if WORLD else 2500   # km, bundan uzun yol tutulmaz (dünyada Atlas Okyanusu geçilebilsin)
J = json.load(open(sys.argv[1])); P = J["provinces"]
name = {p["name"]: i for i, p in enumerate(P)}
xs = [v for p in P for v in p["verts"][0::2]]; ys = [v for p in P for v in p["verts"][1::2]]
X0, Y0 = min(xs)-3, min(ys)-1.5; W = int((max(xs)+3-X0)/S)+1; H = int((max(ys)+3-Y0)/S)+1
land = [-1]*(W*H)  # -1 su, -2 oyun dışı kara, 0.. eyalet
def raster(V, T, mark):
    for t in range(0, len(T), 3):
        (ax, ay), (bx, by), (cx, cy) = [(V[2*k], V[2*k+1]) for k in T[t:t+3]]
        d = (bx-ax)*(cy-ay)-(cx-ax)*(by-ay)
        if abs(d) < 1e-12: continue
        for gy in range(max(0, int((min(ay, by, cy)-Y0)/S)), min(H-1, int((max(ay, by, cy)-Y0)/S)+1)+1):
            y = Y0+gy*S
            for gx in range(max(0, int((min(ax, bx, cx)-X0)/S)), min(W-1, int((max(ax, bx, cx)-X0)/S)+1)+1):
                x = X0+gx*S; u = ((x-ax)*(cy-ay)-(cx-ax)*(y-ay))/d; v = ((bx-ax)*(y-ay)-(x-ax)*(by-ay))/d
                if u >= -1e-9 and v >= -1e-9 and u+v <= 1+1e-9: land[gy*W+gx] = mark
raster(J["backVerts"], J["backTris"], -2)
for i, p in enumerate(P): raster(p["verts"], p["tris"], i)
# Dar boğazlar ızgaraya sığmaz, elle açılır (boylam, enlem)
R = math.radians; p1, p2, l0, f0 = R(36), R(62), R(22), R(50); tt = lambda f: math.tan(math.pi/4+f/2)
n = math.log(math.cos(p1)/math.cos(p2))/math.log(tt(p2)/tt(p1)); F = math.cos(p1)*tt(p1)**n/n; r0 = F/tt(f0)**n
def proj(lon, lat): r = 63.71*F/tt(R(lat))**n; a = n*(R(lon)-l0); return r*math.sin(a), 63.71*r0-r*math.cos(a)
STRAITS = [[(29.2, 41.4), (29.08, 41.12), (28.97, 40.95), (28.7, 40.8)], [(27.4, 40.6), (26.7, 40.42), (26.4, 40.18), (26.15, 40.0), (25.9, 39.95)],
    [(32.32, 31.5), (32.31, 30.9), (32.35, 30.3), (32.55, 29.9), (32.65, 29.5)], [(15.7, 38.4), (15.63, 38.22), (15.55, 38.0), (15.5, 37.7)],
    [(12.6, 56.3), (12.65, 56.0), (12.75, 55.7), (12.7, 55.4), (12.8, 55.1)], [(10.9, 56.1), (11.0, 55.6), (10.95, 55.3), (11.0, 54.9), (11.3, 54.5)],
    [(36.6, 44.9), (36.6, 45.2), (36.7, 45.5)], [(-6.3, 35.95), (-5.6, 35.95), (-4.8, 36.0)], [(56.0, 26.2), (56.5, 26.5), (56.9, 26.0)], [(43.1, 13.2), (43.3, 12.7), (43.6, 12.3)]]
if WORLD:
    from dunya import proj
    STRAITS = STRAITS[:2]+[STRAITS[2]+[(33.2, 28.6), (34.0, 27.6), (34.8, 26.6)], [(8.5, 57.5), (10.8, 57.9), (11.3, 56.8), (12.65, 56.0), (12.7, 55.3), (13.2, 54.9), (14.5, 55.1)], [(36.6, 44.6), (36.6, 45.2), (36.8, 45.7)],
        [(-6.8, 35.95), (-5.6, 35.95), (-4.3, 36.0)], [(55.5, 26.3), (56.5, 26.5), (57.2, 25.6)], [(42.7, 13.9), (43.3, 12.6), (44.0, 12.1)], [(0.2, 50.4), (1.4, 51.0), (2.2, 51.6)],
        [(98.5, 5.8), (100.3, 3.6), (101.8, 2.4), (103.4, 1.15), (104.5, 1.4)], [(-80.0, 9.8), (-79.9, 9.3), (-79.6, 9.0), (-79.4, 8.4)], [(104.7, -6.2), (105.8, -5.9), (106.4, -5.3)], [(139.5, 41.3), (140.6, 41.4), (141.6, 41.4)]]
forced = set()
for s in STRAITS:
    q = [proj(*c) for c in s]
    for (ax, ay), (bx, by) in zip(q, q[1:]):
        k = int(math.dist((ax, ay), (bx, by))/S*4)+1
        for j in range(k+1):
            gx = round((ax+(bx-ax)*j/k-X0)/S); gy = round((ay+(by-ay)*j/k-Y0)/S)
            if 0 <= gx < W-1 and 0 <= gy < H-1: forced.update((gy*W+gx, gy*W+gx+1, gy*W+W+gx))   # köşegen adımda kopmasın
water = [land[i] == -1 or i in forced for i in range(W*H)]
N4 = (1, -1, W, -W); N8 = [(1, 1), (-1, 1), (W, 1), (-W, 1), (W+1, 1.4142), (W-1, 1.4142), (-W+1, 1.4142), (-W-1, 1.4142)]
edge = lambda i: i % W in (0, W-1) or i//W in (0, H-1)
comp = [0]*(W*H); sizes = [0]
for s in range(W*H):
    if not water[s] or comp[s]: continue
    c = len(sizes); sizes.append(0); st = [s]; comp[s] = c
    while st:
        i = st.pop(); sizes[c] += 1
        for d in N4:
            j = i+d
            if 0 <= j < W*H and abs(j % W-i % W) < 2 and water[j] and not comp[j]: comp[j] = c; st.append(j)
near = [1.0]*(W*H)   # kıyıya sürtünmesin
for i in range(W*H):
    if water[i] and not edge(i) and any(not water[i+d] for d, _ in N8) and i not in forced: near[i] = 1.6
pos = lambda i: (X0+i % W*S, Y0+i//W*S)
# Her eyaletin limanı: kendi kıyısındaki, şehre en yakın su hücresi
port = {}
cand = {}
for i in range(W*H):
    if not water[i] or edge(i) or i in forced: continue
    for d, _ in N8:
        o = land[i+d]
        if o >= 0 and not water[i+d]: cand.setdefault(o, set()).add(i)
big = max(range(1, len(sizes)), key=lambda c: sizes[c]); caspian = comp[min((i for i in range(W*H) if water[i]), key=lambda i: math.dist(pos(i), proj(50.5, 41.5)))]
for o, cs in cand.items():
    if not P[o]["coast"]: continue
    c = (P[o]["x"], P[o]["y"])
    for want in (big, caspian):
        g = [i for i in cs if comp[i] == want]
        if g: port[o] = min(g, key=lambda i: math.dist(pos(i), c)); break
def straight(a, b):
    (ax, ay), (bx, by) = divmod(a, W)[::-1], divmod(b, W)[::-1]; k = max(abs(ax-bx), abs(ay-by))*3+1
    return all(water[round(ay+(by-ay)*j/k)*W+round(ax+(bx-ax)*j/k)] for j in range(k+1))
ports = sorted(port); at = {}
for o in ports: at.setdefault(port[o], []).append(o)
def lanes(a):
    s = port[a]; D = {s: 0}; prev = {}; q = [(0, s)]; done = set(); out = []; lim = FAR/100/S*1.3
    while q:
        d, i = heapq.heappop(q)
        if i in done: continue
        if d > lim: break
        done.add(i)
        for b in at.get(i, ()):
            if b <= a or b in P[a]["neighbors"]: continue
            path = [i]
            while path[-1] != s: path.append(prev[path[-1]])
            path.reverse(); keep = [path[0]]; k = 0
            while k < len(path)-1:
                j = len(path)-1; step = j-k
                while j > k+1 and not straight(path[k], path[j]): step = max(1, step*3//4); j = k+step
                k = j; keep.append(path[k])
            pts = [(P[a]["x"], P[a]["y"])]+[pos(x) for x in keep]+[(P[b]["x"], P[b]["y"])]
            if sum(math.dist(u, v) for u, v in zip(pts, pts[1:]))*100 <= FAR: out.append(dict(a=a, b=b, p=[round(v, 2) for q_ in pts for v in q_]))
        if edge(i): continue
        for dlt, w in N8:
            j = i+dlt
            if not water[j] or (w > 1 and not (water[i+(1 if dlt in (W+1, -W+1) else -1)] or water[i+(W if dlt > 0 else -W)])): continue
            nd = d+w*near[j]
            if nd < D.get(j, 1e18): D[j] = nd; prev[j] = i; heapq.heappush(q, (nd, j))
    return out
if __name__ == "__main__":
    with Pool(8) as pool: L = [l for r in pool.map(lanes, ports, chunksize=2) for l in r]
    json.dump(dict(lanes=L), open(sys.argv[2], "w"), separators=(",", ":"))
    deg = {o: 0 for o in ports}
    for l in L: deg[l["a"]] += 1; deg[l["b"]] += 1
    print("ızgara", W, H, "liman", len(ports), "yol", len(L), "nokta", sum(len(l["p"])//2 for l in L))
    print("limansız kıyı:", [p["name"] for i, p in enumerate(P) if p["coast"] and i not in port]); print("Hazar:", [P[o]["name"] for o in ports if comp[port[o]] == caspian]); print("en az:", sorted((deg[o], P[o]["name"]) for o in ports)[:12])
    km = {(l["a"], l["b"]): sum(math.dist(l["p"][k:k+2], l["p"][k+2:k+4]) for k in range(0, len(l["p"])-2, 2))*100 for l in L}
    for a, b in (("Londra", "Paris"), ("İstanbul", "Atina"), ("İzmir", "Kahire"), ("Londra", "İstanbul"), ("Samsun", "Odessa"), ("Kahire", "Cidde")):
        if a in name and b in name: i, j = sorted((name[a], name[b])); print(a, b, round(km.get((i, j), -1)))
    if len(sys.argv) > 3 and sys.argv[3] != "-":
        from PIL import Image, ImageDraw
        im = Image.new("RGB", (W, H)); im.putdata([(24, 48, 70) if water[i] else (70, 74, 70) if land[i] == -2 else (110+land[i]*37 % 60, 110+land[i]*53 % 50, 90) for i in range(W*H)]); im = im.resize((W*2, H*2)); dr = ImageDraw.Draw(im)
        for l in L:
            if km[(l["a"], l["b"])] < 900: dr.line([((x-X0)/S*2, (y-Y0)/S*2) for x, y in zip(l["p"][0::2], l["p"][1::2])], fill=(230, 180, 70))
        im.transpose(Image.FLIP_TOP_BOTTOM).save(sys.argv[3])
