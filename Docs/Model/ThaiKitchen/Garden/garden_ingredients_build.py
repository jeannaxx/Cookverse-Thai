# Garden ingredients: nicer light-weight "whole" models + prepared states (ทุบ / ตำ / หั่น)
# Scene GardenIngredients · collection COL_TK_GardenIngredients (own scene, safe to rebuild)
#   SM_TK_Ing_<Kind>_<State>   pivot = centre bottom (cut pieces as one small pile, one mesh)
# Also swaps the garden pick meshes of Lemongrass / Krapow / Galangal for the new whole models.
# Budget: every object < 600 tris, one shared 512 px atlas for leaves + cut faces.
import bpy, bmesh, math, random, os
import numpy as np
from mathutils import Vector, Matrix

ROOT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/ThaiKitchen/Garden'
TEX = ROOT + '/Textures'; os.makedirs(TEX, exist_ok=True)
R = random.Random(11)

# ------------------------------------------------------------------ scene / collection (own)
sc = bpy.data.scenes.get('GardenIngredients') or bpy.data.scenes.new('GardenIngredients')
sc.world = bpy.data.scenes['KitchenHut'].world
COL = bpy.data.collections.get('COL_TK_GardenIngredients')
if COL is None:
    COL = bpy.data.collections.new('COL_TK_GardenIngredients'); sc.collection.children.link(COL)
for o in list(COL.objects):
    me = o.data; bpy.data.objects.remove(o, do_unlink=True)
    if me and me.users == 0 and me.name.startswith('SM_TK_Ing_'): bpy.data.meshes.remove(me)

# ------------------------------------------------------------------ atlas 512: 4x4 cells (each 128 px)
N = 512; A = np.zeros((N, N, 4)); C = N // 4
rng = np.random.default_rng(5)
def cell(ix, iy):
    """returns (u0,u1,v0,v1) and local grids x,y in -1..1 for cell ix,iy (iy=0 bottom)"""
    y, x = np.mgrid[0:C, 0:C] / (C - 1) * 2 - 1
    return (ix / 4, (ix + 1) / 4, iy / 4, (iy + 1) / 4), x, y
def put(ix, iy, rgb, alpha):
    A[iy * C:(iy + 1) * C, ix * C:(ix + 1) * C, :3] = rgb
    A[iy * C:(iy + 1) * C, ix * C:(ix + 1) * C, 3] = alpha
def leaf(x, y, w, serr=0.0, tip=1.0):
    """leaf along +y: half width w*sin profile, optional serrated edge"""
    t = (y + 1) / 2
    half = w * np.sin(np.pi * np.clip(t, 0, 1)) ** 0.8 * (1 - 0.3 * t ** 3 * tip)
    half = half * (1 + serr * np.sin(t * 60))
    return (np.abs(x) < half) & (t > 0.02) & (t < 0.99), t
