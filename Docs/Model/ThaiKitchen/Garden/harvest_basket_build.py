# Thai harvest basket (ตะกร้าไม้ไผ่สานลายสอง ขอบหวาย หูหิ้ว + ผ้าขาวม้าพาดขอบ)
# Given by Aunt Saeng after the player accepts the mission; one grabbable piece.
#   SM_TK_HarvestBasket       pivot = centre of the bottom · ~35 cm across, 20 cm deep, handle top 42 cm
#   SOCKET_TK_HarvestBasket_Grip   empty at the top of the handle (hand attach point)
# Collection COL_TK_HarvestBasket (own) linked into scene KitchenHut for preview. Re-runnable.
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix

ROOT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/ThaiKitchen/Garden'
TEX = ROOT + '/Textures'; os.makedirs(TEX, exist_ok=True)
rng = np.random.default_rng(21)

COL = bpy.data.collections.get('COL_TK_HarvestBasket') or bpy.data.collections.new('COL_TK_HarvestBasket')
KH = bpy.data.scenes['KitchenHut']
if COL.name not in KH.collection.children: KH.collection.children.link(COL)
for o in list(COL.objects):
    me = o.data; bpy.data.objects.remove(o, do_unlink=True)
    if me is not None and me.users == 0: bpy.data.meshes.remove(me)

# ------------------------------------------------------------------ textures
def save_img(name, arr, noncolor=False):
    h, w = arr.shape[:2]
    img = bpy.data.images.get(name)
    if img is None or img.size[0] != w:
        if img: bpy.data.images.remove(img)
        img = bpy.data.images.new(name, w, h, alpha=False)
    rgba = np.concatenate([arr, np.ones((h, w, 1))], 2) if arr.shape[2] == 3 else arr
    img.pixels.foreach_set(rgba.astype(np.float32).ravel())
    img.filepath_raw = '%s/%s.png' % (TEX, name); img.file_format = 'PNG'; img.save()
    if noncolor: img.colorspace_settings.name = 'Non-Color'
    return img

# bamboo twill weave (ลายสอง), 16 strips per tile, smoked strip every 8th weft -> dark bands
S = 512; P = 32
y, x = np.mgrid[0:S, 0:S]
i, j = x // P, y // P; fx, fy = (x % P) / P, (y % P) / P
gap = 0.10
prof = lambda f: np.sin(np.pi * np.clip((f - gap / 2) / (1 - gap), 0, 1))
pw, pf = prof(fx), prof(fy)
warp_top = ((i + j) % 4) < 2
# strips dip where they pass under the crossing strip
bend_w = 0.85 + 0.15 * np.cos(np.pi * (fy * 2 - 1))
bend_f = 0.85 + 0.15 * np.cos(np.pi * (fx * 2 - 1))
H = np.where(warp_top, np.where(pw > 0.05, (0.55 + 0.45 * pw) * bend_w, 0.3 * pf),
                       np.where(pf > 0.05, (0.55 + 0.45 * pf) * bend_f, 0.3 * pw))
show_warp = np.where(warp_top, pw > 0.05, ~(pf > 0.05) & (pw > 0.05))
tone_w = 0.88 + 0.2 * rng.random(16); tone_f = 0.88 + 0.2 * rng.random(16)
fib_w = 0.9 + 0.1 * rng.random(S); fib_f = 0.9 + 0.1 * rng.random(S)
bamboo = np.array([0.80, 0.60, 0.33]); smoked = np.array([0.36, 0.22, 0.12])
col_w = bamboo[None, None] * (tone_w[i] * fib_w[x])[..., None]
dark_f = (j % 8 == 0)[..., None]
col_f = np.where(dark_f, smoked[None, None], bamboo[None, None]) * (tone_f[j] * fib_f[y])[..., None]
col = np.where(show_warp[..., None], col_w, col_f) * (0.55 + 0.45 * H)[..., None]
col = np.where((H < 0.04)[..., None], [0.12, 0.08, 0.04], col)
IMG_WEAVE = save_img('T_TK_Basket_Weave_BC', np.clip(col, 0, 1))
k = 3.0
dx = (np.roll(H, -1, 1) - np.roll(H, 1, 1)) * k; dy = (np.roll(H, -1, 0) - np.roll(H, 1, 0)) * k
nrm = np.dstack([-dx, -dy, np.ones_like(H)]); nrm /= np.linalg.norm(nrm, axis=2, keepdims=True)
IMG_WEAVE_N = save_img('T_TK_Basket_Weave_N', nrm * 0.5 + 0.5, noncolor=True)

