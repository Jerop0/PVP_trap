# Turns people of the Microsoft Rocketbox library (MIT) into small game files: 22 bones, one texture, two levels of detail.
# Needs Blender as a Python module (bpy), numpy and Pillow, and a checkout of github.com/microsoft/Microsoft-Rocketbox.
#   python soldiers.py <rocketbox> <out folder> [name ...]
# The game reads the files with Assets/Scripts/Game/ModelFile.cs. Change both together.
import bpy, os, struct, sys, math
import numpy as np
from mathutils import Matrix, Vector
from PIL import Image, ImageEnhance

P, A = 'Assets/Avatars/Professions/', 'Assets/Avatars/Adults/'
MEN = {   # game name: (folder, triangles near, triangles far)
    'ranger': (P + 'Military_Male_03', 8500, 2600), 'medic': (P + 'Military_Male_01', 8500, 2600), 'scout': (P + 'Military_Male_05', 8000, 2400),
    'swat': (P + 'Police_Male_02', 8500, 2600), 'commando': (P + 'Police_Male_04', 8000, 2400), 'agent': (P + 'Police_Male_06', 8000, 2400),
    'riot': (P + 'Police_Female_01', 9000, 2800), 'rebel': (A + 'Male_Adult_18', 7500, 2200),
    'valkyrie': (P + 'Military_Female_01', 8500, 2600), 'nurse': (P + 'Military_Female_02', 8500, 2600), 'guard': (P + 'Security_Female_01', 8000, 2400),
}
BONES = ['Pelvis', 'Spine', 'Spine1', 'Spine2', 'Neck', 'Head', 'L Clavicle', 'L UpperArm', 'L Forearm', 'L Hand', 'R Clavicle', 'R UpperArm', 'R Forearm', 'R Hand',
         'L Thigh', 'L Calf', 'L Foot', 'L Toe0', 'R Thigh', 'R Calf', 'R Foot', 'R Toe0']
PARENT = [-1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20]
SHEET = (2048, 1024)
TO_UNITY = np.array([[-1.0, 0, 0], [0, 0, 1], [0, -1, 0]])       # Blender: Z up, looks to -Y. Unity: Y up, looks to +Z.


def bone_of(name):      # every bone of the library belongs to one of the 22
    n = name.replace('Bip01 ', '')
    if n in BONES: return BONES.index(n)
    if n.startswith(('L Finger', 'L Hand')): return BONES.index('L Hand')
    if n.startswith(('R Finger', 'R Hand')): return BONES.index('R Hand')
    if n.startswith('L Toe'): return BONES.index('L Toe0')
    if n.startswith('R Toe'): return BONES.index('R Toe0')
    if n in ('Bip01', 'Footsteps'): return 0
    return BONES.index('Head')      # face


def curl(arm, side, angles, thumb):
    # Closes the hand around a grip. Angles in degrees for finger 1 (index) to 4, three joints each.
    pb = arm.pose.bones; base = lambda n: arm.data.bones['Bip01 %s %s' % (side, n)].head_local.copy()
    across = (base('Finger4') - base('Finger1')).normalized(); along = (base('Finger21') - base('Finger2')).normalized()
    palm = across.cross(along).normalized()
    if palm.dot(base('Finger02') - base('Finger1')) < 0: palm = -palm        # the thumb lies on the inner side
    sign = 1 if across.cross(along).dot(palm) > 0 else -1
    def turn(n, axis, deg):
        b = pb.get('Bip01 %s %s' % (side, n))
        if b is None: return
        h = b.head.copy(); b.matrix = Matrix.Translation(h) @ Matrix.Rotation(math.radians(deg), 4, axis) @ Matrix.Translation(-h) @ b.matrix
        bpy.context.view_layer.update()
    for f in range(4):
        for j, tail in enumerate(('', '1', '2')): turn('Finger%d%s' % (f + 1, tail), across, sign * angles[f][j])
    for j, tail in enumerate(('', '1', '2')): turn('Finger0' + tail, along, thumb[j] * (1 if along.cross(base('Finger02') - base('Finger0')).dot(palm) > 0 else -1))


