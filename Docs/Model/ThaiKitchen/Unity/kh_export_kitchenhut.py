# Background bake + FBX export of the Blender scene KitchenHut (run on a COPY of HouseThai.blend):
#   Blender -b <copy.blend> --python kh_export.py
# - procedural opaque materials: baked per object onto a fresh smart-projected UV (UV0), one texture per object
# - procedural alpha materials (palm fronds, sheer curtain): baked per material on the existing UVs, colour + alpha
# - image / plain-colour materials are kept; every texture is written to KitchenHut/Textures and referenced relatively
import bpy, bmesh, os, math, json, shutil, time
import numpy as np

OUT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Assets/XR-Web/Art/KitchenHut'
TEX = os.path.join(OUT, 'Textures')
os.makedirs(TEX, exist_ok=True)
T0 = time.time()
def log(*a): print('[kh_export %5.0fs]' % (time.time() - T0), *a, flush=True)

sc = bpy.data.scenes['KitchenHut']
try:
    bpy.context.window.scene = sc
except Exception:
    pass
vl = sc.view_layers[0]
sc.frame_set(1)
try:
    sc.render.engine = 'CYCLES'
except TypeError as e:
    log('engine', e)
sc.cycles.samples = 1
sc.cycles.device = 'CPU'
sc.render.bake.margin = 4
sc.render.bake.use_clear = True

def ctx(objs, active):
    return bpy.context.temp_override(scene=sc, view_layer=vl, active_object=active, object=active,
                                     selected_objects=objs, selected_editable_objects=objs)

def select_only(objs):
    for o in sc.objects: o.select_set(False, view_layer=vl)
    for o in objs: o.select_set(True, view_layer=vl)
    vl.objects.active = objs[0] if objs else None

def principled(m):
    return next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m and m.node_tree else None

def is_proc(m):
    if not m or not m.node_tree: return False
    return any(n.type.startswith('TEX_') and n.type != 'TEX_IMAGE' for n in m.node_tree.nodes) or \
           any(n.type in ('ATTRIBUTE', 'VERTEX_COLOR') for n in m.node_tree.nodes)

def is_alpha(m):
    b = principled(m)
    return b is not None and (b.inputs['Alpha'].is_linked or b.inputs['Alpha'].default_value < 0.999)

def pow2(v, lo=128, hi=2048):
    p = lo
    while p < v and p < hi: p *= 2
    return p

# ------------------------------------------------------------------ export groups (by collection)
COLLIDERS = {'COL_KH_Ramp_Ground', 'COL_KH_Ramp_Step'}
def coll_objs(names):
    out = []
    for n in names:
        c = sc.collection.children.get(n)
        if c: out += [o for o in c.all_objects if o.type in ('MESH', 'ARMATURE', 'EMPTY')]
    return out
animals = [o for o in sc.objects if o.name.startswith(('SM_KH_Fish_', 'SM_KH_Duck_'))]
# ของในครัวเดิมที่ลิงก์ไว้ใต้ COL_KH_Hut (คอลเลกชัน COL_TK_*) ไม่ใส่ใน SM_KH_Hut:
# ใน Unity ใช้ SM_TK_KitchenItems / SM_TK_Props เดิมอยู่แล้ว (เมนู Swap Scene To KitchenHut ลดลง 1 ม.)
# ถ้าใส่ซ้ำจะได้ 2 ชุดทับกัน ผิวกระพริบเป็นปื้น
LINKED = ('COL_TK_', 'COL_KH_LinkedProps')            # ลิงก์ของเดิมมาให้ดูใน Blender เท่านั้น
def own_kh(o):
    return any(not c.name.startswith(LINKED) for c in o.users_collection)