# rattan wrap (หวายพัน): diagonal bands, tiles in u and v
S2 = 256; y2, x2 = np.mgrid[0:S2, 0:S2] / S2
band = (x2 * 1 + y2 * 8) % 1
shade = 0.75 + 0.25 * np.sin(np.pi * band) - 0.35 * (band < 0.06)
rat = np.array([0.55, 0.36, 0.18])[None, None] * shade[..., None] * (0.95 + 0.1 * rng.random((S2, 1, 1)))
IMG_RATTAN = save_img('T_TK_Basket_Rattan_BC', np.clip(rat, 0, 1))

# pha khao ma (ผ้าขาวม้า) plaid, 4 repeats per tile
seq = [((0.78, 0.12, 0.12), 20), ((0.95, 0.93, 0.85), 3), ((0.10, 0.45, 0.28), 14), ((0.95, 0.93, 0.85), 3),
       ((0.14, 0.22, 0.58), 18), ((0.95, 0.78, 0.20), 6)]
line = np.concatenate([np.tile(c, (n, 1)) for c, n in seq])            # 64 x 3
line = np.tile(line, (4, 1))                                            # 256
yy, xx = np.mgrid[0:256, 0:256]
twill = ((xx + yy) % 4 < 2)[..., None]
cloth = np.where(twill, line[xx], line[yy]) * 0.7 + (line[xx] + line[yy]) / 2 * 0.3
cloth *= (0.92 + 0.08 * ((xx + yy) % 2))[..., None]
IMG_CLOTH = save_img('T_TK_Basket_Cloth_BC', np.clip(cloth, 0, 1))

def make_mat(name, img, rough, normal=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); b.inputs['Roughness'].default_value = rough
    if normal:
        tn = nt.nodes.new('ShaderNodeTexImage'); tn.image = normal
        nm = nt.nodes.new('ShaderNodeNormalMap'); nm.inputs['Strength'].default_value = 1.0
        nt.links.new(tn.outputs['Color'], nm.inputs['Color']); nt.links.new(nm.outputs['Normal'], b.inputs['Normal'])
    nt.links.new(b.outputs[0], out.inputs[0])
    m.use_backface_culling = False
    return m
MAT_WEAVE = make_mat('MAT_TK_Basket_Weave', IMG_WEAVE, 0.6, IMG_WEAVE_N)
MAT_RATTAN = make_mat('MAT_TK_Basket_Rattan', IMG_RATTAN, 0.4)
MAT_CLOTH = make_mat('MAT_TK_Basket_Cloth', IMG_CLOTH, 0.85)

# ------------------------------------------------------------------ geometry
bm = bmesh.new(); UV = bm.loops.layers.uv.new('UVMap')
def face(vs, uvs, mi):
    f = bm.faces.new(vs); f.material_index = mi
    for l, u in zip(f.loops, uvs): l[UV].uv = u
    return f

