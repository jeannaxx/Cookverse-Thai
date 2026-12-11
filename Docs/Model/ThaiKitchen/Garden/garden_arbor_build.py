# ซุ้มบวบ-แตงกวา (walk-under vine arbor) over the garden path between the two bed columns.
# Hanging vegetables at chest height = the easiest things to pick in VR.
# Builds into COL_TK_Garden (shared by KitchenHut + ThaiKitchenHouse). Re-runnable: removes only its own objects.
#   SM_TK_Garden_Arbor        bamboo frame + vines + leaves + flowers + non-pickable fruit (static)
#   SM_TK_Pick_Luffa_01..05   บวบเหลี่ยม  (~32 cm)   tk_grab=grab, ingredientId=luffa
#   SM_TK_Pick_Cucumber_01..06 แตงกวา     (~13 cm)   tk_grab=grab, ingredientId=cucumber
import bpy, bmesh, math, random, os
import numpy as np
from mathutils import Vector, Matrix

ROOT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/ThaiKitchen/Garden'
TEX = ROOT + '/Textures'
os.makedirs(TEX, exist_ok=True)
rng = random.Random(7)
G = bpy.data.collections['COL_TK_Garden']

# ---------------------------------------------------------------- clean own objects
for o in list(G.objects):
    if o.name.startswith(('SM_TK_Garden_Arbor', 'SM_TK_Pick_Luffa', 'SM_TK_Pick_Cucumber')):
        bpy.data.objects.remove(o, do_unlink=True)

# ---------------------------------------------------------------- textures (numpy -> PNG)
def save_img(name, arr):
    h, w = arr.shape[:2]
    img = bpy.data.images.get(name) or bpy.data.images.new(name, w, h, alpha=True)
    if tuple(img.size) != (w, h): img.scale(w, h)
    img.pixels.foreach_set(arr.astype(np.float32).ravel())
    img.filepath_raw = TEX + '/' + name + '.png'; img.file_format = 'PNG'; img.save()
    return img

def leaf_atlas(N=512):
    """left half: lobed cucurbit leaf (alpha cut), right half: 5-petal yellow flower"""
    a = np.zeros((N, N, 4))
    yy, xx = np.mgrid[0:N, 0:N] / N
    # leaf in u 0..0.5 : centred (0.25, 0.45)
    u = (xx - 0.25) / 0.25; v = (yy - 0.47) / 0.47
    r = np.hypot(u, v); th = np.arctan2(v, u)
    edge = 0.78 + 0.13 * np.cos(5 * (th - math.pi / 2)) + 0.03 * np.cos(17 * th)
    leaf = (r < edge) & (xx < 0.5) & ~((v < -0.55) & (np.abs(u) < 0.18))     # notch at the stem
    vein = np.zeros_like(r)
    for k in range(5):
        ang = math.pi / 2 + (k - 2) * 0.62
        d = np.abs(np.sin(th - ang)) * r
        vein = np.maximum(vein, np.clip(1 - d / 0.035, 0, 1) * (np.cos(th - ang) > 0))
    noise = np.random.default_rng(3).random((N, N)) * 0.06
    base = np.stack([0.16 + noise, 0.36 + noise * 1.5 - r * 0.08, 0.07 + noise * 0.5], -1)
    col = base * (1 - vein[..., None] * 0.45) + np.array([0.48, 0.62, 0.30]) * vein[..., None] * 0.45
    a[..., :3] = np.where(leaf[..., None], col, a[..., :3]); a[..., 3] = leaf
    # flower in u 0.5..1 : centred (0.75, 0.5)
    u = (xx - 0.75) / 0.22; v = (yy - 0.5) / 0.44
    r = np.hypot(u, v); th = np.arctan2(v, u)
    petal = (r < 0.55 + 0.4 * np.abs(np.cos(2.5 * th))) & (xx >= 0.5)
    fc = np.stack([0.95 - r * 0.1, 0.80 - r * 0.15, 0.12 + 0 * r], -1)
    fc = np.where((r < 0.2)[..., None], np.array([0.85, 0.55, 0.05]), fc)
    a[..., :3] = np.where(petal[..., None], fc, a[..., :3]); a[..., 3] = np.where(petal, 1, a[..., 3])
    return a