GROUPS = {
    'SM_KH_Hut': [o for o in coll_objs(['COL_KH_Hut']) if o.name not in COLLIDERS and own_kh(o)],
    'SM_KH_Colliders': [o for o in sc.objects if o.name in COLLIDERS],
    'SM_KH_Yard': coll_objs(['COL_TK_Ground', 'COL_TK_Garden', 'COL_TK_Yard', 'COL_KH_Yard']),
    'SM_KH_Land': [o for o in coll_objs(['COL_KH_Land']) if o not in animals],
    'SM_KH_Animals': animals,
}
seen = set()
for k in GROUPS:                                       # an object only once
    GROUPS[k] = [o for o in GROUPS[k] if not (o.name in seen or seen.add(o.name))]
ALL = [o for g in GROUPS.values() for o in g]
log('objects', {k: len(v) for k, v in GROUPS.items()})

# project rule: material names start with MAT_
for m in list(bpy.data.materials):
    if m.name.startswith('M_KH_'): m.name = 'MAT_KH_' + m.name[5:]
# make mesh data single-user so per-object edits do not leak between objects
for o in ALL:
    if o.type == 'MESH' and o.data.users > 1:
        o.data = o.data.copy()

# ------------------------------------------------------------------ 1. split alpha faces off mixed objects
def split_alpha(o):
    mats = list(o.data.materials)
    amask = [is_alpha(m) for m in mats]
    if not any(amask) or all(amask): return None
    if not any(is_proc(m) for m, a in zip(mats, amask) if not a): return None
    twin = o.copy(); twin.data = o.data.copy(); twin.name = o.name + '_Alpha'
    for c in o.users_collection: c.objects.link(twin)
    for ob, keep_alpha in ((o, False), (twin, True)):
        bm = bmesh.new(); bm.from_mesh(ob.data)
        bmesh.ops.delete(bm, geom=[f for f in bm.faces if amask[f.material_index] != keep_alpha], context='FACES')
        bm.to_mesh(ob.data); bm.free()
    for g, objs in GROUPS.items():
        if o in objs: objs.append(twin)
    return twin
for o in list(ALL):
    if o.type == 'MESH':
        t = split_alpha(o)
        if t: ALL.append(t); log('split alpha', o.name)

def strip_unused_slots(o):
    me = o.data
    used = sorted({p.material_index for p in me.polygons})
    if len(used) == len(me.materials): return
    mats = [me.materials[i] for i in used]
    remap = {old: new for new, old in enumerate(used)}
    idx = [remap[p.material_index] for p in me.polygons]
    me.materials.clear()
    for m in mats: me.materials.append(m)
    me.polygons.foreach_set('material_index', idx)
for o in ALL:
    if o.type == 'MESH' and o.data.polygons: strip_unused_slots(o)

# ------------------------------------------------------------------ bake helpers
def new_image(name, size, alpha=False):
    old = bpy.data.images.get(name)
    if old: bpy.data.images.remove(old)
    img = bpy.data.images.new(name, size, size, alpha=alpha, float_buffer=False)
    img.colorspace_settings.name = 'sRGB'
    return img

def with_target(mats, img):
    nodes = []
    for m in mats:
        n = m.node_tree.nodes.new('ShaderNodeTexImage'); n.image = img
        m.node_tree.nodes.active = n; n.select = True; nodes.append((m, n))
    return nodes

def drop_target(nodes):
    for m, n in nodes: m.node_tree.nodes.remove(n)

def bake(objs, typ, pass_filter=None):
    select_only(objs)
    kw = dict(type=typ, margin=4, use_clear=True)
    if pass_filter: kw['pass_filter'] = pass_filter
    with ctx(objs, objs[0]):
        bpy.ops.object.bake(**kw)

def save_png(img, name):
    path = os.path.join(TEX, name + '.png')
    img.filepath_raw = path; img.file_format = 'PNG'; img.save()
    img.filepath = path
    return path