TILES = {}
# krapow leaf: ovate, serrated, mid green, purple-ish midrib
uv, x, y = cell(0, 3); m, t = leaf(x, y, 0.62, 0.05)
col = np.dstack([0.16 + 0.05 * t, 0.36 - 0.06 * t, 0.10 + 0 * t]) * (1 - 0.25 * np.abs(x)[..., None])
col = np.where((np.abs(x) < 0.04)[..., None], [0.32, 0.22, 0.22], col); put(0, 3, col, m); TILES['krapow'] = uv
# kaffir double leaf (two lobes) dark glossy
uv, x, y = cell(1, 3)
m1, t1 = leaf(x, (y + 0.05) * 2 + 1, 0.55); m2, t2 = leaf(x, (y - 0.5) * 2, 0.62)
m = m1 | m2; col = np.dstack([0.08 + 0 * x, 0.26 + 0.05 * (y + 1) / 2, 0.06 + 0 * x])
col = np.where((np.abs(x) < 0.035)[..., None], [0.25, 0.4, 0.15], col); put(1, 3, col, m); TILES['kaffir'] = uv
# coriander leaf: rounded, 3 lobes
uv, x, y = cell(2, 3); r = np.hypot(x, y + 0.1); th = np.arctan2(y + 0.1, x)
m = r < 0.75 + 0.18 * np.cos(3 * th) + 0.05 * np.cos(11 * th)
col = np.dstack([0.20 + 0 * x, 0.48 - 0.1 * r, 0.14 + 0 * x]); put(2, 3, col, m); TILES['coriander'] = uv
# lemongrass blade (long strip; tile used stretched)
uv, x, y = cell(3, 3); m = np.abs(x) < 0.85 * (1 - ((y + 1) / 2) ** 4)
col = np.dstack([0.42 + 0.1 * (y + 1) / 2, 0.58 + 0.06 * (y + 1) / 2, 0.30 + 0 * y]); col = np.where((np.abs(x) < 0.08)[..., None], [0.65, 0.72, 0.5], col)
put(3, 3, col, m); TILES['blade'] = uv
# lemongrass stalk skin: pale cream bottom -> green top, faint sheath lines
uv, x, y = cell(0, 2); t = (y + 1) / 2
col = np.dstack([0.86 - 0.40 * t, 0.84 - 0.22 * t, 0.66 - 0.40 * t]) * (1 - 0.06 * (np.sin(x * 40) > 0.9)[..., None])
col = np.where(((t * 7) % 1 < 0.04)[..., None], col * 0.82, col); put(0, 2, col, 1); TILES['stalk'] = uv
# lemongrass cross-section: concentric rings
uv, x, y = cell(1, 2); r = np.hypot(x, y)
col = np.dstack([0.90 - 0.2 * r, 0.88 - 0.12 * r, 0.70 - 0.25 * r]) * (1 - 0.18 * (np.sin(r * 28) > 0.6)[..., None]); col = np.where((r > 0.92)[..., None], [0.55, 0.62, 0.35], col)
put(1, 2, col, 1); TILES['lg_sec'] = uv
# galangal cross-section: cream with fibrous ring + brown rim
uv, x, y = cell(2, 2); r = np.hypot(x, y)
col = np.dstack([0.93 - 0.08 * r, 0.86 - 0.08 * r, 0.66 - 0.1 * r]) + rng.random((C, C, 1)) * 0.05
col = np.where((np.abs(r - 0.62) < 0.05)[..., None], [0.80, 0.70, 0.46], col); col = np.where((r > 0.9)[..., None], [0.62, 0.40, 0.26], col)
put(2, 2, col, 1); TILES['gal_sec'] = uv
# lime cross-section: 10 segments, white pith, green rind
uv, x, y = cell(3, 2); r = np.hypot(x, y); th = np.arctan2(y, x)
seg = np.abs(np.sin(th * 5)) < 0.06
col = np.dstack([0.78 + 0 * r, 0.86 + 0 * r, 0.50 + 0 * r]) + rng.random((C, C, 1)) * 0.06
col = np.where((seg & (r < 0.82))[..., None] | (r < 0.1)[..., None], [0.95, 0.96, 0.85], col)
col = np.where((r > 0.82)[..., None], [0.95, 0.96, 0.85], col); col = np.where((r > 0.9)[..., None], [0.22, 0.55, 0.08], col)
put(3, 2, col, 1); TILES['lime_sec'] = uv
# luffa flesh section: pale green-white with seed ring, dark ridged rind
uv, x, y = cell(0, 1); r = np.hypot(x, y); th = np.arctan2(y, x)
col = np.dstack([0.86 + 0 * r, 0.90 + 0 * r, 0.76 + 0 * r]); col = np.where((np.abs(r - 0.45) < 0.08)[..., None] & (np.sin(th * 9) > 0.3)[..., None], [0.70, 0.74, 0.55], col)
col = np.where((r > 0.88)[..., None], [0.62, 0.75, 0.45], col); put(0, 1, col, 1); TILES['luffa_sec'] = uv
# chili cut: red flesh with seeds
uv, x, y = cell(1, 1); r = np.hypot(x, y)
col = np.dstack([0.80 + 0 * r, 0.10 + 0 * r, 0.06 + 0 * r]); col = np.where((r < 0.55)[..., None], [0.95, 0.85, 0.55], col)
col = np.where((rng.random((C, C)) < 0.03)[..., None] & (r < 0.6)[..., None], [1, 0.95, 0.7], col); put(1, 1, col, 1); TILES['chili_sec'] = uv
img = bpy.data.images.get('T_TK_Ing_Atlas_BC') or bpy.data.images.new('T_TK_Ing_Atlas_BC', N, N, alpha=True)
img.pixels.foreach_set(A.astype(np.float32).ravel()); img.filepath_raw = TEX + '/T_TK_Ing_Atlas_BC.png'; img.file_format = 'PNG'; img.save()