def corners(mesh, group_bone):
    mesh.calc_loop_triangles(); n = len(mesh.vertices)
    co = np.empty(n * 3); mesh.vertices.foreach_get('co', co); co = co.reshape(-1, 3)
    nr = np.empty(n * 3); mesh.vertices.foreach_get('normal', nr); nr = nr.reshape(-1, 3)
    uv = np.empty(len(mesh.loops) * 2); mesh.uv_layers.active.data.foreach_get('uv', uv); uv = uv.reshape(-1, 2)
    lt = np.empty(len(mesh.loop_triangles) * 3, dtype=np.int64); mesh.loop_triangles.foreach_get('loops', lt)
    vt = np.empty(len(mesh.loop_triangles) * 3, dtype=np.int64); mesh.loop_triangles.foreach_get('vertices', vt)
    w = np.zeros((n, len(BONES)))
    for v in mesh.vertices:
        for g in v.groups:
            if g.group in group_bone: w[v.index, group_bone[g.group]] += g.weight
    top = np.argsort(-w, axis=1)[:, :4]; ww = np.take_along_axis(w, top, 1); ww /= np.maximum(ww.sum(1, keepdims=True), 1e-9)
    key = np.stack([vt, np.round(uv[lt, 0] * 8192).astype(np.int64), np.round(uv[lt, 1] * 8192).astype(np.int64)], 1)
    _, first, inv = np.unique(key, axis=0, return_index=True, return_inverse=True); inv = inv.reshape(-1); vi = vt[first]
    return co[vi] @ TO_UNITY.T, nr[vi] @ TO_UNITY.T, uv[lt[first]], top[vi], ww[vi], inv


def pack(pos, nrm, uv, wi, ww, tri):
    lo, hi = pos.min(0), pos.max(0); size = np.maximum(hi - lo, 1e-6); q8 = np.round(ww * 255).astype(int); q8[:, 0] += 255 - q8.sum(1)
    b = struct.pack('<ii6f', len(pos), len(tri), *lo, *size)
    b += np.round((pos - lo) / size * 65535).astype('<u2').tobytes() + np.round(np.clip(nrm, -1, 1) * 127).astype('i1').tobytes() + np.round(np.clip(uv, 0, 1) * 65535).astype('<u2').tobytes()
    return b + wi.astype('u1').tobytes() + q8.astype('u1').tobytes() + tri.astype('<u2').tobytes()


def texture(folder, material):
    names = sorted(os.listdir(folder)); key = material.lower()
    hit = [n for n in names if n.lower().startswith(key + '_color')] or [n for n in names if key.split('_', 1)[-1] + '_color' in n.lower() and n.lower().split('_')[0] == key.split('_')[0]]
    return os.path.join(folder, hit[0]) if hit else None