def tex_material(name, img, alpha=None, src=None):
    m = bpy.data.materials.get(name) or bpy.data.materials.new(name)
    m.use_nodes = True; nt = m.node_tree; nt.nodes.clear()
    out = nt.nodes.new('ShaderNodeOutputMaterial'); b = nt.nodes.new('ShaderNodeBsdfPrincipled')
    t = nt.nodes.new('ShaderNodeTexImage'); t.image = img
    nt.links.new(t.outputs['Color'], b.inputs['Base Color']); nt.links.new(b.outputs[0], out.inputs[0])
    sb = principled(src) if src else None
    b.inputs['Roughness'].default_value = sb.inputs['Roughness'].default_value if sb and not sb.inputs['Roughness'].is_linked else 0.8
    b.inputs['Metallic'].default_value = sb.inputs['Metallic'].default_value if sb and not sb.inputs['Metallic'].is_linked else 0.0
    if alpha == 'texture':
        nt.links.new(t.outputs['Alpha'], b.inputs['Alpha'])
        try: m.blend_method = 'CLIP'
        except Exception: pass
    elif isinstance(alpha, float):
        b.inputs['Alpha'].default_value = alpha
        try: m.blend_method = 'BLEND'
        except Exception: pass
    return m

def world_area(o):
    s = o.matrix_world.to_scale(); k = abs(s.x * s.y * s.z) ** (2 / 3)
    return sum(p.area for p in o.data.polygons) * k

# ------------------------------------------------------------------ 2. procedural alpha materials: per material, existing UVs
alpha_proc = {}
for o in ALL:
    if o.type != 'MESH': continue
    for m in o.data.materials:
        if m and is_alpha(m) and is_proc(m) and principled(m).inputs['Alpha'].is_linked: alpha_proc.setdefault(m.name, []).append(o)
for mname, objs in alpha_proc.items():
    m = bpy.data.materials[mname]
    objs = [o for o in objs if o.data.uv_layers]
    if not objs: log('!! alpha material without UVs', mname); continue
    for o in objs: o.data.uv_layers.active = next((u for u in o.data.uv_layers if u.active_render), o.data.uv_layers[0])
    size = 1024
    col = new_image('T_KH_%s_A_BC' % mname, size, alpha=True)
    nodes = with_target([m], col); bake(objs, 'DIFFUSE', {'COLOR'}); drop_target(nodes)
    # alpha: temporarily feed the alpha socket into emission and bake EMIT
    b = principled(m); nt = m.node_tree
    a_in = b.inputs['Alpha']
    src = a_in.links[0].from_socket if a_in.is_linked else None
    ec = b.inputs['Emission Color']; es = b.inputs['Emission Strength']
    old_ec_links = [l.from_socket for l in ec.links]; old_ec = tuple(ec.default_value); old_es = es.default_value
    for l in list(ec.links): nt.links.remove(l)
    if src: nt.links.new(src, ec)
    else: ec.default_value = (a_in.default_value,) * 3 + (1,)
    es.default_value = 1.0
    al = new_image('_alpha_tmp', size)
    nodes = with_target([m], al); bake(objs, 'EMIT'); drop_target(nodes)
    for l in list(ec.links): nt.links.remove(l)
    for s in old_ec_links: nt.links.new(s, ec)
    ec.default_value = old_ec; es.default_value = old_es
    px = np.empty(size * size * 4, np.float32); col.pixels.foreach_get(px)
    pa = np.empty(size * size * 4, np.float32); al.pixels.foreach_get(pa)
    px[3::4] = pa[0::4]; col.pixels.foreach_set(px); col.update()
    bpy.data.images.remove(al)
    save_png(col, col.name)
    nm = tex_material('MAT_KHB_' + mname.replace('MAT_TK_', '').replace('M_KH_', ''), col, 'texture', m)
    if m.blend_method == 'BLEND':
        try: nm.blend_method = 'BLEND'
        except Exception: pass
    for o in objs:
        for i, s in enumerate(o.data.materials):
            if s == m: o.data.materials[i] = nm
    log('alpha baked', mname, len(objs), 'objs')