def mat_atlas():
    m = bpy.data.materials.get('MAT_TK_Ing_Atlas') or bpy.data.materials.new('MAT_TK_Ing_Atlas')
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    o = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled'); t = nt.nodes.new('ShaderNodeTexImage')
    t.image = img; t.interpolation = 'Closest' if False else 'Linear'
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); nt.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
    b.inputs['Roughness'].default_value = 0.5; nt.links.new(b.outputs[0], o.inputs[0])
    try: m.surface_render_method = 'DITHERED'
    except Exception: pass
    m.use_backface_culling = False; m.diffuse_color = (0.3, 0.5, 0.2, 1)
    return m
ATL = mat_atlas()
M = bpy.data.materials
GAL, GALP = M['MAT_TK_Garden_Galangal'], M['MAT_TK_Garden_GalangalPink']
LIME, CHILI, CHG = M['MAT_TK_V_Lime'], M['MAT_TK_V_Chili'], M['MAT_TK_Garden_ChiliGreen']
LUFFA = M['MAT_TK_Garden_Luffa']

# ------------------------------------------------------------------ mesh builder
class MB:
    def __init__(s, mats):
        s.bm = bmesh.new(); s.uv = s.bm.loops.layers.uv.new('UVMap'); s.mats = mats
    def face(s, pts, uvs, mi):
        vs = [s.bm.verts.new(p) for p in pts]
        f = s.bm.faces.new(vs); f.material_index = mi
        for lp, u in zip(f.loops, uvs): lp[s.uv].uv = u
        return f
    def quad_strip(s, rows, tile, mi):
        """rows: list of (left,right) points along a strip; uv mapped across tile"""
        u0, u1, v0, v1 = tile; n = len(rows) - 1
        for i in range(n):
            a, b = rows[i], rows[i + 1]
            s.face([a[0], a[1], b[1], b[0]], [(u0, v0 + (v1 - v0) * i / n), (u1, v0 + (v1 - v0) * i / n),
                                             (u1, v0 + (v1 - v0) * (i + 1) / n), (u0, v0 + (v1 - v0) * (i + 1) / n)], mi)
    def card(s, c, d, side, L, W, tile, mi, fold=0.25, segs=2):
        """leaf card from base c along d (length L), width W, folded on midrib"""
        d = Vector(d).normalized(); side = Vector(side).normalized(); n = d.cross(side)
        u0, u1, v0, v1 = tile; um = (u0 + u1) / 2
        for i in range(segs):
            t0, t1 = i / segs, (i + 1) / segs
            p0 = c + d * L * t0 + n * L * 0.15 * t0 * t0; p1 = c + d * L * t1 + n * L * 0.15 * t1 * t1
            for sg, uu in ((-1, u0), (1, u1)):
                e0 = p0 + side * sg * W / 2 + n * W * fold * 0.5; e1 = p1 + side * sg * W / 2 + n * W * fold * 0.5
                q = [p0, e0, e1, p1] if sg > 0 else [e0, p0, p1, e1]
                uvq = [(um, v0 + (v1 - v0) * t0), (uu, v0 + (v1 - v0) * t0), (uu, v0 + (v1 - v0) * t1), (um, v0 + (v1 - v0) * t1)] if sg > 0 else \
                      [(uu, v0 + (v1 - v0) * t0), (um, v0 + (v1 - v0) * t0), (um, v0 + (v1 - v0) * t1), (uu, v0 + (v1 - v0) * t1)]
                s.face(q, uvq, mi)
    def tube(s, path, radii, seg, mi, tile=None, sx=1.0, cap_tile=None, cap_mi=None):
        """generalised cylinder along path points; optional elliptical squash sx; caps mapped to cap_tile"""
        rings = []
        for i, p in enumerate(path):
            d = (path[min(i + 1, len(path) - 1)] - path[max(i - 1, 0)]).normalized()
            a = Vector((1, 0, 0)) if abs(d.x) < 0.9 else Vector((0, 1, 0))
            s1 = d.cross(a).normalized(); s2 = d.cross(s1)
            rings.append([p + (s1 * math.cos(k * 2 * math.pi / seg) * sx + s2 * math.sin(k * 2 * math.pi / seg)) * radii[i] for k in range(seg)])
        u0, u1, v0, v1 = tile if tile else (0, 1, 0, 1)
        for i in range(len(rings) - 1):
            for k in range(seg):
                k2 = (k + 1) % seg
                s.face([rings[i][k], rings[i][k2], rings[i + 1][k2], rings[i + 1][k]],
                       [(u0 + (u1 - u0) * k / seg, v0 + (v1 - v0) * i / (len(rings) - 1)), (u0 + (u1 - u0) * (k + 1) / seg, v0 + (v1 - v0) * i / (len(rings) - 1)),
                        (u0 + (u1 - u0) * (k + 1) / seg, v0 + (v1 - v0) * (i + 1) / (len(rings) - 1)), (u0 + (u1 - u0) * k / seg, v0 + (v1 - v0) * (i + 1) / (len(rings) - 1))], mi)
        for ring, flip in ((rings[0], True), (rings[-1], False)):
            ct = cap_tile or (0.5, 0.5, 0.5, 0.5); cu, cv = (ct[0] + ct[1]) / 2, (ct[2] + ct[3]) / 2; hw, hh = (ct[1] - ct[0]) / 2, (ct[3] - ct[2]) / 2
            pts = ring[::-1] if flip else ring
            ks = list(range(seg))[::-1] if flip else list(range(seg))
            s.face(pts, [(cu + hw * 0.98 * math.cos(k * 2 * math.pi / seg), cv + hh * 0.98 * math.sin(k * 2 * math.pi / seg)) for k in ks],
                   cap_mi if cap_mi is not None else mi)
    def blob(s, c, r, sub, mi, tile=None, squash=(1, 1, 1), jitter=0.0):
        g = bmesh.ops.create_icosphere(s.bm, subdivisions=sub, radius=1.0)
        u0, u1, v0, v1 = tile if tile else (0, 1, 0, 1)
        for v in g['verts']:
            n = v.co.copy(); j = 1 + R.uniform(-jitter, jitter)
            v.co = c + Vector((n.x * squash[0], n.y * squash[1], n.z * squash[2])) * r * j
        for f in {f for v in g['verts'] for f in v.link_faces}:
            f.material_index = mi
            for lp in f.loops:
                n = (lp.vert.co - c).normalized(); lp[s.uv].uv = (u0 + (u1 - u0) * (0.5 + math.atan2(n.y, n.x) / 6.283), v0 + (v1 - v0) * (0.5 + n.z / 2))
    def done(s, name, pivot_bottom=True):
        bmesh.ops.remove_doubles(s.bm, verts=s.bm.verts, dist=0.00005)
        bmesh.ops.recalc_face_normals(s.bm, faces=s.bm.faces)
        if pivot_bottom:
            zs = [v.co.z for v in s.bm.verts]; xs = [v.co.x for v in s.bm.verts]; ys = [v.co.y for v in s.bm.verts]
            off = Vector(((min(xs) + max(xs)) / 2, (min(ys) + max(ys)) / 2, min(zs)))
            for v in s.bm.verts: v.co -= off
        me = bpy.data.meshes.get(name)
        if me is None: me = bpy.data.meshes.new(name)
        else: me.clear_geometry(); me.materials.clear()
        s.bm.to_mesh(me); s.bm.free()
        for m in s.mats: me.materials.append(m)
        for p in me.polygons: p.use_smooth = True
        return me

