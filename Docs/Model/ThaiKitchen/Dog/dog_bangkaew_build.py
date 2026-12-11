# หมาบางแก้ว (Bangkaew): fluffy white dog with dark-grey saddle + mask, pointed ears, plume tail curled over the back.
# Reuses the Thai Ridgeback skeleton (ARM_Dog bone names) so the AN_Dog_* clips play on it.
# Builds into its own scene "DogBangkaew" (collection COL_DOG_BK). Run with the window on that scene.
import bpy, bmesh, math, os, random
from mathutils import Vector, Matrix, noise

OUT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/ThaiKitchen/Dog/SK_Dog_Bangkaew.fbx'
EXPORT = globals().get('EXPORT', True)
SC = bpy.data.scenes['DogBangkaew']; COL = bpy.data.collections['COL_DOG_BK']
VL = bpy.context.view_layer
assert bpy.context.window.scene == SC
for o in list(COL.objects): bpy.data.objects.remove(o, do_unlink=True)
for coll in (bpy.data.meshes, bpy.data.armatures):
    for d in list(coll):
        if d.users == 0 and d.name.startswith(('SK_Dog_Bangkaew', 'ARM_DogBK', 'SM_BK_', 't_BK')): coll.remove(d)

def mat(name, rgb, rough=0.8):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; b = next(n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED')
    b.inputs['Base Color'].default_value = (*rgb, 1); b.inputs['Roughness'].default_value = rough
    if 'Specular IOR Level' in b.inputs and name.startswith('MAT_BK_Fur'): b.inputs['Specular IOR Level'].default_value = 0.12
    m.diffuse_color = (*rgb, 1); return m
import numpy as np
TEXD = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Docs/Model/ThaiKitchen/Dog/Textures'
os.makedirs(TEXD, exist_ok=True)
def fur_tex(name, base, light, dark, seed):
    N = 256; rs = np.random.default_rng(seed)
    a_ = np.zeros((N, N, 3), np.float32); a_[:] = np.array(base, np.float32) / 255
    a_ += (rs.random((N, N, 1)).astype(np.float32) - 0.5) * 0.04
    for _ in range(2600):                                   # short hair strokes running along V
        x0, y0 = rs.integers(0, N, 2); L = rs.integers(5, 14); dx = rs.uniform(-0.35, 0.35)
        col = np.array(light if rs.random() < 0.5 else dark, np.float32) / 255
        k = rs.uniform(0.25, 0.6)
        for t in range(L):
            x = int(x0 + dx * t) % N; y = (y0 + t) % N
            a_[y, x] = a_[y, x] * (1 - k) + col * k
    img = bpy.data.images.get(name) or bpy.data.images.new(name, N, N)
    rgba = np.ones((N, N, 4), np.float32); rgba[..., :3] = np.clip(a_, 0, 1)
    img.pixels.foreach_set(rgba.ravel()); img.filepath_raw = os.path.join(TEXD, name + '.png'); img.file_format = 'PNG'; img.save()
    return img
def furmat(name, img):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; b_ = next(n for n in nt.nodes if n.type == 'BSDF_PRINCIPLED')
    for n in [n for n in nt.nodes if n.type == 'TEX_IMAGE']: nt.nodes.remove(n)
    t_ = nt.nodes.new('ShaderNodeTexImage'); t_.image = img; nt.links.new(t_.outputs['Color'], b_.inputs['Base Color'])
    b_.inputs['Roughness'].default_value = 0.85
    if 'Specular IOR Level' in b_.inputs: b_.inputs['Specular IOR Level'].default_value = 0.12
    return m
M = {'white': furmat('MAT_BK_FurWhite', fur_tex('T_BK_FurWhite_BC', (226, 220, 210), (250, 248, 242), (180, 172, 160), 1)),
     'dark': furmat('MAT_BK_FurDark', fur_tex('T_BK_FurDark_BC', (34, 31, 30), (96, 90, 86), (12, 11, 11), 2)),
     'grey': furmat('MAT_BK_FurGrey', fur_tex('T_BK_FurGrey_BC', (110, 102, 96), (170, 162, 154), (52, 48, 46), 3)), 'nose': mat('MAT_BK_Nose', (0.015, 0.012, 0.012), 0.35),
     'eye': mat('MAT_BK_Eye', (0.06, 0.035, 0.02), 0.15), 'tongue': mat('MAT_BK_Tongue', (0.70, 0.25, 0.28), 0.5)}
ORDER = ['white', 'grey', 'dark', 'nose', 'eye', 'tongue']

# ---------------------------------------------------------------- armature: copy of ARM_Dog (same bones, same rest)
src = bpy.data.objects['ARM_Dog']
arm = src.data.copy(); arm.name = 'ARM_DogBK'
ao = bpy.data.objects.new('ARM_DogBK', arm); COL.objects.link(ao); ao.show_in_front = True
B = {b.name: (b.head_local.copy(), b.tail_local.copy()) for b in arm.bones}

# ---------------------------------------------------------------- body (skin modifier)
V = []; E = []; R = []
def v_(p, r):
    V.append(Vector(p)); R.append(r if isinstance(r, tuple) else (r, r)); return len(V) - 1
def chain(*ids):
    for a, b in zip(ids, ids[1:]): E.append((a, b))
rump = v_((0, 0.28, 0.455), (0.112, 0.118))
mid = v_((0, 0.08, 0.450), (0.118, 0.125))
chest = v_((0, -0.14, 0.455), (0.132, 0.140))
nb = v_((0, -0.25, 0.555), (0.128, 0.128))          # thick mane
nt = v_((0, -0.318, 0.660), (0.096, 0.094))
hd = v_((0, -0.372, 0.712), (0.078, 0.074))
mz = v_((0, -0.445, 0.690), (0.040, 0.036))
ns = v_((0, -0.488, 0.684), (0.022, 0.020))
chain(rump, mid, chest, nb, nt, hd, mz, ns)
for s in (1, -1):
    sh = v_((0.072 * s, -0.17, 0.44), 0.055); el = v_((0.072 * s, -0.155, 0.30), 0.040)
    wr = v_((0.072 * s, -0.166, 0.095), 0.030); pw = v_((0.072 * s, -0.205, 0.024), 0.033)
    chain(chest, sh, el, wr, pw)
    hp = v_((0.072 * s, 0.25, 0.44), 0.070); kn = v_((0.072 * s, 0.20, 0.27), 0.052)
    hk = v_((0.072 * s, 0.292, 0.12), 0.031); hpw = v_((0.072 * s, 0.262, 0.024), 0.033)
    chain(rump, hp, kn, hk, hpw)
t0 = v_((0, 0.34, 0.52), 0.045); t1 = v_((0, 0.42, 0.60), 0.065); t2 = v_((0, 0.448, 0.71), 0.078)
t3 = v_((0, 0.40, 0.82), 0.070); t4 = v_((0, 0.32, 0.81), 0.042)
chain(rump, t0, t1, t2, t3, t4)
me = bpy.data.meshes.new('SK_Dog_Bangkaew'); me.from_pydata([tuple(p) for p in V], E, [])
dog = bpy.data.objects.new('SK_Dog_Bangkaew', me); COL.objects.link(dog)
dog.modifiers.new('Skin', 'SKIN')
for i, r in enumerate(R): me.skin_vertices[0].data[i].radius = r
me.skin_vertices[0].data[mid].use_root = True
sub = dog.modifiers.new('Sub', 'SUBSURF'); sub.levels = sub.render_levels = 2
for o in SC.objects: o.select_set(False)
dog.select_set(True); VL.objects.active = dog
for m in list(dog.modifiers): bpy.ops.object.modifier_apply(modifier=m.name)

# fluff: tufted fur along normals (mane, chest, tail, thigh "pants", back of front legs)
bm = bmesh.new(); bm.from_mesh(dog.data); bm.normal_update()
random.seed(5)
for vt in bm.verts:
    p = vt.co
    fluff = 0.011
    if p.y < -0.17 and 0.40 < p.z < 0.70: fluff = 0.032                          # mane / ruff
    if p.y > 0.33 and p.z > 0.50: fluff = 0.036                                  # tail plume
    if 0.20 < p.y < 0.33 and 0.22 < p.z < 0.46: fluff = 0.022                    # pants
    if p.z < 0.40 and -0.2 < p.y < -0.13: fluff = 0.012                          # leg feathering
    if p.z < 0.12: fluff = 0.004                                                 # paws
    if -0.36 < p.y < -0.30 and abs(p.x) > 0.05 and 0.66 < p.z < 0.74: fluff = 0.018   # cheek ruff
    if p.y < -0.40: fluff = 0.0                                                  # muzzle smooth
    n = noise.noise(p * 26.0) * 0.5 + 0.5
    vt.co += vt.normal * fluff * (0.25 + 1.0 * n)
bm.to_mesh(dog.data); bm.free()
dec = dog.modifiers.new('Dec', 'DECIMATE'); dec.ratio = 0.55
bpy.ops.object.modifier_apply(modifier='Dec')
bpy.ops.object.mode_set(mode='EDIT'); bpy.ops.mesh.select_all(action='SELECT')
bpy.ops.uv.smart_project(angle_limit=1.15, island_margin=0.01)
bpy.ops.object.mode_set(mode='OBJECT')

# ---------------------------------------------------------------- colour regions (Bangkaew markings)
for k in ORDER: dog.data.materials.append(M[k])
MI = {k: i for i, k in enumerate(ORDER)}
def region(c):
    x, y, z = c
    if y > 0.335 and z > 0.50: return 'white'                                    # white plume
    if y < -0.30:                                                                # head
        if y < -0.43: return 'white' if z < 0.70 else 'grey'                     # muzzle white, top grey
        if abs(x) < 0.013 and z > 0.70: return 'white'                           # blaze
        if z > 0.735: return 'dark'
        if z > 0.705 and abs(x) > 0.03: return 'grey'                            # mask around eyes
        return 'white'
    if -0.30 <= y < -0.20 and z > 0.60 and c.y > -0.29: return 'dark'           # back of the neck
    if -0.22 < y < 0.24 and z > 0.425 - 0.25 * max(0, y - 0.12): return 'dark'   # saddle down the sides
    if -0.22 < y < 0.26 and z > 0.395: return 'grey'                             # soft edge
    return 'white'
for p in dog.data.polygons:
    p.material_index = MI[region(p.center)]; p.use_smooth = True

# ---------------------------------------------------------------- ears, eyes, nose, tongue (separate parts → joined)
def ellipsoid(bm, cent, scale, seg=10, rings=8):
    t = bmesh.new(); bmesh.ops.create_uvsphere(t, u_segments=seg, v_segments=rings, radius=1)
    for vt in t.verts: vt.co = Vector((vt.co.x * scale[0], vt.co.y * scale[1], vt.co.z * scale[2])) + Vector(cent)
    me_ = bpy.data.meshes.new('t_BK'); t.to_mesh(me_); t.free(); bm.from_mesh(me_); bpy.data.meshes.remove(me_)
parts = []
def part(name, bm, mk, groups):
    me_ = bpy.data.meshes.new(name); bm.to_mesh(me_); bm.free()
    o = bpy.data.objects.new(name, me_); COL.objects.link(o)
    me_.materials.append(M[mk])
    for p in me_.polygons: p.use_smooth = True
    parts.append((o, groups)); return o
for s, side in ((1, 'L'), (-1, 'R')):
    h, t = B['Ear_' + side]
    bm = bmesh.new()
    base = h + Vector((0, 0, -0.010)); tip = h + (t - h) * 0.62 + Vector((0, 0.010, 0))
    ax = (tip - base); L = ax.length; ax.normalize()
    rot = ax.to_track_quat('Z', 'Y').to_matrix().to_4x4()
    bmesh.ops.create_cone(bm, cap_ends=True, segments=6, radius1=0.040, radius2=0.005, depth=L,
                          matrix=Matrix.Translation(base + ax * L / 2) @ rot @ Matrix.Diagonal((1, 0.45, 1, 1)))
    o = part('SM_BK_Ear_' + side, bm, 'dark', 'Ear_' + side)
    # inner ear lighter
    for p in o.data.polygons:
        if p.normal.y < -0.3: p.material_index = 0
    o.data.materials.append(M['grey']); [setattr(p, 'material_index', 1) for p in o.data.polygons if p.normal.y < -0.3]
bm = bmesh.new()
for s in (1, -1): ellipsoid(bm, (0.034 * s, -0.418, 0.733), (0.011, 0.008, 0.010))
part('SM_BK_Eyes', bm, 'eye', 'Head')
bm = bmesh.new(); ellipsoid(bm, (0, -0.497, 0.690), (0.018, 0.013, 0.013)); part('SM_BK_Nose', bm, 'nose', 'Head')
bm = bmesh.new(); ellipsoid(bm, (0, -0.462, 0.660), (0.016, 0.022, 0.004)); part('SM_BK_Tongue', bm, 'tongue', 'Head')

# ---------------------------------------------------------------- fur tufts (ปอยขน): small pointed clumps, coloured like the coat below
random.seed(11)
def dens(c):
    x, y, z = c
    if y < -0.40: return 0                                   # muzzle
    if y < -0.17 and 0.42 < z < 0.70: return 2600, 0.042      # mane / ruff
    if y > 0.33 and z > 0.52: return 2600, 0.046             # tail plume
    if -0.37 < y < -0.30 and abs(x) > 0.045 and 0.65 < z < 0.74: return 2200, 0.028   # cheek ruff
    if 0.18 < y < 0.34 and 0.28 < z < 0.46: return 1700, 0.030   # pants
    if z < 0.40 and -0.17 < y < 0.18 and z > 0.33: return 900, 0.024   # belly fringe
    if z > 0.40: return 300, 0.018                            # light coat on the body
    return 0
tb = bmesh.new(); tuv = tb.loops.layers.uv.new('UVMap'); tmat = []
dme = dog.data
for p in dme.polygons:
    d = dens(p.center)
    if not d: continue
    rate, L0 = d
    cnt = p.area * rate; n_ = int(cnt) + (1 if random.random() < cnt - int(cnt) else 0)
    vs = [dme.vertices[i].co for i in p.vertices[:3]]
    for _ in range(n_):
        u, v = random.random(), random.random()
        if u + v > 1: u, v = 1 - u, 1 - v
        base = vs[0] + (vs[1] - vs[0]) * u + (vs[2] - vs[0]) * v
        nrm = p.normal.copy()
        flow = Vector((0, 0.55, -0.45)) if base.y < 0.33 else Vector((0, -0.2, -0.3))
        dirv = (nrm * 0.35 + flow.normalized() * 0.65).normalized()
        L = L0 * random.uniform(0.75, 1.2); w = L * random.uniform(0.32, 0.42)
        side = dirv.cross(Vector((0, 0, 1)) if abs(dirv.z) < 0.9 else Vector((1, 0, 0))).normalized()
        up = side.cross(dirv).normalized()
        b0 = base - nrm * 0.006
        ring = [tb.verts.new(b0 + (side * math.cos(a_) + up * math.sin(a_)) * w) for a_ in (0, 2.094, 4.189)]
        tip = tb.verts.new(base + dirv * L + Vector((0, 0, -0.15 * L)))
        for k in range(3):
            f = tb.faces.new((ring[k], ring[(k + 1) % 3], tip))
            for l, uvv in zip(f.loops, ((0.3, 0.1), (0.6, 0.1), (0.45, 0.9))): l[tuv].uv = uvv
            tmat.append(p.material_index)
tme = bpy.data.meshes.new('SM_BK_Tufts'); tb.to_mesh(tme); tb.free()
tufts = bpy.data.objects.new('SM_BK_Tufts', tme); COL.objects.link(tufts)
for k in ORDER: tme.materials.append(M[k])
for p, mi_ in zip(tme.polygons, tmat): p.material_index = mi_; p.use_smooth = False
parts.append((tufts, '*transfer'))

# ---------------------------------------------------------------- bind
for o in SC.objects: o.select_set(False)
dog.select_set(True); ao.select_set(True); VL.objects.active = ao
bpy.ops.object.parent_set(type='ARMATURE_AUTO')
for o, g in parts:
    if g == '*transfer':
        dt = o.modifiers.new('DT', 'DATA_TRANSFER'); dt.object = dog; dt.use_vert_data = True
        dt.data_types_verts = {'VGROUP_WEIGHTS'}; dt.vert_mapping = 'POLYINTERP_NEAREST'
        dt.layers_vgroup_select_src = 'ALL'; dt.layers_vgroup_select_dst = 'NAME'
        VL.objects.active = o
        bpy.ops.object.datalayout_transfer(modifier='DT'); bpy.ops.object.modifier_apply(modifier='DT')
    else:
        vg = o.vertex_groups.new(name=g); vg.add(list(range(len(o.data.vertices))), 1.0, 'REPLACE')
    o.parent = ao; o.matrix_parent_inverse.identity(); o.modifiers.new('Armature', 'ARMATURE').object = ao
for o in SC.objects: o.select_set(False)
for o, _ in parts: o.select_set(True)
dog.select_set(True); VL.objects.active = dog
bpy.ops.object.join()
me = dog.data
want = [M[k] for k in ORDER]
old = list(me.materials); idx = [want.index(old[p.material_index]) for p in me.polygons]
me.materials.clear()
for m in want: me.materials.append(m)
for p, i in zip(me.polygons, idx): p.material_index = i
VL.objects.active = dog
bpy.ops.object.vertex_group_limit_total(group_select_mode='ALL', limit=4)
bpy.ops.object.vertex_group_normalize_all(lock_active=False)
uv = me.uv_layers.get('UVMap') or me.uv_layers.new(name='UVMap'); uv.active = uv.active_render = True

# ---------------------------------------------------------------- clips (same actions as the Ridgeback) + export
CLIPS = ['AN_Dog_Idle', 'AN_Dog_Walk', 'AN_Dog_Trot', 'AN_Dog_Run', 'AN_Dog_Sit', 'AN_Dog_Lie', 'AN_Dog_Sniff', 'AN_Dog_Bark']
ad = ao.animation_data_create()
for t in list(ad.nla_tracks): ad.nla_tracks.remove(t)
for n in CLIPS:
    a = bpy.data.actions[n]; t = ad.nla_tracks.new(); t.name = n.replace('AN_Dog_', '')
    st = t.strips.new(n.replace('AN_Dog_', ''), int(a.frame_range[0]), a)
    try: st.action_slot = a.slots[0]
    except Exception: pass
ad.action = None
if EXPORT:
    for o in SC.objects: o.select_set(False)
    ao.select_set(True); dog.select_set(True); VL.objects.active = ao
    bpy.ops.export_scene.fbx(filepath=OUT, use_selection=True, object_types={'ARMATURE', 'MESH'},
        apply_scale_options='FBX_SCALE_UNITS', axis_forward='-Z', axis_up='Y', bake_space_transform=False,
        add_leaf_bones=False, primary_bone_axis='Y', secondary_bone_axis='X', use_mesh_modifiers=False,
        bake_anim=True, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=True,
        bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0, mesh_smooth_type='FACE')
for t in ad.nla_tracks: t.mute = True
ad.action = bpy.data.actions['AN_Dog_Idle']
try: ad.action_slot = bpy.data.actions['AN_Dog_Idle'].slots[0]
except Exception: pass
print('tris', sum(len(p.vertices) - 2 for p in me.polygons), 'groups', len(dog.vertex_groups))