def stripe_tex(w, h, dark, light, n_ridge, mottle, seed):
    """u wraps around the fruit (n_ridge pale stripes), v runs along it"""
    rr = np.random.default_rng(seed)
    yy, xx = np.mgrid[0:h, 0:w]
    u = xx / w; v = yy / h
    s = 0.5 + 0.5 * np.cos(u * n_ridge * 2 * math.pi)
    s = s ** 6
    m = rr.random((h // 8 + 1, w // 8 + 1)); m = np.kron(m, np.ones((8, 8)))[:h, :w]
    t = np.clip(s * 0.8 + m * mottle, 0, 1)
    ends = np.clip(1 - np.minimum(v, 1 - v) / 0.12, 0, 1)        # darker tips
    col = np.array(dark) * (1 - t[..., None]) + np.array(light) * t[..., None]
    col = col * (1 - 0.35 * ends[..., None])
    return np.dstack([col, np.ones((h, w))])

def tex_mat(name, img, rough=0.55, alpha=False):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
    nt.links.new(t.outputs['Color'], b.inputs['Base Color'])
    if alpha:
        nt.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
        try: m.surface_render_method = 'DITHERED'
        except Exception: pass
        m.use_backface_culling = False
    b.inputs['Roughness'].default_value = rough
    nt.links.new(b.outputs[0], out.inputs[0])
    m.diffuse_color = (*img.pixels[0:3], 1) if not alpha else (0.2, 0.4, 0.1, 1)
    return m

LEAF = tex_mat('MAT_TK_Garden_VineLeaf', save_img('T_TK_Garden_VineLeaf_BC', leaf_atlas()), 0.6, alpha=True)
LUFFA = tex_mat('MAT_TK_Garden_Luffa', save_img('T_TK_Garden_Luffa_BC',
                stripe_tex(256, 512, (0.10, 0.24, 0.07), (0.42, 0.55, 0.26), 10, 0.25, 1)), 0.5)
CUKE = tex_mat('MAT_TK_Garden_Cucumber', save_img('T_TK_Garden_Cucumber_BC',
               stripe_tex(256, 256, (0.30, 0.52, 0.18), (0.80, 0.86, 0.60), 6, 0.55, 2)), 0.45)
BAMBOO = bpy.data.materials['MAT_TK_BambooTube']
STEM = bpy.data.materials.get('MAT_TK_V_Stem') or bpy.data.materials['MAT_TK_GardenAtlas']

# ---------------------------------------------------------------- geometry helpers
def tube(bm, uvl, a, b, r0, r1, seg=6, mi=0):
    a, b = Vector(a), Vector(b); d = (b - a).normalized()
    side = d.cross(Vector((0, 0, 1))) if abs(d.z) < 0.95 else Vector((1, 0, 0))
    side.normalize(); up = d.cross(side)
    rings = []
    for t, r in ((0, r0), (1, r1)):
        c = a + (b - a) * t
        rings.append([bm.verts.new(c + (side * math.cos(k * 2 * math.pi / seg) + up * math.sin(k * 2 * math.pi / seg)) * r) for k in range(seg)])
    L = (b - a).length
    for k in range(seg):
        k2 = (k + 1) % seg
        f = bm.faces.new([rings[0][k], rings[0][k2], rings[1][k2], rings[1][k]]); f.material_index = mi
        for lp, uv in zip(f.loops, ((k / seg, 0), ((k + 1) / seg, 0), ((k + 1) / seg, L * 2), (k / seg, L * 2))):
            lp[uvl].uv = uv

def card(bm, uvl, c, normal, up, size, tile, mi, bend=0.25):
    """2-quad leaf card, folded along its midrib"""
    n = Vector(normal).normalized(); u = Vector(up).normalized()
    s = n.cross(u).normalized(); u = s.cross(n).normalized()
    h = size / 2
    mid0 = c - u * h; mid1 = c + u * h
    l0 = c - s * h - u * h + n * size * bend * 0.5; l1 = c - s * h + u * h + n * size * bend * 0.5
    r0 = c + s * h - u * h + n * size * bend * 0.5; r1 = c + s * h + u * h + n * size * bend * 0.5
    U0, U1, V0, V1 = tile; Um = (U0 + U1) / 2
    vs = [bm.verts.new(p) for p in (l0, mid0, mid1, l1, r0, r1)]
    f1 = bm.faces.new([vs[0], vs[1], vs[2], vs[3]]); f2 = bm.faces.new([vs[1], vs[4], vs[5], vs[2]])
    for f, uvs in ((f1, ((U0, V0), (Um, V0), (Um, V1), (U0, V1))), (f2, ((Um, V0), (U1, V0), (U1, V1), (Um, V1)))):
        f.material_index = mi
        for lp, uv in zip(f.loops, uvs): lp[uvl].uv = uv

def gourd(name, length, radius, ridges, seg_v, mat, profile):
    """hanging fruit along -Z from its origin (= stem end, the grab pivot)"""
    bm = bmesh.new(); uvl = bm.loops.layers.uv.new('UVMap')
    seg_u = max(8, ridges * 2)
    rows = []
    for j in range(seg_v + 1):
        t = j / seg_v
        r = radius * profile(t)
        row = []
        for k in range(seg_u):
            a = k * 2 * math.pi / seg_u
            rk = r * (1.0 if k % 2 == 0 or ridges == 0 else 0.86)
            row.append(bm.verts.new((rk * math.cos(a), rk * math.sin(a), -0.012 - length * t)))
        rows.append(row)
    for j in range(seg_v):
        for k in range(seg_u):
            k2 = (k + 1) % seg_u
            f = bm.faces.new([rows[j][k], rows[j][k2], rows[j + 1][k2], rows[j + 1][k]])
            for lp, uv in zip(f.loops, ((k / seg_u, j / seg_v), ((k + 1) / seg_u, j / seg_v), ((k + 1) / seg_u, (j + 1) / seg_v), (k / seg_u, (j + 1) / seg_v))):
                lp[uvl].uv = uv
    for row, z in ((rows[0], 0), (rows[-1], 1)):
        c = bm.verts.new((0, 0, -0.012 - length * z))
        for k in range(seg_u):
            k2 = (k + 1) % seg_u
            f = bm.faces.new([c, row[k2], row[k]] if z == 0 else [c, row[k], row[k2]])
            for lp in f.loops: lp[uvl].uv = (0.5, z)
    # stalk stub
    st = bmesh.ops.create_cone(bm, segments=5, radius1=0.004, radius2=0.003, depth=0.03)
    for v in st['verts']: v.co.z += 0.003
    for f in bm.faces:
        if all(v in st['verts'] for v in f.verts): f.material_index = 1
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    me.materials.append(mat); me.materials.append(STEM)
    for p in me.polygons: p.use_smooth = True
    return me

def luffa_profile(t):     # long, narrow neck at the stalk, fattest 2/3 down
    return max(0.05, math.sin(math.pi * min(1, t * 1.05)) ** 0.5 * (0.55 + 0.45 * t))
def cuke_profile(t):      # short, blunt both ends
    return max(0.05, math.sin(math.pi * t) ** 0.35)

LUFFA_ME = gourd('SM_TK_Pick_Luffa', 0.32, 0.028, 10, 10, LUFFA, luffa_profile)
CUKE_ME = gourd('SM_TK_Pick_Cucumber', 0.13, 0.022, 0, 6, CUKE, cuke_profile)

# ---------------------------------------------------------------- arbor frame + vines + leaves
X0, X1 = 5.95, 7.25          # posts each side of the path between the bed columns
Y0, Y1 = -12.85, -8.75
H = 2.05                     # canopy height
bm = bmesh.new(); uvl = bm.loops.layers.uv.new('UVMap')
MI_B, MI_L, MI_S, MI_LU, MI_CU = 0, 1, 2, 3, 4
ys = [Y0 + (Y1 - Y0) * i / 3 for i in range(4)]
for x in (X0, X1):
    for y in ys:
        tube(bm, uvl, (x, y, 0.0), (x, y, H + 0.05), 0.032, 0.026, 7, MI_B)
    tube(bm, uvl, (x, Y0 - 0.1, H), (x, Y1 + 0.1, H), 0.024, 0.024, 6, MI_B)           # top rails
    for z in (0.7, 1.35):
        tube(bm, uvl, (x, Y0, z), (x, Y1, z), 0.012, 0.012, 5, MI_B)                  # side rails
ny = 14
for i in range(ny + 1):
    y = Y0 + (Y1 - Y0) * i / ny
    tube(bm, uvl, (X0 - 0.12, y, H + 0.03), (X1 + 0.12, y, H + 0.03), 0.011, 0.011, 5, MI_B)   # cross slats
# vines: wiggly stems up each post and along the top
def vine(pts):
    for a, b in zip(pts, pts[1:]): tube(bm, uvl, a, b, 0.006, 0.005, 4, MI_S)
for x in (X0, X1):
    for y in ys:
        pts = [Vector((x + 0.04 * math.sin(k), y + 0.04 * math.cos(k * 1.3), k * H / 8)) for k in range(9)]
        vine(pts)
for k in range(5):
    y = Y0 + (Y1 - Y0) * (k + 0.5) / 5
    vine([Vector((X0 + (X1 - X0) * t / 6, y + 0.12 * math.sin(t * 1.7 + k), H + 0.06)) for t in range(7)])
LEAF_T = (0.0, 0.5, 0.0, 1.0); FLOW_T = (0.5, 1.0, 0.0, 1.0)
# canopy leaves (lying on top, drooping over the edges)
for _ in range(560):
    x = rng.uniform(X0 - 0.25, X1 + 0.25); y = rng.uniform(Y0 - 0.1, Y1 + 0.1)
    edge = max(0, max(X0 - x, x - X1)) / 0.25
    z = H + 0.08 + rng.uniform(-0.03, 0.06) - edge * 0.25
    n = Vector((rng.uniform(-0.4, 0.4) + (math.copysign(edge, x - 6.6) * 1.2), rng.uniform(-0.4, 0.4), 1))
    card(bm, uvl, Vector((x, y, z)), n, Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), 0.2)), rng.uniform(0.17, 0.25), LEAF_T, MI_L)