def place(me, x, y, rot=0):
    o = bpy.data.objects.new(me.name, me); COL.objects.link(o)
    o.location = (x, y, 0); o.rotation_euler = (0, 0, rot)
    o['tk_grab'] = 'grab'; o['tk_kind'] = 'ingredient'
    return o
V = Vector

# ================================================================== LEMONGRASS
def lemongrass_stalk(mb, base, L, r, blades=True, top_cut=False):
    path = [base + V((0, 0, L * t)) for t in (0, 0.15, 0.5, 0.85, 1.0)]
    radii = [r * 1.15, r * 1.1, r, r * 0.9, r * 0.82]
    mb.tube(path, radii, 8, 0, TILES['stalk'], cap_tile=TILES['lg_sec'], cap_mi=0)
    if blades:
        top = path[-1]
        for k in range(4):
            a = k * 2.2 + R.uniform(-0.3, 0.3); d = V((math.cos(a) * 0.25, math.sin(a) * 0.25, 1))
            sd = V((-math.sin(a), math.cos(a), 0))
            rows = []; Lb = R.uniform(0.38, 0.55); p = top - V((0, 0, 0.02)); dd = d.normalized()
            for i in range(5):
                t = i / 4; w = 0.012 * (1 - t * 0.85)
                rows.append((p - sd * w, p + sd * w))
                dd = (dd + V((math.cos(a), math.sin(a), -0.35)) * 0.45).normalized(); p = p + dd * Lb / 4
            mb.quad_strip(rows, TILES['blade'], 0)