# ------------------------------------------------------------------ 3. procedural opaque: per object onto a new UV0
DENSITY = 100      # px per metre (sqrt of area)
baked = []
for o in ALL:
    if o.type != 'MESH' or not o.data.polygons: continue
    mats = [m for m in o.data.materials if m]
    if not any(is_proc(m) for m in mats): continue
    if any(is_alpha(m) for m in mats):
        # transparent water: bake colour, keep constant alpha
        pass
    me = o.data
    render_uv = next((u for u in me.uv_layers if u.active_render), None)
    bake_uv = me.uv_layers.new(name='UVBake')
    if render_uv: render_uv.active_render = True
    me.uv_layers.active = bake_uv
    select_only([o])
    with ctx([o], o):
        bpy.ops.object.mode_set(mode='EDIT')
        bpy.ops.mesh.select_all(action='SELECT')
        bpy.ops.uv.smart_project(angle_limit=math.radians(66), island_margin=0.004)
        bpy.ops.object.mode_set(mode='OBJECT')
    size = pow2(math.sqrt(max(world_area(o), 0.01)) * DENSITY)
    img = new_image('T_KH_%s_BC' % o.name, size)
    nodes = with_target(mats, img)
    try:
        bake([o], 'DIFFUSE', {'COLOR'})
    except Exception as e:
        log('!! bake failed', o.name, e); drop_target(nodes); continue
    drop_target(nodes)
    save_png(img, img.name)
    water = next((m for m in mats if is_alpha(m)), None)
    nm = tex_material('MAT_KHB_' + o.name.replace('SM_KH_', '').replace('SM_TK_', ''), img, float(principled(water).inputs['Alpha'].default_value) if water else None, mats[0])
    # single material, single UV (UV0 = UVBake)
    me.materials.clear(); me.materials.append(nm)
    me.polygons.foreach_set('material_index', [0] * len(me.polygons))
    for u in [u for u in me.uv_layers if u.name != 'UVBake']: me.uv_layers.remove(u)
    me.uv_layers['UVBake'].active_render = True
    baked.append((o.name, size))
    log('baked', o.name, size)

# ------------------------------------------------------------------ 4. collect every texture into Textures/, plain-colour table for Unity
used_imgs = set()
entries = {}
ALPHA_IMG = ('BananaAtlas', 'RiceBlades', 'PalmFrond', '_A_BC', 'GardenAtlas')
for o in ALL:
    if o.type != 'MESH': continue
    for m in o.data.materials:
        if not m or not m.node_tree or m.name in entries: continue
        b = principled(m)
        img = None
        if b and b.inputs['Base Color'].is_linked:
            fn = b.inputs['Base Color'].links[0].from_node
            if fn.type == 'TEX_IMAGE': img = fn.image
        if img is None:
            img = next((n.image for n in m.node_tree.nodes if n.type == 'TEX_IMAGE' and n.image), None)
        if img: used_imgs.add(img)
        e = {'name': m.name, 'metallic': 0.0, 'smoothness': 0.3}
        if b:
            bc = list(b.inputs['Base Color'].default_value)
            if b.inputs['Base Color'].is_linked and not img:
                # สีจากโหนด RGB/Mix (ไม่ใช่ภาพ): อ่านสีที่ตั้งไว้ ไม่งั้นได้เทา 0.8 ค่าเริ่มต้น (รั้วไม้เป็นสีเทา)
                fn = b.inputs['Base Color'].links[0].from_node
                if fn.type == 'RGB': bc = list(fn.outputs[0].default_value)
                else:
                    cols = [i.default_value for i in fn.inputs if i.type == 'RGBA' and not i.is_linked]
                    if cols: bc = list(cols[0])
            e['baseColor'] = [1, 1, 1, 1] if img else bc
            e['metallic'] = float(b.inputs['Metallic'].default_value) if not b.inputs['Metallic'].is_linked else 0.0
            r = b.inputs['Roughness'].default_value if not b.inputs['Roughness'].is_linked else 0.7
            e['smoothness'] = round(1 - float(r), 3)
            a = b.inputs['Alpha']
            if m.blend_method == 'BLEND' or (not a.is_linked and a.default_value < 0.999):
                e['transparent'] = True
                if not a.is_linked: e['baseColor'][3] = float(a.default_value)
            elif a.is_linked or (img and any(k in img.name for k in ALPHA_IMG) and img.alpha_mode != 'NONE' and is_alpha(m)):
                e['alphaClip'] = True
            ec = b.inputs.get('Emission Color'); es = b.inputs.get('Emission Strength')
            if ec and es and es.default_value > 0 and max(ec.default_value[:3]) > 0:
                e['emission'] = [float(c) * min(es.default_value, 4.0) for c in ec.default_value[:3]]
        if img: e['baseMap'] = os.path.splitext(bpy.path.basename(img.filepath) or img.name)[0]
        if any(k in m.name for k in ('Mountains', 'ForestBelt', 'FarFields')): e['doubleSided'] = True   # some faces point away from the house
        entries[m.name] = (e, img)
