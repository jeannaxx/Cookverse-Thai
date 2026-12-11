# Export the harvest basket + garden ingredient states (whole / prepared) as one FBX per item
#   -> Assets/XR-Web/Art/KitchenHut/Garden/<name>.fbx · textures -> KitchenHut/Textures
#   -> Garden/Garden_Materials.json (read by M5KitchenHutMaterials.cs next to KitchenHut_Materials.json)
# Run inside the live Blender (HouseThai.blend). Objects are exported at the origin, then put back.
import bpy, os, json, shutil

OUT = '/Users/jenny_xx/Documents/UnityProjects/Cookverse-Thai/Assets/XR-Web/Art/KitchenHut/Garden'
TEX = os.path.join(os.path.dirname(OUT), 'Textures')
os.makedirs(OUT, exist_ok=True); os.makedirs(TEX, exist_ok=True)

items = [bpy.data.objects['SM_TK_HarvestBasket']] + \
        sorted([o for o in bpy.data.collections['COL_TK_GardenIngredients'].objects if o.type == 'MESH'], key=lambda o: o.name)
sc = bpy.data.scenes['KitchenHut']

def principled(m):
    return next((n for n in m.node_tree.nodes if n.type == 'BSDF_PRINCIPLED'), None) if m and m.node_tree else None

entries = {}
for o in items:
    for m in o.data.materials:
        if not m or m.name in entries: continue
        b = principled(m); e = {'name': m.name, 'metallic': 0.0, 'smoothness': 0.3}
        img = nrm = None
        for n in m.node_tree.nodes:
            if n.type == 'TEX_IMAGE' and n.image:
                used_by_normal = any(l.to_node.type == 'NORMAL_MAP' for l in n.outputs['Color'].links)
                if used_by_normal: nrm = n.image
                else: img = n.image
        if b:
            e['baseColor'] = [1, 1, 1, 1] if img else list(b.inputs['Base Color'].default_value)
            if not b.inputs['Roughness'].is_linked: e['smoothness'] = round(1 - b.inputs['Roughness'].default_value, 3)
            if b.inputs['Alpha'].is_linked: e['alphaClip'] = True
        for im, key in ((img, 'baseMap'), (nrm, 'normalMap')):
            if not im: continue
            src = bpy.path.abspath(im.filepath)
            base = os.path.splitext(os.path.basename(src))[0] if im.filepath else im.name
            dst = os.path.join(TEX, base + '.png')
            if os.path.exists(src): shutil.copy2(src, dst)
            else: im.filepath_raw = dst; im.file_format = 'PNG'; im.save()
            e[key] = base
        if m.name == 'MAT_TK_Basket_Cloth': e['doubleSided'] = True
        entries[m.name] = e
with open(os.path.join(OUT, 'Garden_Materials.json'), 'w') as f:
    json.dump({'materials': list(entries.values())}, f, indent=1)

win_scene = bpy.context.window.scene
for o in items:
    s = o.users_scene[0]; vl = s.view_layers[0]
    bpy.context.window.scene = s
    keep = (o.location.copy(), o.rotation_euler.copy())
    o.location = (0, 0, 0); o.rotation_euler = (0, 0, 0)
    objs = [o] + list(o.children)
    for x in s.objects: x.select_set(False, view_layer=vl)
    for x in objs: x.select_set(True, view_layer=vl)
    with bpy.context.temp_override(scene=s, view_layer=vl, active_object=o, object=o, selected_objects=objs):
        bpy.ops.export_scene.fbx(
            filepath=os.path.join(OUT, o.name + '.fbx'), use_selection=True,
            object_types={'MESH', 'EMPTY'}, apply_unit_scale=True, apply_scale_options='FBX_SCALE_ALL',
            axis_forward='-Z', axis_up='Y', bake_space_transform=False, mesh_smooth_type='FACE',
            use_mesh_modifiers=True, add_leaf_bones=False, bake_anim=False, path_mode='STRIP', use_custom_props=True)
    o.location, o.rotation_euler = keep
    for x in objs: x.select_set(False, view_layer=vl)
bpy.context.window.scene = win_scene
print('exported', len(items), 'fbx ·', len(entries), 'materials')