mb = MB([ATL]); lemongrass_stalk(mb, V((0, 0, 0)), 0.24, 0.011)
LG_WHOLE = mb.done('SM_TK_Ing_Lemongrass_Whole')
# bruised: 2 flattened 7-8 cm pieces, split end
mb = MB([ATL])
for i, (x, rz) in enumerate(((0, 0.2), (0.03, -0.35))):
    path = [V((x, -0.04 + t * 0.08, 0.006)) for t in (0, 0.33, 0.66, 1)]
    mb.tube(path, [0.012, 0.013, 0.013, 0.012], 8, 0, TILES['stalk'], sx=1.7, cap_tile=TILES['lg_sec'])
    for v in mb.bm.verts: pass
bmesh.ops.scale(mb.bm, vec=(1, 1, 0.45), verts=mb.bm.verts)                     # squashed = bruised
for v in mb.bm.verts: v.co += V((R.uniform(-0.001, 0.001), 0, R.uniform(-0.0008, 0.0008)))
LG_BRUISED = mb.done('SM_TK_Ing_Lemongrass_Bruised')
# sliced: 8 thin rings + 2 chunks
mb = MB([ATL])
for i in range(8):
    c = V((R.uniform(-0.025, 0.025), R.uniform(-0.025, 0.025), 0.0))
    d = V((R.uniform(-0.3, 0.3), R.uniform(-0.3, 0.3), 1)).normalized()
    mb.tube([c, c + d * 0.004], [0.010, 0.010], 7, 0, TILES['stalk'], cap_tile=TILES['lg_sec'])
LG_SLICED = mb.done('SM_TK_Ing_Lemongrass_Sliced')

# ================================================================== CHILI: whole bunch (garden mesh) + pounded
mb = MB([CHILI, CHG, ATL])
for i in range(16):
    c = V((R.gauss(0, 0.012), R.gauss(0, 0.012), 0.003))
    mb.blob(c, R.uniform(0.003, 0.006), 1, 0 if R.random() < 0.75 else 1, squash=(1.3, 0.9, 0.35), jitter=0.3)
for i in range(10):                                                               # seeds / flesh bits
    c = V((R.gauss(0, 0.011), R.gauss(0, 0.011), 0.004))
    mb.blob(c, 0.0018, 0, 2, TILES['chili_sec'], squash=(1, 1, 0.5))
CHILI_POUNDED = mb.done('SM_TK_Ing_Chili_Pounded')
mb = MB([CHILI, ATL])                                                             # sliced rings too (stir-fry)
for i in range(10):
    c = V((R.uniform(-0.02, 0.02), R.uniform(-0.02, 0.02), 0)); d = V((R.uniform(-0.2, 0.2), R.uniform(-0.2, 0.2), 1)).normalized()
    mb.tube([c, c + d * 0.003], [0.0035, 0.0035], 6, 0, None, cap_tile=TILES['chili_sec'], cap_mi=1)
CHILI_SLICED = mb.done('SM_TK_Ing_Chili_Sliced')

# ================================================================== GALANGAL whole + sliced
mb = MB([GAL, GALP, ATL])
segs = [(V((0, 0, 0.018)), 0.019, (1.4, 1, 0.9)), (V((0.045, 0.008, 0.017)), 0.017, (1.5, 1, 0.9)),
        (V((0.085, -0.01, 0.016)), 0.015, (1.4, 1, 0.9)), (V((0.035, -0.03, 0.015)), 0.014, (1.3, 1, 0.9))]
for c, r, sq in segs:
    mb.blob(c, r, 2, 0, squash=sq, jitter=0.06)
for c, r, sq in segs[1:]:                                                         # pink shoot tips
    tip = c + V((sq[0] * r * 0.9, 0, r * 0.3))
    mb.tube([tip, tip + V((0.012, 0, 0.02))], [0.006, 0.002], 6, 1)