# leaves climbing the posts / sides
for x, sgn in ((X0, -1), (X1, 1)):
    for _ in range(140):
        y = rng.uniform(Y0, Y1); z = rng.uniform(0.25, H)
        near = min(abs(y - p) for p in ys)
        if near > 0.35 and rng.random() < 0.6: continue                # bunch them on the posts
        n = Vector((sgn, rng.uniform(-0.6, 0.6), rng.uniform(-0.1, 0.5)))
        card(bm, uvl, Vector((x + sgn * 0.05, y, z)), n, Vector((0, rng.uniform(-0.3, 0.3), 1)), rng.uniform(0.12, 0.19), LEAF_T, MI_L, 0.2)
# hanging leaves under the canopy (so the fruit hangs among foliage)
for _ in range(60):
    x = rng.uniform(X0 + 0.1, X1 - 0.1); y = rng.uniform(Y0, Y1)
    card(bm, uvl, Vector((x, y, H - rng.uniform(0.05, 0.25))), Vector((rng.uniform(-1, 1), rng.uniform(-1, 1), -0.6)),
         Vector((0, 0, 1)), rng.uniform(0.13, 0.18), LEAF_T, MI_L, 0.2)
# yellow flowers
for _ in range(40):
    x = rng.uniform(X0 - 0.2, X1 + 0.2); y = rng.uniform(Y0, Y1)
    card(bm, uvl, Vector((x, y, H + 0.12)), Vector((rng.uniform(-0.3, 0.3), rng.uniform(-0.3, 0.3), 1)),
         Vector((0, 1, 0)), 0.06, FLOW_T, MI_L, 0.0)

