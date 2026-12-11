# ป้าแสง (Aunt Saeng): full rebuild of the Blender scene "AuntSaeng" (collection COL_AS)
# body (skin modifier) + head/face + hair + clothes (outfit 2: floral shirt, ผ้าถุง, apron, flip-flops)
# + rig (Unity Humanoid bone names) + weights + 6 clips + shape keys (Blink, MouthOpen, Smile) + FBX export
# Run inside Blender with the window on scene AuntSaeng. Touches only COL_AS and data named *_AS_*.
import bpy, bmesh, math, os
import numpy as np
from mathutils import Vector, Matrix

ROOT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/AuntSaeng'
TEX = os.path.join(ROOT, 'Textures')
EXPORT = globals().get('EXPORT', True)
SC = bpy.data.scenes['AuntSaeng']
COL = bpy.data.collections['COL_AS']
win = bpy.context.window
assert win.scene == SC, 'switch the window to scene AuntSaeng first'
VL = bpy.context.view_layer
r = math.radians

# ------------------------------------------------------------------ clean (own collection only)
for o in list(COL.objects):
    bpy.data.objects.remove(o, do_unlink=True)
for coll in (bpy.data.meshes, bpy.data.armatures):
    for d in list(coll):
        if d.users == 0 and (d.name.startswith(('SM_AS_', 'SK_AS_', 'ARM_AS_', 't_AS'))):
            coll.remove(d)

# ------------------------------------------------------------------ textures (sRGB bytes)
os.makedirs(TEX, exist_ok=True)
def save_img(name, arr):
    h, w, _ = arr.shape
    img = bpy.data.images.get(name) or bpy.data.images.new(name, w, h, alpha=False)
    if tuple(img.size) != (w, h): img.scale(w, h)
    rgba = np.ones((h, w, 4), np.float32); rgba[..., :3] = arr
    img.pixels.foreach_set(rgba.ravel())
    img.filepath_raw = os.path.join(TEX, name + '.png'); img.file_format = 'PNG'; img.save()
    img.source = 'FILE'; img.filepath = os.path.join(TEX, name + '.png')
    return img
def c255(*c): return np.array(c, np.float32) / 255
N = 512
yy, xx = np.mgrid[0:N, 0:N].astype(np.float32)
def wrapd(a, b): return (a - b + N / 2) % N - N / 2
rng = np.random.default_rng(3)
# shirt: soft blue, bigger white / pink flowers with leaves
a = np.zeros((N, N, 3), np.float32); a[:] = c255(98, 142, 186)
a += (rng.random((N, N, 1)) * 0.025).astype(np.float32)          # slight cotton noise
cells = 5; step = N / cells
for i in range(cells):
    for j in range(cells):
        cx = ((i + 0.5 + (0.5 if j % 2 else 0)) * step) % N; cy = (j + 0.5) * step
        petal = c255(246, 242, 232) if (i + j) % 3 else c255(232, 140, 160)
        ang0 = rng.uniform(0, 6.28)
        for k in range(3):
            la = ang0 + k * 2.1 + 0.6; lx = cx + math.cos(la) * 30; ly = cy + math.sin(la) * 30
            dx = wrapd(xx, lx); dy = wrapd(yy, ly)
            u = dx * math.cos(la) + dy * math.sin(la); v = -dx * math.sin(la) + dy * math.cos(la)
            a[(u / 17) ** 2 + (v / 7) ** 2 < 1] = c255(78, 128, 88)
        for k in range(5):
            pa = ang0 + k * 2 * math.pi / 5; px = cx + math.cos(pa) * 13; py = cy + math.sin(pa) * 13
            dx = wrapd(xx, px); dy = wrapd(yy, py)
            a[dx * dx + dy * dy < 12 ** 2] = petal
        dx = wrapd(xx, cx); dy = wrapd(yy, cy)
        a[dx * dx + dy * dy < 6 ** 2] = c255(242, 196, 70)