# ring marks: thin darker bands are in the material already (plain); keep geometry light
GAL_WHOLE = mb.done('SM_TK_Ing_Galangal_Whole')
mb = MB([GAL, ATL])
for i in range(6):
    c = V((-0.035 + (i % 3) * 0.036, -0.018 + (i // 3) * 0.036, 0)); d = V((0, 0, 1))
    tilt = Matrix.Rotation(math.radians(R.uniform(-6, 6)), 4, 'Y')
    mb.tube([c, c + V((0, 0, 0.004))], [0.016 * R.uniform(0.85, 1.05)] * 2, 10, 0, None, sx=1.25, cap_tile=TILES['gal_sec'], cap_mi=1)
GAL_SLICED = mb.done('SM_TK_Ing_Galangal_Sliced')

# ================================================================== LIME halves
mb = MB([LIME, ATL])
for i, x in enumerate((-0.026, 0.026)):
    g = bmesh.ops.create_uvsphere(mb.bm, u_segments=12, v_segments=6, radius=0.022)
    for v in g['verts']:
        v.co.z = max(v.co.z, 0) * 1.1                                             # half dome
        v.co += V((x, 0, 0))
    for f in {f for v in g['verts'] for f in v.link_faces}: f.material_index = 0
bmesh.ops.remove_doubles(mb.bm, verts=mb.bm.verts, dist=0.0002)
for f in list(mb.bm.faces):                                                      # flatten bottom = cut face
    if all(abs(v.co.z) < 1e-5 for v in f.verts):
        f.material_index = 1
        cx = sum(v.co.x for v in f.verts) / len(f.verts)
        u0, u1, v0, v1 = TILES['lime_sec']
        for lp in f.loops:
            lp[mb.uv].uv = (u0 + (u1 - u0) * (0.5 + (lp.vert.co.x - cx) / 0.046), v0 + (v1 - v0) * (0.5 + lp.vert.co.y / 0.046))
bmesh.ops.rotate(mb.bm, cent=V((0, 0, 0)), matrix=Matrix.Rotation(math.pi, 3, 'X'), verts=mb.bm.verts)   # cut face up
LIME_HALVES = mb.done('SM_TK_Ing_Lime_Halves')

# ================================================================== KAFFIR: torn leaves
mb = MB([ATL])
for i in range(7):
    c = V((R.uniform(-0.03, 0.03), R.uniform(-0.03, 0.03), 0.002 + i * 0.0006)); a = R.uniform(0, 6.28)
    u0, u1, v0, v1 = TILES['kaffir']; part = R.choice(((v0, (v0 + v1) / 2), ((v0 + v1) / 2, v1)))
    mb.card(c, V((math.cos(a), math.sin(a), 0.05)), V((-math.sin(a), math.cos(a), 0)), 0.035, 0.022,
            (u0, u1, part[0], part[1]), 0, fold=0.3, segs=1)
KAFFIR_TORN = mb.done('SM_TK_Ing_KaffirLeaf_Torn')

# ================================================================== KRAPOW sprig + picked leaves
mb = MB([ATL, M.get('MAT_TK_V_Stem') or ATL])
stem = [V((0, 0, 0)), V((0.003, 0, 0.05)), V((0.002, 0.003, 0.10)), V((0, 0.002, 0.135))]
mb.tube(stem, [0.0022, 0.002, 0.0017, 0.0012], 5, 1)
for i, z in enumerate((0.025, 0.045, 0.065, 0.085, 0.10, 0.115)):
    for sg in (1, -1):
        a = i * 1.57 + (0 if sg > 0 else math.pi)
        d = V((math.cos(a) * sg, math.sin(a) * sg, 0.35 + i * 0.12)); base = V((0.002, 0.001, z))
        L = 0.058 - i * 0.006
        mb.card(base, d, V((-math.sin(a), math.cos(a), 0)) * sg, L, L * 0.66, TILES['krapow'], 0, fold=0.3, segs=2)
mb.card(V((0, 0.002, 0.13)), V((0, 0, 1)), V((1, 0, 0)), 0.03, 0.01, TILES['krapow'], 0, fold=0.1, segs=1)   # tip bud
KRAPOW_WHOLE = mb.done('SM_TK_Ing_Krapow_Whole')
mb = MB([ATL])
for i in range(12):
    c = V((R.uniform(-0.035, 0.035), R.uniform(-0.035, 0.035), 0.001 + i * 0.0005)); a = R.uniform(0, 6.28); L = R.uniform(0.03, 0.042)
    mb.card(c, V((math.cos(a), math.sin(a), 0.08)), V((-math.sin(a), math.cos(a), 0)), L, L * 0.62, TILES['krapow'], 0, fold=0.2, segs=1)
KRAPOW_LEAVES = mb.done('SM_TK_Ing_Krapow_Leaves')

# ================================================================== CORIANDER chopped
mb = MB([ATL, CHG])
for i in range(22):
    c = V((R.uniform(-0.03, 0.03), R.uniform(-0.03, 0.03), 0.001 + i * 0.0003)); a = R.uniform(0, 6.28); L = R.uniform(0.01, 0.018)
    mb.card(c, V((math.cos(a), math.sin(a), 0.05)), V((-math.sin(a), math.cos(a), 0)), L, L, TILES['coriander'], 0, fold=0.1, segs=1)
for i in range(8):
    c = V((R.uniform(-0.025, 0.025), R.uniform(-0.025, 0.025), 0.0015)); a = R.uniform(0, 6.28)
    mb.tube([c, c + V((math.cos(a), math.sin(a), 0)) * 0.012], [0.0012, 0.0012], 4, 1)
CORI_CHOPPED = mb.done('SM_TK_Ing_Coriander_Chopped')

# ================================================================== LUFFA peeled chunks
mb = MB([LUFFA, ATL])
for i in range(6):
    c = V((-0.05 + (i % 3) * 0.05, -0.022 + (i // 3) * 0.045, 0.0))
    r = 0.022 * R.uniform(0.9, 1.05)
    mb.tube([c, c + V((0, 0, 0.028))], [r, r], 10, 0, (0.2, 0.4, 0.3, 0.6), cap_tile=TILES['luffa_sec'], cap_mi=1)
LUFFA_SLICED = mb.done('SM_TK_Ing_Luffa_Sliced')

# ------------------------------------------------------------------ whole models already in the garden (link their meshes)
def garden_mesh(prefix):
    o = next(o for o in bpy.data.collections['COL_TK_Garden'].all_objects if o.name.startswith(prefix))
    return o.data
rows = [
    ('Lemongrass', [LG_WHOLE, LG_BRUISED, LG_SLICED]),
    ('Chili', [garden_mesh('SM_TK_Pick_Chili_'), CHILI_POUNDED, CHILI_SLICED]),
    ('Galangal', [GAL_WHOLE, GAL_SLICED]),
    ('Lime', [garden_mesh('SM_TK_Pick_Lime_'), LIME_HALVES]),
    ('KaffirLeaf', [garden_mesh('SM_TK_Pick_KaffirLeaf_'), KAFFIR_TORN]),
    ('Krapow', [KRAPOW_WHOLE, KRAPOW_LEAVES]),
    ('Coriander', [garden_mesh('SM_TK_Pick_Coriander_'), CORI_CHOPPED]),
    ('Luffa', [garden_mesh('SM_TK_Pick_Luffa_'), LUFFA_SLICED]),
]
tri = lambda me: sum(len(p.vertices) - 2 for p in me.polygons)
report = []
for j, (kind, mes) in enumerate(rows):
    for i, me in enumerate(mes):
        state = ['Whole', None, None][0] if i == 0 else me.name.rsplit('_', 1)[1]
        name = 'SM_TK_Ing_%s_%s' % (kind, state)
        o = bpy.data.objects.new(name, me); COL.objects.link(o)
        o.location = (i * 0.25, -j * 0.22, 0)
        o['tk_grab'] = 'grab'; o['tk_kind'] = 'ingredient'; o['ingredientState'] = state.lower()
        report.append('%s %d' % (name, tri(me)))
# ------------------------------------------------------------------ swap garden picks to the nicer whole models
swap = {'SM_TK_Pick_Lemongrass_': LG_WHOLE, 'SM_TK_Pick_Krapow_': KRAPOW_WHOLE, 'SM_TK_Pick_Galangal_': GAL_WHOLE}
n = 0
for o in bpy.data.collections['COL_TK_Garden'].all_objects:
    for pre, me in swap.items():
        if o.name.startswith(pre) and o.data != me:
            old = o.data; o.data = me; n += 1
            if old.users == 0: bpy.data.meshes.remove(old)
print('\n'.join(report)); print('garden picks swapped', n)