SEG = 32; TILE = 0.19                                          # one texture tile = 19 cm of weave
def lathe(prof, U, mi, flip=False):
    s = [0.0]
    for a, b in zip(prof, prof[1:]): s.append(s[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
    g = [[bm.verts.new((r * math.cos(2 * math.pi * k / SEG), r * math.sin(2 * math.pi * k / SEG), z)) for k in range(SEG)] for r, z in prof]
    for a in range(len(prof) - 1):
        for k in range(SEG):
            k2 = (k + 1) % SEG
            vs = [g[a][k], g[a][k2], g[a + 1][k2], g[a + 1][k]]
            uvs = [(U * k / SEG, s[a] / TILE), (U * (k + 1) / SEG, s[a] / TILE), (U * (k + 1) / SEG, s[a + 1] / TILE), (U * k / SEG, s[a + 1] / TILE)]
            if flip: vs, uvs = vs[::-1], uvs[::-1]
            face(vs, uvs, mi)
    return g
def disk(r, z, mi, up):
    c = bm.verts.new((0, 0, z)); ring = [bm.verts.new((r * math.cos(2 * math.pi * k / SEG), r * math.sin(2 * math.pi * k / SEG), z)) for k in range(SEG)]
    for k in range(SEG):
        k2 = (k + 1) % SEG; a = ring[k].co; b = ring[k2].co
        if up: face([c, ring[k], ring[k2]], [(0, 0), (a.x / TILE, a.y / TILE), (b.x / TILE, b.y / TILE)], mi)
        else:  face([c, ring[k2], ring[k]], [(0, 0), (b.x / TILE, b.y / TILE), (a.x / TILE, a.y / TILE)], mi)

outer = [(0.105, 0.0), (0.125, 0.02), (0.140, 0.06), (0.155, 0.11), (0.165, 0.16), (0.172, 0.20)]
inner = [(r - 0.006, max(z, 0.012)) for r, z in outer]; inner[0] = (0.094, 0.012)
lathe(outer, 5, 0); lathe(inner, 5, 0, flip=True)
disk(0.105, 0.0, 0, up=False); disk(0.094, 0.012, 0, up=True)

# rattan rim
RM, RN, R0, r0, Z0 = 32, 6, 0.169, 0.011, 0.200
rim = [[None] * RN for _ in range(RM)]
for a in range(RM):
    ang = 2 * math.pi * a / RM; rad = Vector((math.cos(ang), math.sin(ang), 0))
    for b in range(RN):
        bb = 2 * math.pi * b / RN
        rim[a][b] = bm.verts.new(Vector((0, 0, Z0)) + rad * R0 + (rad * math.cos(bb) + Vector((0, 0, 1)) * math.sin(bb)) * r0)
for a in range(RM):
    for b in range(RN):
        a2, b2 = (a + 1) % RM, (b + 1) % RN
        face([rim[a][b], rim[a2][b], rim[a2][b2], rim[a][b2]],
             [(a / RM * 24, b / RN), ((a + 1) / RM * 24, b / RN), ((a + 1) / RM * 24, (b + 1) / RN), (a / RM * 24, (b + 1) / RN)], 1)

# bamboo feet slats (ตีนตะกร้า) crossing under the bottom
def box(c, size, mi, rotz=0):
    g = bmesh.ops.create_cube(bm, size=1.0)
    M = Matrix.Translation(c) @ Matrix.Rotation(rotz, 4, 'Z') @ Matrix.Diagonal((*size, 1))
    bmesh.ops.transform(bm, matrix=M, verts=g['verts'])
    for f in {f for v in g['verts'] for f in v.link_faces}:
        f.material_index = mi
        for l in f.loops: l[UV].uv = (l.vert.co.x * 4 + l.vert.co.z * 4, l.vert.co.y * 4 + l.vert.co.z * 4)
box(Vector((0, 0, -0.004)), (0.22, 0.022, 0.008), 1); box(Vector((0, 0, -0.004)), (0.22, 0.022, 0.008), 1, math.pi / 2)
for v in bm.verts: v.co.z += 0.008                               # sit the feet on z = 0

# handle: flat rattan-wrapped bamboo strip, ends tucked outside the wall
path = [Vector((-0.176, 0, 0.11 + 0.008)), Vector((-0.178, 0, 0.17 + 0.008))]
for t in np.linspace(0, math.pi, 17):
    path.append(Vector((-0.178 * math.cos(t), 0, 0.208 + 0.008 + 0.215 * math.sin(t))))
path += [Vector((0.178, 0, 0.17 + 0.008)), Vector((0.176, 0, 0.11 + 0.008))]
W, T = 0.026, 0.010; hv = []; L = 0.0
for n, p in enumerate(path):
    d = (path[min(n + 1, len(path) - 1)] - path[max(n - 1, 0)]).normalized()
    nn = d.cross(Vector((0, 1, 0))).normalized()
    if n: L += (p - path[n - 1]).length
    hv.append(([bm.verts.new(p + nn * sa * T / 2 + Vector((0, 1, 0)) * sb * W / 2) for sa, sb in ((1, -1), (1, 1), (-1, 1), (-1, -1))], L))
hf = []
for n in range(len(hv) - 1):
    (a, la), (b, lb) = hv[n], hv[n + 1]
    for c in range(4):
        c2 = (c + 1) % 4
        hf.append(face([a[c], a[c2], b[c2], b[c]], [(c / 4, la * 10), ((c + 1) / 4, la * 10), ((c + 1) / 4, lb * 10), (c / 4, lb * 10)], 1))
for ring, _ in (hv[0], hv[-1]): hf.append(face(ring, [(0, 0), (1, 0), (1, 1), (0, 1)], 1))
bmesh.ops.recalc_face_normals(bm, faces=hf)

# pha khao ma draped over the rim (two-sided)
drape = [(0.140, 0.10), (0.150, 0.15), (0.157, 0.19), (0.169, 0.217), (0.183, 0.205), (0.174, 0.16), (0.163, 0.11), (0.152, 0.07)]
NS, A0, SPAN = 12, math.radians(55), math.radians(70)
ds = [0.0]
for a, b in zip(drape, drape[1:]): ds.append(ds[-1] + math.hypot(b[0] - a[0], b[1] - a[1]))
for side in (0, 1):
    grid = []
    for s in range(NS + 1):
        u = s / NS; ang = A0 + SPAN * u; rad = Vector((math.cos(ang), math.sin(ang), 0)); row = []
        for m, (r, z) in enumerate(drape):
            w = abs(m - 3) / 4                                    # folds grow towards the hanging ends
            rr = r + 0.007 * w * math.sin(u * math.pi * 5) + (0.0012 if side else 0)
            zz = z + (0.012 * math.sin(u * 7.0 + m) * w if m in (0, len(drape) - 1) else 0)
            row.append(bm.verts.new(rad * rr + Vector((0, 0, zz + 0.008))))
        grid.append(row)
    for s in range(NS):
        for m in range(len(drape) - 1):
            vs = [grid[s][m], grid[s + 1][m], grid[s + 1][m + 1], grid[s][m + 1]]
            uvs = [(s / NS, ds[m] / 0.2), ((s + 1) / NS, ds[m] / 0.2), ((s + 1) / NS, ds[m + 1] / 0.2), (s / NS, ds[m + 1] / 0.2)]
            if side: vs, uvs = vs[::-1], uvs[::-1]
            face(vs, uvs, 2)

me = bpy.data.meshes.get('SM_TK_HarvestBasket') or bpy.data.meshes.new('SM_TK_HarvestBasket')
me.clear_geometry(); me.materials.clear()
bm.to_mesh(me); bm.free()
for m in (MAT_WEAVE, MAT_RATTAN, MAT_CLOTH): me.materials.append(m)
for p in me.polygons: p.use_smooth = p.material_index != 0 or True
ob = bpy.data.objects.new('SM_TK_HarvestBasket', me); COL.objects.link(ob)
ob['tk_grab'] = 'grab'; ob['tk_kind'] = 'basket'; ob['tk_note'] = 'given by Aunt Saeng after accepting the mission'
grip = bpy.data.objects.new('SOCKET_TK_HarvestBasket_Grip', None); COL.objects.link(grip)
grip.parent = ob; grip.location = (0, 0, 0.208 + 0.008 + 0.215); grip.empty_display_size = 0.03
print('tris', sum(len(p.vertices) - 2 for p in me.polygons))