for img in used_imgs:
    if img.filepath.startswith(TEX): continue
    try:
        src = bpy.path.abspath(img.filepath)
        base = os.path.splitext(bpy.path.basename(src))[0] if img.filepath else bpy.path.clean_name(img.name)
        if img.packed_file or not os.path.exists(src):
            dst = os.path.join(TEX, base + '.png'); img.filepath_raw = dst; img.file_format = 'PNG'; img.save()
        else:
            dst = os.path.join(TEX, base + os.path.splitext(src)[1]); shutil.copy2(src, dst)
        img.filepath = dst
    except Exception as ex:
        log('!! texture copy', img.name, ex)
for e, img in entries.values():
    if img: e['baseMap'] = os.path.splitext(bpy.path.basename(img.filepath))[0]
# Blender tints (image x colour via Mix nodes) are not readable here: reuse the ones the old ThaiHouse export recorded
_oldj = os.path.join(os.path.dirname(OUT), 'ThaiHouse', 'ThaiHouse_Materials.json')
if os.path.exists(_oldj):
    _old = {x['name']: x for x in json.load(open(_oldj))['materials']}
    for e, _ in entries.values():
        o = _old.get(e['name'])
        if o and e.get('baseMap') and e.get('baseColor') == [1, 1, 1, 1] and o.get('baseColor') and o['baseColor'][:3] != [1, 1, 1]:
            e['baseColor'] = o['baseColor']
with open(os.path.join(OUT, 'KitchenHut_Materials.json'), 'w') as f:
    json.dump({'materials': [e for e, _ in entries.values()]}, f, indent=1)

# ------------------------------------------------------------------ 5. export FBX
sc.frame_start, sc.frame_end = 1, 360          # ducks loop 360 f (15 s @24), fish 90 f x4
for name, objs in GROUPS.items():
    objs = [o for o in objs if o.name in sc.objects]
    if not objs: continue
    for o in objs: o.hide_render = False
    select_only(objs)
    anim = name == 'SM_KH_Animals'
    with ctx(objs, objs[0]):
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(OUT, name + '.fbx'), use_selection=True,
            object_types={'MESH', 'ARMATURE', 'EMPTY'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z', axis_up='Y', bake_space_transform=False, mesh_smooth_type='FACE',
            use_mesh_modifiers=True, add_leaf_bones=False, use_armature_deform_only=True,
            bake_anim=anim, bake_anim_use_all_actions=False, bake_anim_use_nla_strips=False,
            bake_anim_force_startend_keying=True, bake_anim_simplify_factor=0.0,
            path_mode='RELATIVE', use_custom_props=True)
    tris = sum(sum(len(p.vertices) - 2 for p in o.data.polygons) for o in objs if o.type == 'MESH')
    log('exported', name, len(objs), 'objects', tris, 'tris')
log('done; baked objects', len(baked), 'alpha materials', len(alpha_proc), 'textures', len(os.listdir(TEX)))