# fruit spots under the canopy: (x, y, kind); first ones pickable, rest baked into the arbor as decor
spots = []
for i in range(16):
    y = Y0 + 0.25 + (Y1 - Y0 - 0.5) * i / 15
    x = X0 + 0.22 if i % 2 == 0 else X1 - 0.22
    spots.append((x + rng.uniform(-0.06, 0.06), y, 'Luffa' if i % 3 != 1 else 'Cucumber'))
for i in range(10):
    y = Y0 + 0.4 + (Y1 - Y0 - 0.8) * i / 9
    spots.append((6.6 + rng.uniform(-0.15, 0.15), y, 'Cucumber' if i % 2 else 'Luffa'))
pick_count = {'Luffa': 0, 'Cucumber': 0}; WANT = {'Luffa': 5, 'Cucumber': 6}
picks = []
for (x, y, kind) in spots:
    me = LUFFA_ME if kind == 'Luffa' else CUKE_ME
    drop = rng.uniform(0.05, 0.30) if kind == 'Luffa' else rng.uniform(0.25, 0.55)   # stalk length below the slats
    top = Vector((x, y, H - drop))
    vine([Vector((x, y, H + 0.02)), top])                                              # hanging stalk
    rot = Matrix.Rotation(rng.uniform(0, 6.28), 4, 'Z') @ Matrix.Rotation(math.radians(rng.uniform(-8, 8)), 4, 'X')
    if pick_count[kind] < WANT[kind] and (len(picks) % 2 == 0 or pick_count[kind] < WANT[kind] - 1):
        pick_count[kind] += 1
        o = bpy.data.objects.new('SM_TK_Pick_%s_%02d' % (kind, pick_count[kind]), me)
        o.matrix_world = Matrix.Translation(top) @ rot
        G.objects.link(o)
        o['tk_grab'] = 'grab'; o['tk_kind'] = 'ingredient'
        o['ingredientId'] = 'luffa' if kind == 'Luffa' else 'cucumber'
        o['nameTh'] = 'บวบ' if kind == 'Luffa' else 'แตงกวา'
        picks.append(o)
    else:                                                                              # decor copy baked in
        tmp = bmesh.new(); tmp.from_mesh(me)
        bmesh.ops.transform(tmp, matrix=Matrix.Translation(top) @ rot, verts=tmp.verts)
        mt = bpy.data.meshes.new('tmp'); tmp.to_mesh(mt); tmp.free()
        off = len(bm.faces); bm.from_mesh(mt); bpy.data.meshes.remove(mt)
        bm.faces.ensure_lookup_table()
        for f in bm.faces[off:]: f.material_index = (MI_LU if kind == 'Luffa' else MI_CU) if f.material_index == 0 else MI_S

me = bpy.data.meshes.new('SM_TK_Garden_Arbor'); bm.to_mesh(me); bm.free()
for m in (BAMBOO, LEAF, STEM, LUFFA, CUKE): me.materials.append(m)
arb = bpy.data.objects.new('SM_TK_Garden_Arbor', me); G.objects.link(arb)
arb['tk_kind'] = 'static'; arb['tk_grab'] = 'none'
for p in picks:
    mw = p.matrix_world.copy(); p.parent = arb; p.matrix_world = mw

tri = lambda m: sum(len(p.vertices) - 2 for p in m.polygons)
print('arbor tris', tri(me), '| luffa', tri(LUFFA_ME), 'cucumber', tri(CUKE_ME), '| picks', pick_count,
      'z', [round(p.matrix_world.translation.z, 2) for p in picks])
