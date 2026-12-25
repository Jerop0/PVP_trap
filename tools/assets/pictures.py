# Renders the card pictures: weapons from the side and soldiers from the chest up, both without background.
#   python pictures.py <folder with converted files> <out folder> gun|man name ...
import bpy, math, os, struct, sys
import numpy as np
from mathutils import Vector

src, out, kind, names = sys.argv[1], sys.argv[2], sys.argv[3], sys.argv[4:]
PARENT = [-1, 0, 1, 2, 3, 4, 3, 6, 7, 8, 3, 10, 11, 12, 0, 14, 15, 16, 0, 18, 19, 20]


def mesh(d, at, skin):
    v, t = struct.unpack_from('<ii', d, at); lo = np.frombuffer(d, '<f4', 3, at + 8); sz = np.frombuffer(d, '<f4', 3, at + 20); at += 32
    p = np.frombuffer(d, '<u2', v * 3, at).reshape(-1, 3) / 65535 * sz + lo; at += v * 6; n = np.frombuffer(d, 'i1', v * 3, at).reshape(-1, 3) / 127; at += v * 3; u = np.frombuffer(d, '<u2', v * 2, at).reshape(-1, 2) / 65535; at += v * 4; wi = ww = None
    if skin: wi = np.frombuffer(d, 'u1', v * 4, at).reshape(-1, 4); at += v * 4; ww = np.frombuffer(d, 'u1', v * 4, at).reshape(-1, 4) / 255; at += v * 4
    return p, n, u, wi, ww, np.frombuffer(d, '<u2', t, at).reshape(-1, 3)


def turn(q): x, y, z, w = q; return np.array([[1 - 2 * (y * y + z * z), 2 * (x * y - z * w), 2 * (x * z + y * w)], [2 * (x * y + z * w), 1 - 2 * (x * x + z * z), 2 * (y * z - x * w)], [2 * (x * z - y * w), 2 * (y * z + x * w), 1 - 2 * (x * x + y * y)]])


for name in names:
    bpy.ops.wm.read_factory_settings(use_empty=True); sc = bpy.context.scene; d = open(f'{src}/{name}.bytes', 'rb').read()
    if kind == 'gun': p, n, u, _, _, tr = mesh(d, 44, False); b = np.stack([-p[:, 2], p[:, 0], p[:, 1]], 1); nb = np.stack([-n[:, 2], n[:, 0], n[:, 1]], 1); W, H = 512, 256
    else:
        nbones = struct.unpack_from('<i', d, 4)[0]; rest = np.frombuffer(d, '<f4', nbones * 3, 12).reshape(-1, 3); p, n, u, wi, ww, tr = mesh(d, 12 + nbones * 12, True); a = open(f'{src}/moves.bytes', 'rb').read(); frames = struct.unpack_from('<i', a, 24)[0]; k = 20
        pos = np.frombuffer(a, '<i2', 3, 36 + k * 6) / 8000; rot = np.frombuffer(a, '<i2', nbones * 4, 36 + frames * 6 + k * nbones * 8).reshape(-1, 4) / 32767; G, J = [], []
        for i in range(nbones):
            L = turn(rot[i]); G.append(L if PARENT[i] < 0 else G[PARENT[i]] @ L); J.append(pos if PARENT[i] < 0 else J[PARENT[i]] + G[PARENT[i]] @ (rest[i] - rest[PARENT[i]]))
        q = np.zeros_like(p); m = np.zeros_like(n)
        for s in range(4): R = np.array(G)[wi[:, s]]; q += ww[:, s:s + 1] * (np.einsum('nij,nj->ni', R, p - rest[wi[:, s]]) + np.array(J)[wi[:, s]]); m += ww[:, s:s + 1] * np.einsum('nij,nj->ni', R, n)
        b = np.stack([-q[:, 0], -q[:, 2], q[:, 1]], 1); nb = np.stack([-m[:, 0], -m[:, 2], m[:, 1]], 1); W, H = 384, 448
    me = bpy.data.meshes.new(name); me.from_pydata(b.tolist(), [], (tr if kind == 'man' else tr).tolist()); uv = me.uv_layers.new(); uv.data.foreach_set('uv', u[tr.reshape(-1)].reshape(-1).astype(np.float32))
    for f in me.polygons: f.use_smooth = True
    me.normals_split_custom_set_from_vertices(nb.tolist()); mat = bpy.data.materials.new(name); mat.use_nodes = True; t = mat.node_tree; im = t.nodes.new('ShaderNodeTexImage'); im.image = bpy.data.images.load(os.path.abspath(f'{src}/{name}_skin.jpg')); bs = t.nodes['Principled BSDF']; bs.inputs['Roughness'].default_value = 0.38 if kind == 'gun' else 0.7; t.links.new(im.outputs[0], bs.inputs[0]); me.materials.append(mat); o = bpy.data.objects.new(name, me); sc.collection.objects.link(o)
    cam = bpy.data.objects.new('C', bpy.data.cameras.new('C')); sc.collection.objects.link(cam); sc.camera = cam
    if kind == 'gun':
        lo, hi = b.min(0), b.max(0); mid = (lo + hi) / 2; cam.data.type = 'ORTHO'; cam.data.ortho_scale = max((hi - lo)[0], (hi - lo)[2] * 2) * 1.06; cam.location = Vector(mid) + Vector((0.35, -3, 0.35)); look = Vector(mid)
    else: o.rotation_euler = (0, 0, math.radians(24)); cam.data.lens = 62; look = Vector((0, 0, 1.40)); cam.location = (0, -2.35, 1.52)
    cam.rotation_euler = (look - cam.location).to_track_quat('-Z', 'Y').to_euler()
    for r, e, c in (((52, 0, -35), 4.0, (1, 0.95, 0.88)), ((68, 0, 150), 5.0, (0.65, 0.8, 1)), ((75, 0, 40), 1.4, (0.8, 0.9, 1))): l = bpy.data.objects.new('S', bpy.data.lights.new('S', 'SUN')); l.data.energy = e; l.data.color = c; l.data.angle = 0.2; l.rotation_euler = [math.radians(x) for x in r]; sc.collection.objects.link(l)
    w = bpy.data.worlds.new('W'); w.use_nodes = True; w.node_tree.nodes['Background'].inputs[0].default_value = (0.30, 0.34, 0.42, 1); sc.world = w
    sc.render.engine = 'CYCLES'; sc.cycles.samples = 40; sc.cycles.use_denoising = False; sc.render.film_transparent = True; sc.render.resolution_x = W; sc.render.resolution_y = H; sc.render.image_settings.file_format = 'PNG'; sc.render.image_settings.color_mode = 'RGBA'; sc.view_settings.view_transform = 'Standard'; os.makedirs(out, exist_ok=True); sc.render.filepath = os.path.abspath(f'{out}/{name}.png'); bpy.ops.render.render(write_still=True)