def convert(root, out, name):
    folder, near, far = MEN[name]; base = os.path.join(root, folder); fbx = os.path.join(base, 'Export', os.path.basename(folder) + '.fbx')
    bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=fbx)
    arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); me = max((o for o in bpy.data.objects if o.type == 'MESH'), key=lambda o: len(o.data.polygons))
    if arm.animation_data: arm.animation_data_clear()
    for b in arm.pose.bones: b.matrix_basis = Matrix()
    bpy.context.view_layer.update()
    rest = np.array([list(arm.matrix_world @ arm.data.bones['Bip01 ' + b].head_local) for b in BONES]) @ TO_UNITY.T
    curl(arm, 'R', [(28, 45, 25), (62, 72, 45), (66, 74, 45), (68, 74, 45)], (18, 25, 20)); curl(arm, 'L', [(50, 58, 35), (56, 62, 40), (60, 64, 40), (62, 64, 40)], (14, 20, 15))
    # The curled shape becomes the new shape.
    deps = bpy.context.evaluated_depsgraph_get(); mesh = bpy.data.meshes.new_from_object(me.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps); mesh.transform(me.matrix_world)
    names = [g.name for g in me.vertex_groups]; mats = [m.name for m in me.data.materials]
    # One picture for the whole man. The body and the head get the most room.
    used = [i for i in range(len(mats)) if any(p.material_index == i for p in mesh.polygons)]; room = {}; body = [i for i in used if 'body' in mats[i]]; head = [i for i in used if 'head' in mats[i]]; rest_m = [i for i in used if i not in body + head]
    for i in body[:1]: room[i] = (0, 0, 1024, 1024)
    for i in head[:1]: room[i] = (1024, 0, 512, 512)
    free = [(1536, 0, 512, 512), (1024, 512, 512, 512), (1536, 512, 512, 512)]
    more = len(rest_m + body[1:] + head[1:])
    if more > 3: free = free[:2] + ([(1536, 512, 256, 512), (1792, 512, 256, 512)] if more == 4 else [(1536 + 256 * (k % 2), 512 + 256 * (k // 2), 256, 256) for k in range(4)])
    for i, r in zip(rest_m + body[1:] + head[1:], free): room[i] = r
    sheet = Image.new('RGB', SHEET, (60, 60, 60))
    for i in used:
        f = texture(os.path.join(base, 'Textures'), mats[i]); x, y, w, h = room[i]
        if f is None: print('   no texture for', mats[i]); continue
        sheet.paste(Image.open(f).convert('RGB').resize((w, h), Image.LANCZOS), (x, y))
    uvs = mesh.uv_layers.active.data; outside = 0
    for p in mesh.polygons:
        x, y, w, h = room[p.material_index]; pad = 1.5
        for l in p.loop_indices:
            u, v = uvs[l].uv
            if u < -0.01 or u > 1.01 or v < -0.01 or v > 1.01: outside += 1
            u, v = u - math.floor(u) if u < 0 or u > 1 else u, v - math.floor(v) if v < 0 or v > 1 else v
            uvs[l].uv = ((x + pad + u * (w - 2 * pad)) / SHEET[0], 1 - (y + pad + (1 - v) * (h - 2 * pad)) / SHEET[1])
        p.material_index = 0; p.use_smooth = True
    sheet = ImageEnhance.Contrast(sheet).enhance(1.04)
    os.makedirs(out, exist_ok=True); sheet.save(os.path.join(out, name + '_skin.jpg'), quality=88, optimize=True)
    mesh.materials.clear(); blob = b''; counts = []
    for want in (near, far):
        o = bpy.data.objects.new('lod', mesh.copy()); bpy.context.scene.collection.objects.link(o)
        for n in names: o.vertex_groups.new(name=n)
        keep = o.vertex_groups.new(name='keep')       # faces and hands keep more detail
        for v in o.data.vertices:
            strong = max(v.groups, key=lambda g: g.weight, default=None); b = bone_of(names[strong.group]) if strong and strong.group < len(names) else 0
            keep.add([v.index], 0.35 if b == 5 else 0.6 if b in (9, 13) else 1.0, 'REPLACE')
        now = sum(len(p.vertices) - 2 for p in o.data.polygons); m = o.modifiers.new('d', 'DECIMATE'); m.ratio = min(1, want / now); m.vertex_group = 'keep'; m.vertex_group_factor = 1; m.use_collapse_triangulate = True
        bpy.context.view_layer.update(); deps = bpy.context.evaluated_depsgraph_get(); small = bpy.data.meshes.new_from_object(o.evaluated_get(deps), preserve_all_data_layers=True, depsgraph=deps)
        data = corners(small, {i: bone_of(n) for i, n in enumerate(names)}); blob += pack(*data); counts.append((len(data[0]), len(data[5]) // 3))
    with open(os.path.join(out, name + '.bytes'), 'wb') as f:
        f.write(b'RTM1' + struct.pack('<ii', len(BONES), 2) + rest.astype('<f4').tobytes() + blob)
    print(name, 'height %.2f' % (rest[5][1] + 0.25), 'corners/triangles', counts, 'materials', [mats[i] for i in used], 'uv outside', outside, 'KB', os.path.getsize(os.path.join(out, name + '.bytes')) // 1024, os.path.getsize(os.path.join(out, name + '_skin.jpg')) // 1024)


if __name__ == '__main__':
    for n in sys.argv[3:] or MEN: convert(sys.argv[1], sys.argv[2], n)