save_img('T_AS_Shirt_BC', np.clip(a, 0, 1))
# ผ้าถุง: brown batik bands + diamonds, red/gold hem border at v=0
b = np.zeros((N, N, 3), np.float32); b[:] = c255(74, 56, 40)
band = (yy // 32) % 2 == 0
d = np.abs((xx % 32) - 16) + np.abs((yy % 32) - 16)
b[band & (d < 9)] = c255(176, 128, 62); b[band & (d < 4)] = c255(70, 104, 80)
b[~band & (d < 5)] = c255(120, 92, 54)
b[yy < 48] = c255(132, 44, 34)
b[(yy < 48) & ((xx // 12 + yy // 12) % 2 == 0)] = c255(196, 140, 66)
b[(yy >= 44) & (yy < 48)] = c255(222, 180, 90)
save_img('T_AS_Sarong_BC', b)
# apron: cream with red gingham-ish check
c = np.zeros((N, N, 3), np.float32); c[:] = c255(240, 232, 214)
c[(xx % 48 < 6) | (yy % 48 < 6)] = c255(214, 120, 108)
c[(xx % 48 < 6) & (yy % 48 < 6)] = c255(184, 70, 62)
save_img('T_AS_Apron_BC', c)

# ------------------------------------------------------------------ materials
def mat(name, rgb, rough=0.7, img=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree
    bs = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    bs.inputs['Roughness'].default_value = rough
    for n in [n for n in nt.nodes if n.type == 'TEX_IMAGE']: nt.nodes.remove(n)
    if img:
        t = nt.nodes.new('ShaderNodeTexImage'); t.image = bpy.data.images[img]
        nt.links.new(t.outputs['Color'], bs.inputs['Base Color'])
        m.diffuse_color = (1, 1, 1, 1)
    else:
        bs.inputs['Base Color'].default_value = (*rgb, 1); m.diffuse_color = (*rgb, 1)
    return m
M = {
    'skin': mat('MAT_AS_Skin', (0.31, 0.165, 0.095), 0.6),
    'hair': mat('MAT_AS_Hair', (0.006, 0.005, 0.005), 0.42),
    'eye': mat('MAT_AS_Eye', (0.025, 0.016, 0.012), 0.55),
    'eyew': mat('MAT_AS_EyeWhite', (0.80, 0.77, 0.72), 0.3),
    'lip': mat('MAT_AS_Lip', (0.34, 0.12, 0.10), 0.5),
    'shirt': mat('MAT_AS_Shirt', None, 0.85, 'T_AS_Shirt_BC'),
    'trim': mat('MAT_AS_ShirtTrim', (0.85, 0.84, 0.80), 0.8),
    'sarong': mat('MAT_AS_Sarong', None, 0.85, 'T_AS_Sarong_BC'),
    'apron': mat('MAT_AS_Apron', None, 0.85, 'T_AS_Apron_BC'),
    'aprtrim': mat('MAT_AS_ApronTrim', (0.55, 0.12, 0.10), 0.8),
    'sandal': mat('MAT_AS_Sandal', (0.05, 0.12, 0.25), 0.6),
    'tie': mat('MAT_AS_HairTie', (0.55, 0.05, 0.06), 0.5),
    'blush': mat('MAT_AS_Blush', (0.50, 0.21, 0.18), 0.7),
}
ORDER = ['skin', 'blush', 'eyew', 'eye', 'lip', 'hair', 'tie', 'shirt', 'trim', 'sarong', 'apron', 'aprtrim', 'sandal']

# ------------------------------------------------------------------ helpers
PARTS = []          # (object, weight rule)
def new_obj(name, bm, mk, rule):
    me = bpy.data.meshes.new(name); bm.to_mesh(me); bm.free()
    o = bpy.data.objects.new(name, me); COL.objects.link(o)
    me.materials.append(M[mk])
    for p in me.polygons: p.use_smooth = True
    PARTS.append((o, rule)); return o
def ellipsoid(bm, cent, scale, seg=12, rings=8, rot=None):
    t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=seg, v_segments=rings, radius=1)
    for v in t.verts:
        p = Vector((v.co.x * scale[0], v.co.y * scale[1], v.co.z * scale[2]))
        if rot: p = rot @ p
        v.co = p + Vector(cent)
    me = bpy.data.meshes.new('t_AS'); t.to_mesh(me); t.free(); bm.from_mesh(me); bpy.data.meshes.remove(me)
def tube(bm, pts, rad, sides=6, closed=False, flat=1.0):
    """low-poly tube along points; rad may be a list; flat squashes along the 'up' side vector"""
    pts = [Vector(p) for p in pts]; n = len(pts)
    rads = rad if isinstance(rad, (list, tuple)) else [rad] * n
    rings = []
    for i, p in enumerate(pts):
        if closed: tng = (pts[(i + 1) % n] - pts[i - 1])
        else: tng = (pts[min(i + 1, n - 1)] - pts[max(i - 1, 0)])
        tng.normalize()
        up = Vector((0, 0, 1)) if abs(tng.z) < 0.9 else Vector((0, 1, 0))
        s1 = tng.cross(up).normalized(); s2 = s1.cross(tng).normalized()
        ring = []
        for k in range(sides):
            a = 2 * math.pi * k / sides
            ring.append(bm.verts.new(p + (s1 * math.cos(a) + s2 * math.sin(a) * flat) * rads[i]))
        rings.append(ring)
    segs = range(n) if closed else range(n - 1)
    for i in segs:
        r0, r1 = rings[i], rings[(i + 1) % n]
        for k in range(sides):
            bm.faces.new((r0[k], r0[(k + 1) % sides], r1[(k + 1) % sides], r1[k]))
    if not closed:
        bm.faces.new(list(reversed(rings[0]))); bm.faces.new(rings[-1])
def gauss(d, w): return math.exp(-(d / w) ** 2)

# ------------------------------------------------------------------ body (skin modifier)
V = []; E = []; R = []
def v_(p, rr):
    V.append(Vector(p)); R.append(rr if isinstance(rr, tuple) else (rr, rr)); return len(V) - 1
def chain(*ids):
    for a_, b_ in zip(ids, ids[1:]): E.append((a_, b_))
J = {}
J['pelvis'] = v_((0, 0.005, 0.88), (0.165, 0.128))
J['belly'] = v_((0, 0, 1.00), (0.148, 0.128))
J['chest'] = v_((0, 0, 1.15), (0.150, 0.120))
J['upchest'] = v_((0, 0.004, 1.26), (0.135, 0.095))
J['neck'] = v_((0, 0.006, 1.335), 0.047)
J['necktop'] = v_((0, 0.004, 1.40), 0.049)
chain(J['pelvis'], J['belly'], J['chest'], J['upchest'], J['neck'], J['necktop'])
DS = Vector((0.6, 0, -0.8))
SHP = Vector((0.150, 0.005, 1.275))
ARM = {}
for s, side in ((1, 'Left'), (-1, 'Right')):
    d = Vector((DS.x * s, 0, DS.z))
    sh = v_((SHP.x * s, SHP.y, SHP.z), 0.064)
    mid = v_(Vector(V[sh]) + d * 0.13, 0.058)
    el = v_(Vector(V[sh]) + d * 0.27, 0.047)
    fa = v_(Vector(V[el]) + d * 0.09, 0.045)
    wr = v_(Vector(V[el]) + d * 0.235, 0.032)
    kn = v_(Vector(V[wr]) + d * 0.085, 0.022)
    chain(J['upchest'], sh, mid, el, fa, wr, kn)
    for oy, L in ((-0.026, 0.075), (-0.009, 0.082), (0.009, 0.078), (0.025, 0.062)):
        f0 = v_(Vector(V[kn]) + Vector((0, oy, 0)), 0.0108)
        f1 = v_(Vector(V[f0]) + d * L, 0.0095)
        chain(kn, f0, f1)
    t0 = v_(Vector(V[wr]) + d * 0.03 + Vector((0, -0.025, 0)), 0.012)
    t1 = v_(Vector(V[t0]) + Vector((0.02 * s, -0.03, -0.035)), 0.0095)
    chain(wr, t0, t1)
    hp = v_((0.090 * s, 0.005, 0.84), 0.092)
    knee = v_((0.092 * s, 0.005, 0.47), 0.052)
    calf = v_((0.092 * s, 0.014, 0.33), 0.049)
    an = v_((0.092 * s, 0.015, 0.085), 0.032)
    toe = v_((0.097 * s, -0.125, 0.03), 0.036)
    chain(J['pelvis'], hp, knee, calf, an, toe)
me = bpy.data.meshes.new('SM_AS_Body'); me.from_pydata([tuple(p) for p in V], E, [])
body = bpy.data.objects.new('SM_AS_Body', me); COL.objects.link(body)
body.modifiers.new('Skin', 'SKIN')
for i, rr in enumerate(R): me.skin_vertices[0].data[i].radius = rr
me.skin_vertices[0].data[J['pelvis']].use_root = True
sub = body.modifiers.new('Sub', 'SUBSURF'); sub.levels = sub.render_levels = 1
VL.objects.active = body
for o in SC.objects: o.select_set(False)
body.select_set(True)
for m in list(body.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)
# soft shaping: bust, belly, seat
for vt in body.data.vertices:
    p = vt.co
    if 1.05 < p.z < 1.25 and p.y < 0:
        for s in (1, -1):
            g = gauss((Vector((p.x, p.z)) - Vector((0.068 * s, 1.155))).length, 0.055)
            p.y -= 0.032 * g
    if 0.90 < p.z < 1.06 and p.y < 0: p.y -= 0.012 * gauss(p.z - 0.97, 0.05) * gauss(p.x, 0.10)
    if 0.75 < p.z < 0.95 and p.y > 0: p.y += 0.018 * gauss(p.z - 0.84, 0.06) * gauss(abs(p.x) - 0.07, 0.07)
body.data.materials.append(M['skin'])
for p in body.data.polygons: p.use_smooth = True
PARTS.append((body, 'auto'))

# ------------------------------------------------------------------ head + face (soft, rounded, stylized)
HC = Vector((0, -0.010, 1.492))
EZ, EX, MZ = 1.493, 0.031, 1.452        # eye height, eye spacing, mouth height
bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=28, v_segments=18, radius=1)
for vt in bm.verts:
    p = Vector((vt.co.x * 0.094, vt.co.y * 0.097, vt.co.z * 0.110))
    t = p.z / 0.110
    if t < 0:                                         # soft round jaw, short chin
        p.x *= 1 - 0.10 * (t * t); p.y *= 1 - 0.05 * (t * t)
    if p.y < -0.04:                                   # full cheeks
        for s in (1, -1):
            p += Vector((0.003 * s, -0.006, 0)) * gauss((Vector((p.x, p.z)) - Vector((0.048 * s, -0.028))).length, 0.032)
    vt.co = p + HC
head = new_obj('SM_AS_Head', bm, 'skin', 'Head')
VL.update()
def on_face(x, z, lift=0.0):
    ok, loc, nrm, _ = head.ray_cast(Vector((x, -1, z)), Vector((0, 1, 0)))
    return Vector((x, loc.y - lift, z)), nrm
bm = bmesh.new()
tip, _ = on_face(0, 1.472); ellipsoid(bm, tip + Vector((0, 0.0015, 0)), (0.0085, 0.006, 0.007))     # small button nose
for s in (1, -1):                                                                                   # ears
    ellipsoid(bm, (0.092 * s, -0.002, 1.488), (0.010, 0.018, 0.026), 8, 6)
new_obj('SM_AS_Nose', bm, 'skin', 'Head')
bm = bmesh.new()                                                                                    # rosy cheeks
for s in (1, -1):
    c_, _ = on_face(0.050 * s, 1.468, -0.0006); ellipsoid(bm, c_, (0.014, 0.0025, 0.009), 10, 6)
new_obj('SM_AS_Blush', bm, 'blush', 'Head')
bm = bmesh.new()                                                                                    # eye whites + catchlights
for s in (1, -1):
    c_, _ = on_face(EX * s, EZ, 0.0006)
    ellipsoid(bm, c_, (0.0125, 0.0045, 0.0095), 12, 8, Matrix.Rotation(r(-4 * s), 3, 'Y'))
    h_, _ = on_face(EX * s + 0.003, EZ + 0.0035, 0.0052); ellipsoid(bm, h_, (0.0024, 0.0012, 0.0024), 6, 4)
new_obj('SM_AS_EyeWhites', bm, 'eyew', 'Head')
bm = bmesh.new()
for s in (1, -1):
    c_, _ = on_face(EX * s - 0.0005 * s, EZ - 0.0005, 0.0040); ellipsoid(bm, c_, (0.0080, 0.0026, 0.0088), 10, 8)   # big dark iris
    lid = []; brow = []
    for k in range(7):
        u = k / 6; x = (EX - 0.0135 + 0.030 * u) * s
        z = EZ + 0.0082 * math.sin(u * math.pi * 0.92) - 0.0035 + 0.004 * max(0, u - 0.8) / 0.2
        p, _ = on_face(x, z, 0.0016); lid.append(p)
        bx = (EX - 0.016 + 0.032 * u) * s
        p, _ = on_face(bx, EZ + 0.022 + 0.0055 * math.sin(u * math.pi) - 0.003 * u, 0.0012); brow.append(p)
    tube(bm, lid, [0.0012, 0.0019, 0.0023, 0.0024, 0.0023, 0.0020, 0.0012], 4, flat=0.7)
    tube(bm, brow, [0.0010, 0.0017, 0.0019, 0.0018, 0.0016, 0.0012, 0.0008], 4, flat=0.6)
new_obj('SM_AS_Eyes', bm, 'eye', 'Head')
bm = bmesh.new()                                                                                    # small warm smile
pts = []
for k in range(7):
    u = (k / 6) * 2 - 1
    p, _ = on_face(0.0155 * u, MZ + 0.0040 * u * u, 0.0004); pts.append(p)
tube(bm, pts, [0.0012, 0.0018, 0.0021, 0.0022, 0.0021, 0.0018, 0.0012], 5, flat=0.7)
ll, _ = on_face(0, MZ - 0.0042, -0.0004); ellipsoid(bm, ll, (0.0075, 0.0022, 0.0022), 10, 6)
new_obj('SM_AS_Mouth', bm, 'lip', 'Head')
# hair: smooth cap cut by tilted planes (clean hairline), middle part, low bun + red hair tie
bm = bmesh.new(); bmesh.ops.create_uvsphere(bm, u_segments=30, v_segments=20, radius=1)
for vt in bm.verts:
    vt.co = Vector((vt.co.x * 0.0995, vt.co.y * 0.104, vt.co.z * 0.117)) + HC + Vector((0, 0.005, 0.008))
for co, no in (((0, HC.y - 0.06, HC.z + 0.034), (0, -0.70, -0.71)),         # forehead hairline
               ((0, HC.y + 0.01, HC.z - 0.012), (0, -0.42, -0.91)),         # over the ears, lower at the nape
               ((0.074, HC.y - 0.035, 0), (0.9, -0.42, 0)), ((-0.074, HC.y - 0.035, 0), (-0.9, -0.42, 0))):   # temples
    g = bm.verts[:] + bm.edges[:] + bm.faces[:]
    bmesh.ops.bisect_plane(bm, geom=g, dist=1e-6, plane_co=co, plane_no=Vector(no).normalized(), clear_outer=True)
for vt in bm.verts:
    p = vt.co
    if p.y < HC.y + 0.03 and p.z > HC.z + 0.03:
        p -= (p - HC).normalized() * 0.0045 * gauss(p.x, 0.006)                     # middle part
ellipsoid(bm, (0, HC.y + 0.110, 1.452), (0.043, 0.036, 0.040), 14, 10)
hair = new_obj('SM_AS_Hair', bm, 'hair', 'Head')
sol = hair.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.005; sol.offset = 1
bm = bmesh.new()
ring = [Vector((0.030 * math.cos(a), HC.y + 0.084, 1.452 + 0.030 * math.sin(a))) for a in [2 * math.pi * k / 12 for k in range(12)]]
tube(bm, ring, 0.0055, 5, closed=True)
new_obj('SM_AS_HairTie', bm, 'tie', 'Head')

# ------------------------------------------------------------------ shirt (from body copy) with white trims
bm = bmesh.new(); bm.from_mesh(body.data); bm.normal_update()
def keep(vt):
    p = vt.co; s = 1 if p.x >= 0 else -1
    rel = p - Vector((SHP.x * s, SHP.y, SHP.z)); along = rel.x * s * 0.6 + rel.z * -0.8
    if abs(p.x) > 0.16 and along > -0.05: return along < 0.15
    if p.z > 1.31: return False
    if p.z > 1.265 and abs(p.x) < 0.08 and p.y < 0.03: return False      # scoop neckline, higher at the back
    return p.z > 0.79
bmesh.ops.delete(bm, geom=[vt for vt in bm.verts if not keep(vt)], context='VERTS')
for vt in bm.verts:
    vt.co += vt.normal * (0.015 + (0.022 * (0.93 - vt.co.z) / 0.14 if vt.co.z < 0.93 else 0))
    if vt.co.z < 1.0: vt.co.y -= 0.006 * gauss(vt.co.x, 0.12) * (vt.co.y < 0)        # hangs over the belly
uvl = bm.loops.layers.uv.new('UVMap')
for f in bm.faces:
    for l in f.loops:
        p = l.vert.co; l[uvl].uv = ((math.atan2(p.x, -p.y) / (2 * math.pi) + 0.5) * 2.0, p.z * 2.0)
    uu = [l[uvl].uv.x for l in f.loops]
    if max(uu) - min(uu) > 1.0:
        for l in f.loops:
            if l[uvl].uv.x < 1.0: l[uvl].uv.x += 2.0
bm.normal_update()
pipes = []                                         # thin white piping along neckline, sleeve and hem edges
for e in bm.edges:
    if e.is_boundary:
        n_ = (e.verts[0].normal + e.verts[1].normal).normalized() * 0.002
        pipes.append((e.verts[0].co + n_, e.verts[1].co + n_))
shirt = new_obj('SM_AS_Shirt', bm, 'shirt', 'transfer')
bm = bmesh.new()
for p0, p1 in pipes: tube(bm, [p0, p1], 0.0045, 4)
new_obj('SM_AS_ShirtPiping', bm, 'trim', 'transfer')
sol = shirt.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.004; sol.offset = -1

# ------------------------------------------------------------------ ผ้าถุง: tube with soft front pleats, flare, rolled waist fold
bm = bmesh.new(); seg = 32
prof = [(0.955, 0.158, 0.130), (0.90, 0.176, 0.140), (0.84, 0.188, 0.146), (0.70, 0.184, 0.142),
        (0.55, 0.176, 0.138), (0.40, 0.170, 0.136), (0.25, 0.170, 0.138), (0.12, 0.176, 0.144)]
rows = []
for z, rx, ry in prof:
    row = []
    for k in range(seg + 1):
        a_ = 2 * math.pi * k / seg
        pleat = 0.006 * math.sin(a_ * 12) * (1 - (z - 0.12) / 0.84) * (math.cos(a_) > 0.3)
        row.append(bm.verts.new(((rx + pleat) * math.sin(a_), -(ry + pleat) * math.cos(a_) + 0.006, z)))
    rows.append(row)
uvl = bm.loops.layers.uv.new('UVMap')
for i in range(len(prof) - 1):
    for k in range(seg):
        q = (rows[i + 1][k], rows[i + 1][k + 1], rows[i][k + 1], rows[i][k])
        f = bm.faces.new(q)
        for l, (kk, ii) in zip(f.loops, ((k, i + 1), (k + 1, i + 1), (k + 1, i), (k, i))):
            l[uvl].uv = (kk / seg * 4, (prof[ii][0] - 0.12) / 0.835)
bmesh.ops.remove_doubles(bm, verts=bm.verts, dist=1e-5)
bm.faces.ensure_lookup_table(); nf = len(bm.faces)
roll = [Vector((0.168 * math.sin(a_), -0.140 * math.cos(a_) + 0.006, 0.945)) for a_ in [2 * math.pi * k / 24 for k in range(24)]]
tube(bm, roll, 0.013, 6, closed=True, flat=0.8)
bm.faces.ensure_lookup_table()
for f in list(bm.faces)[nf:]:
    for l in f.loops: l[uvl].uv = (0.37, 0.55)
sarong = new_obj('SM_AS_Sarong', bm, 'sarong', 'skirt')
sol = sarong.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.004; sol.offset = 1

# ------------------------------------------------------------------ apron: rounded panel + red trim + pocket + waist ties
bm = bmesh.new(); uvl = bm.loops.layers.uv.new('UVMap')
cols = 11; zs = [0.935, 0.84, 0.74, 0.64, 0.56, 0.52]
grid = []
for zi, z in enumerate(zs):
    half = 55 if zi < len(zs) - 2 else (48 if zi == len(zs) - 2 else 36)     # rounded bottom corners
    rx, ry = 0.192 + 0.012 * (0.935 - z), 0.150 + 0.012 * (0.935 - z)
    row = []
    for i in range(cols):
        a_ = r(-half + 2 * half * i / (cols - 1))
        row.append(bm.verts.new((rx * math.sin(a_), -ry * math.cos(a_) - 0.010, z)))
    grid.append(row)
for ri in range(len(zs) - 1):
    for i in range(cols - 1):
        f = bm.faces.new((grid[ri + 1][i], grid[ri + 1][i + 1], grid[ri][i + 1], grid[ri][i]))
        for l in f.loops:
            l[uvl].uv = ((l.vert.co.x + 0.2) * 4.0, (l.vert.co.z - 0.5) * 4.0)
apron = new_obj('SM_AS_Apron', bm, 'apron', 'skirt')
apron.data.materials.append(M['aprtrim'])
bnd = {v.index for v in apron.data.vertices if v.co.z < 0.53}
for p in apron.data.polygons:
    if sum(i in bnd for i in p.vertices) >= 2: p.material_index = 1      # red hem only along the bottom
sol = apron.modifiers.new('Sol', 'SOLIDIFY'); sol.thickness = 0.004; sol.offset = 1
bm = bmesh.new(); uvl = bm.loops.layers.uv.new('UVMap')
# pocket
pk = []
for z in (0.72, 0.62):
    pk.append([bm.verts.new((0.205 * math.sin(r(a_)), -0.162 * math.cos(r(a_)) - 0.014, z)) for a_ in (-4, 8, 20, 32)])
for i in range(3):
    f = bm.faces.new((pk[1][i], pk[1][i + 1], pk[0][i + 1], pk[0][i]))
    for l in f.loops: l[uvl].uv = ((l.vert.co.x + 0.2) * 2.2 + 0.05, (l.vert.co.z - 0.5) * 2.2)
# waistband + ties hanging at the back
bm.faces.ensure_lookup_table(); nf = len(bm.faces)
band = [Vector((0.172 * math.sin(a_), -0.146 * math.cos(a_) + 0.004, 0.94)) for a_ in [2 * math.pi * k / 24 for k in range(24)]]
tube(bm, band, 0.011, 4, closed=True, flat=0.35)
for s in (1, -1):
    tube(bm, [(0.02 * s, 0.150, 0.94), (0.05 * s, 0.158, 0.86), (0.06 * s, 0.165, 0.76)], [0.012, 0.011, 0.010], 4, flat=0.25)
bm.faces.ensure_lookup_table()
for f in list(bm.faces)[nf:]:
    for l in f.loops: l[uvl].uv = (0.06, 0.06)
pocket = new_obj('SM_AS_ApronBits', bm, 'aprtrim', 'skirt')
pocket.data.materials.append(M['apron'])
for p in pocket.data.polygons:
    if len(p.vertices) == 4 and all(0.61 < pocket.data.vertices[i].co.z < 0.73 for i in p.vertices) and pocket.data.vertices[p.vertices[0]].co.y < -0.1:
        p.material_index = 1

# ------------------------------------------------------------------ flip-flops
bm = bmesh.new()
for s in (1, -1):
    ellipsoid(bm, (0.095 * s, -0.045, 0.006), (0.046, 0.105, 0.006), 12, 4)
    tube(bm, [(0.075 * s, -0.035, 0.012), (0.095 * s, -0.098, 0.040), (0.118 * s, -0.035, 0.012)], 0.006, 4)
new_obj('SM_AS_Sandals', bm, 'sandal', 'feet')

# ------------------------------------------------------------------ armature
arm = bpy.data.armatures.new('ARM_AS_AuntSaeng'); ao = bpy.data.objects.new('ARM_AS_AuntSaeng', arm); COL.objects.link(ao)
ao.show_in_front = True
for o in SC.objects: o.select_set(False)
ao.select_set(True); VL.objects.active = ao
bpy.ops.object.mode_set(mode='EDIT')
eb = arm.edit_bones
def B(n, h, t, p=None, conn=False):
    bb = eb.new(n); bb.head = Vector(h); bb.tail = Vector(t)
    if p: bb.parent = eb[p]; bb.use_connect = conn
B('Hips', (0, 0, 0.88), (0, 0, 0.98))
B('Spine', (0, 0, 0.98), (0, 0, 1.10), 'Hips', True)
B('Chest', (0, 0, 1.10), (0, 0, 1.25), 'Spine', True)
B('Neck', (0, 0, 1.32), (0, 0, 1.40), 'Chest')
B('Head', (0, 0, 1.40), (0, 0, 1.60), 'Neck', True)
for s, S in ((1, 'Left'), (-1, 'Right')):
    d = Vector((DS.x * s, 0, DS.z))
    sh = Vector((SHP.x * s, SHP.y, SHP.z)); el = sh + d * 0.27; wr = el + d * 0.235; kn = wr + d * 0.085
    B(S + 'Shoulder', (0.03 * s, 0.005, 1.265), sh, 'Chest')
    B(S + 'UpperArm', sh, el, S + 'Shoulder', True)
    B(S + 'LowerArm', el, wr, S + 'UpperArm', True)
    B(S + 'Hand', wr, kn, S + 'LowerArm', True)
    for fn, oy, L in (('Index', -0.026, 0.075), ('Middle', -0.009, 0.082), ('Ring', 0.009, 0.078), ('Little', 0.025, 0.062)):
        f0 = kn + Vector((0, oy, 0)); fm = f0 + d * (L * 0.5); f1 = f0 + d * L
        B(S + fn + 'Proximal', f0, fm, S + 'Hand')
        B(S + fn + 'Intermediate', fm, f1, S + fn + 'Proximal', True)
    t0 = wr + d * 0.03 + Vector((0, -0.025, 0)); t1 = t0 + Vector((0.02 * s, -0.03, -0.035))
    B(S + 'ThumbProximal', wr + d * 0.01 + Vector((0, -0.012, 0)), t0, S + 'Hand')
    B(S + 'ThumbIntermediate', t0, t1, S + 'ThumbProximal', True)
    B(S + 'UpperLeg', (0.088 * s, 0, 0.84), (0.092 * s, 0.005, 0.47), 'Hips')
    B(S + 'LowerLeg', (0.092 * s, 0.005, 0.47), (0.092 * s, 0.015, 0.085), S + 'UpperLeg', True)
    B(S + 'Foot', (0.092 * s, 0.015, 0.085), (0.095 * s, -0.075, 0.025), S + 'LowerLeg', True)
    B(S + 'Toes', (0.095 * s, -0.075, 0.025), (0.097 * s, -0.13, 0.025), S + 'Foot', True)
for bb in eb: bb.select = True
bpy.ops.armature.calculate_roll(type='GLOBAL_NEG_Y')
bpy.ops.object.mode_set(mode='OBJECT')

# ------------------------------------------------------------------ friendlier cartoon proportions: head parts 18% bigger
HS = 1.18; HP = Vector((0, 0.0, 1.395))
for o, rule in PARTS:
    if rule == 'Head':
        for vt in o.data.vertices: vt.co = HP + (vt.co - HP) * HS
EZ = HP.z + (EZ - HP.z) * HS; MZ = HP.z + (MZ - HP.z) * HS          # keep shape-key anchors on the scaled face

# ------------------------------------------------------------------ weights
def clamp(x, a_=0, b_=1): return max(a_, min(b_, x))
def smooth(e0, e1, x):
    t = clamp((x - e0) / (e1 - e0)); return t * t * (3 - 2 * t)
def skirt_w(p):
    wh = smooth(0.60, 0.90, p.z); wl = smooth(-0.07, 0.07, p.x); lower = smooth(0.52, 0.36, p.z)
    out = {'Hips': wh}
    for side, f in (('Left', wl), ('Right', 1 - wl)):
        legw = (1 - wh) * f
        out[side + 'UpperLeg'] = legw * (1 - lower); out[side + 'LowerLeg'] = legw * lower
    return out
RULES = {'Head': lambda p: {'Head': 1.0}, 'skirt': skirt_w,
         'feet': lambda p: {('Left' if p.x > 0 else 'Right') + ('Toes' if p.y < -0.08 else 'Foot'): 1.0}}
def apply_mods(o):
    VL.objects.active = o
    for m in list(o.modifiers):
        if m.type != 'ARMATURE': bpy.ops.object.modifier_apply(modifier=m.name)
def bind(o):
    o.parent = ao; o.matrix_parent_inverse.identity()
    if not any(m.type == 'ARMATURE' for m in o.modifiers):
        o.modifiers.new('Armature', 'ARMATURE').object = ao
for o in SC.objects: o.select_set(False)
body.select_set(True); ao.select_set(True); VL.objects.active = ao
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
for o, rule in PARTS:
    if rule == 'auto': continue
    apply_mods(o)
    for vg in list(o.vertex_groups): o.vertex_groups.remove(vg)
    if rule == 'transfer':
        dt = o.modifiers.new('DT', 'DATA_TRANSFER'); dt.object = body; dt.use_vert_data = True
        dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
        dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
        VL.objects.active = o
        bpy.ops.object.datalayout_transfer(modifier='DT'); bpy.ops.object.modifier_apply(modifier='DT')
    else:
        G = {}
        for vt in o.data.vertices:
            for n, w in RULES[rule](vt.co).items():
                if w <= 1e-4: continue
                if n not in G: G[n] = o.vertex_groups.new(name=n)
                G[n].add([vt.index], w, 'REPLACE')
    bind(o)

# ------------------------------------------------------------------ join into one skinned mesh (materials in a fixed order)
meshes = [o for o in COL.objects if o.type == 'MESH']
for o in SC.objects: o.select_set(False)
for o in meshes: o.select_set(True)
VL.objects.active = body
bpy.ops.object.join()
body.name = 'SK_AS_AuntSaeng'; body.data.name = 'SK_AS_AuntSaeng'
me = body.data
uv = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap')
uv.active = True; uv.active_render = True; me.uv_layers.active = uv
# reorder material slots
old = [m for m in me.materials]
want = [M[k] for k in ORDER if M[k] in old]
remap = {i: want.index(m) for i, m in enumerate(old)}
idx = [remap[p.material_index] for p in me.polygons]
me.materials.clear()
for m in want: me.materials.append(m)
for p, i in zip(me.polygons, idx): p.material_index = i
VL.objects.active = body
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(lock_active=False)

# ------------------------------------------------------------------ shape keys for Unity (blend shapes)
body.shape_key_add(name='Basis')
mi = {m.name: i for i, m in enumerate(me.materials)}
def verts_of(mats, zmin=1.4):
    s_ = set()
    for p in me.polygons:
        if p.material_index in mats: s_.update(p.vertices)
    return [i for i in s_ if me.vertices[i].co.z > zmin]
eye_ids = verts_of({mi['MAT_AS_EyeWhite'], mi['MAT_AS_Eye']}, 1.47)
lip_ids = verts_of({mi['MAT_AS_Lip']}, 1.43)
k = body.shape_key_add(name='Blink', from_mix=False)
for i in eye_ids:
    co = me.vertices[i].co
    if co.z < EZ + 0.014:                             # eyes + lids, not brows
        k.data[i].co.z = EZ - 0.002 + (co.z - EZ + 0.002) * 0.12
k = body.shape_key_add(name='MouthOpen', from_mix=False)
for i in lip_ids:
    co = me.vertices[i].co
    k.data[i].co.z = co.z - 0.008 * clamp((MZ - co.z) / 0.005 + 0.5)
k = body.shape_key_add(name='Smile', from_mix=False)
for i in lip_ids:
    co = me.vertices[i].co
    k.data[i].co.z = co.z + 0.004 * (abs(co.x) / (0.0155 * HS)) ** 2

for kb in me.shape_keys.key_blocks: kb.value = 0.0          # all off at rest (Unity drives them)

# ------------------------------------------------------------------ clips
pb = ao.pose.bones
for b_ in pb: b_.rotation_mode = 'XYZ'
SC.render.fps = 24
if not ao.animation_data: ao.animation_data_create()
FING = ['Index', 'Middle', 'Ring', 'Little']
def base():
    P_ = {'LeftUpperArm': (6, 0, -33), 'RightUpperArm': (6, 0, 33), 'LeftLowerArm': (15, 0, 0), 'RightLowerArm': (15, 0, 0)}
    for f in FING:
        for s, sg in (('Left', -1), ('Right', 1)):
            P_[s + f + 'Proximal'] = (0, 0, 15 * sg); P_[s + f + 'Intermediate'] = (0, 0, 20 * sg)
    return P_
def P(**kw):
    p_ = base(); p_.update(kw); return p_
def clip(name, frames):
    a_ = bpy.data.actions.get(name)
    if a_: bpy.data.actions.remove(a_)
    a_ = bpy.data.actions.new(name); a_.use_fake_user = True
    ao.animation_data.action = a_
    for f, (pose, loc) in frames:
        for b_ in pb:
            e = pose.get(b_.name, (0, 0, 0)); b_.rotation_euler = (r(e[0]), r(e[1]), r(e[2]))
            b_.keyframe_insert('rotation_euler', frame=f, group=b_.name)
        pb['Hips'].location = loc or (0, 0, 0); pb['Hips'].keyframe_insert('location', frame=f, group='Hips')
    return a_
clip('Idle', [(0, (P(), None)), (30, (P(Chest=(2, 0, 0), Head=(-1, 4, 0)), None)), (60, (P(), None)),
              (90, (P(Chest=(2, 0, 0), Head=(-1, -4, 0)), None)), (120, (P(), None))])
def bk(fl):
    p_ = P(RightUpperArm=(55, 0, 25), RightLowerArm=(60, 0, 0), RightHand=(-20 + fl * 0.5, 0, 0), Head=(0, 0, -4))
    for f in FING: p_['Right' + f + 'Proximal'] = (0, 0, 10 + fl); p_['Right' + f + 'Intermediate'] = (0, 0, 10 + fl * 0.8)
    return p_
clip('Beckon', [(i * 6, (bk(70 if i % 2 else 0), None)) for i in range(7)])
def pt(dd):
    p_ = P(RightUpperArm=(78 + dd, 0, 12), RightLowerArm=(8, 0, 0), Head=(0, -8, 0), Chest=(0, -4, 0))
    p_['RightIndexProximal'] = (0, 0, 0); p_['RightIndexIntermediate'] = (0, 0, 0)
    for f in ('Middle', 'Ring', 'Little'): p_['Right' + f + 'Proximal'] = (0, 0, 85); p_['Right' + f + 'Intermediate'] = (0, 0, 90)
    p_['RightThumbProximal'] = (0, 0, 30); p_['RightThumbIntermediate'] = (0, 0, 40)
    return p_
clip('Point', [(0, (pt(0), None)), (24, (pt(3), None)), (48, (pt(0), None))])
clip('Nod', [(0, (P(), None)), (8, (P(Head=(16, 0, 0), Neck=(4, 0, 0)), None)), (16, (P(Head=(-2, 0, 0)), None)),
             (24, (P(Head=(13, 0, 0), Neck=(3, 0, 0)), None)), (32, (P(), None)), (48, (P(), None))])
def tk(a1, b1, h):
    return P(LeftUpperArm=(15, 0, -35), RightUpperArm=(15, 0, 35), LeftLowerArm=(55 + a1, 0, 0), RightLowerArm=(55 + b1, 0, 0),
             LeftHand=(a1 * 0.6, 0, 0), RightHand=(b1 * 0.6, 0, 0), Head=(h * 0.5, h, 0), Chest=(1, h * 0.4, 0))
clip('Talk', [(0, (tk(0, 0, 0), None)), (20, (tk(15, -5, 5), None)), (40, (tk(-5, 18, -4), None)),
              (60, (tk(10, 5, 3), None)), (80, (tk(-3, -8, -5), None)), (96, (tk(0, 0, 0), None))])
# seated clips fit the veranda rocking chair: seat 0.48 m above the floor
SIT_HIPS = (0, -0.275, 0)                      # hips drop (Hips local Y = up)
def sit(**kw):
    p_ = P(LeftUpperLeg=(75, 0, 0), RightUpperLeg=(75, 0, 0), LeftLowerLeg=(-75, 0, 0), RightLowerLeg=(-75, 0, 0),
           Spine=(-3, 0, 0), Chest=(-2, 0, 0), Head=(4, 0, 0), LeftUpperArm=(22, 0, -38), RightUpperArm=(22, 0, 38),
           LeftLowerArm=(55, 0, 0), RightLowerArm=(55, 0, 0), LeftHand=(8, 0, 0), RightHand=(8, 0, 0))
    for f in FING:                             # relaxed hands resting on the knees
        for sd, sg in (('Left', -1), ('Right', 1)):
            p_[sd + f + 'Proximal'] = (0, 0, 8 * sg); p_[sd + f + 'Intermediate'] = (0, 0, 10 * sg)
    p_.update(kw); return p_
clip('Sit', [(0, (sit(), SIT_HIPS)), (60, (sit(Chest=(2, 0, 0), Head=(-1, 3, 0)), SIT_HIPS)), (120, (sit(), SIT_HIPS))])
def sbk(fl):                                   # seated Thai beckon (right hand, palm down)
    p_ = sit(RightUpperArm=(60, 0, 25), RightLowerArm=(62, 0, 0), RightHand=(-20 + fl * 0.5, 0, 0), Head=(0, 0, -4))
    for f in FING: p_['Right' + f + 'Proximal'] = (0, 0, 10 + fl); p_['Right' + f + 'Intermediate'] = (0, 0, 10 + fl * 0.8)
    return p_
clip('SitBeckon', [(i * 6, (sbk(70 if i % 2 else 0), SIT_HIPS)) for i in range(7)])
def stk(a1, h):                                # seated talking: right hand gestures, left stays on the knee
    return sit(RightUpperArm=(30, 0, 36), RightLowerArm=(75 + a1, 0, 0), RightHand=(a1 * 0.6, 0, 0),
               Head=(h * 0.5, h, 0), Chest=(1, h * 0.4, 0))
clip('SitTalk', [(0, (stk(0, 0), SIT_HIPS)), (24, (stk(15, 5), SIT_HIPS)), (48, (stk(-5, -4), SIT_HIPS)),
                 (72, (stk(10, 3), SIT_HIPS)), (96, (stk(0, 0), SIT_HIPS))])
clip('SitNod', [(0, (sit(), SIT_HIPS)), (8, (sit(Head=(16, 0, 0), Neck=(4, 0, 0)), SIT_HIPS)), (16, (sit(Head=(-2, 0, 0)), SIT_HIPS)),
                (24, (sit(Head=(13, 0, 0), Neck=(3, 0, 0)), SIT_HIPS)), (32, (sit(), SIT_HIPS)), (48, (sit(), SIT_HIPS))])
CLIPS = ['Idle', 'Beckon', 'Point', 'Nod', 'Talk', 'Sit', 'SitBeckon', 'SitTalk', 'SitNod']
ad = ao.animation_data
for t in list(ad.nla_tracks): ad.nla_tracks.remove(t)
for n in CLIPS:
    a_ = bpy.data.actions[n]; t = ad.nla_tracks.new(); t.name = n
    st_ = t.strips.new(n, int(a_.frame_range[0]), a_)
    try: st_.action_slot = a_.slots[0]
    except Exception: pass
ad.action = None

# ------------------------------------------------------------------ export
if EXPORT:
    for o in SC.objects: o.select_set(False)
    ao.select_set(True); body.select_set(True); VL.objects.active = ao
    bpy.ops.export_scene.fbx(filepath=os.path.join(ROOT, 'SK_AS_AuntSaeng.fbx'), use_selection=True,
        object_types={'ARMATURE', 'MESH'}, apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y',
        bake_space_transform=False, add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X',
        use_mesh_modifiers=False, bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, mesh_smooth_type='FACE', path_mode='RELATIVE')
for t in ad.nla_tracks: t.mute = True
ad.action = bpy.data.actions['Idle']
try: ad.action_slot = bpy.data.actions['Idle'].slots[0]
except Exception: pass
SC.frame_start, SC.frame_end = 0, 120
SC.frame_set(0)
print('tris', sum(len(p.vertices) - 2 for p in me.polygons), 'mats', [m.name for m in me.materials],
      'keys', [k.name for k in me.shape_keys.key_blocks])
