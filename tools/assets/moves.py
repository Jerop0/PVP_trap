# Turns movements of the Microsoft Rocketbox library (MIT) into one small file: rotations of 22 bones, 30 pictures per second.
#   python moves.py <rocketbox> <out file>
import bpy, os, struct, sys
import numpy as np
from mathutils import Matrix
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
from soldiers import BONES, PARENT, TO_UNITY, MEN

# game name: (file, loop, first and last picture or None)
MOVES = {
    'idle': ('m_idle_neutral_01', 1, None), 'idle2': ('m_idle_breathe_01', 1, None), 'look': ('m_idle_look_around_01', 1, None),
    'walk': ('m_walk_fast_01', 1, None), 'stroll': ('m_walk_neutral_01', 1, None), 'run': ('m_run_neutral_01', 1, None), 'sprint': ('m_run_fast_01', 1, None), 'jog': ('m_run_slow_01', 1, None),
    'crouch': ('m_crouch_idle', 1, None), 'down': ('m_crouch_in', 0, None), 'up': ('m_crouch_out', 0, None),
    'cheer': ('m_cheer_01', 0, (0, 130)), 'cheer2': ('m_cheer_02', 0, (0, 130)), 'clap': ('m_claphands_01', 0, (0, 120)), 'wave': ('m_wave_01', 0, (0, 90)), 'dance': ('m_dancing_cool', 1, (0, 240)), 'dance2': ('m_dancing_neutral', 1, (0, 240)),
}


def quaternion(m):
    q = Matrix(m.tolist()).to_quaternion(); return [q.x, q.y, q.z, q.w]


def main(root, out):
    folder = MEN['ranger'][0]; bpy.ops.wm.read_factory_settings(use_empty=True)
    bpy.ops.import_scene.fbx(filepath=os.path.join(root, folder, 'Export', os.path.basename(folder) + '.fbx')); arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE')
    turn = lambda m: np.array(m.to_3x3().normalized())
    rest = {b: turn(arm.matrix_world @ arm.data.bones['Bip01 ' + b].matrix_local) for b in BONES}; hip = np.array((arm.matrix_world @ arm.data.bones['Bip01 Pelvis'].head_local)[:]) @ TO_UNITY.T
    clips = []
    for name, (file, loop, part) in MOVES.items():
        bpy.ops.wm.read_factory_settings(use_empty=True); bpy.ops.import_scene.fbx(filepath=next(f for f in (os.path.join(root, 'Assets/Animations/all_animations_max_motextr_' + k, file + '.max.fbx') for k in ('static', 'xy', 'xyz')) if os.path.exists(f)))
        arm = next(o for o in bpy.data.objects if o.type == 'ARMATURE'); sc = bpy.context.scene; act = arm.animation_data.action; a, b = [int(round(v)) for v in act.frame_range]; a, b = (a + part[0], min(b, a + part[1])) if part else (a, b); fps = sc.render.fps / sc.render.fps_base; n = max(2, int(round((b - a) / fps * 30)) + 1)
        rot = np.empty((n, len(BONES), 4)); pos = np.empty((n, 3))
        for k in range(n):
            t = a + (b - a) * k / (n - 1); sc.frame_set(int(t), subframe=t - int(t)); g = []
            for i, bone in enumerate(BONES):
                w = turn(arm.matrix_world @ arm.pose.bones['Bip01 ' + bone].matrix); g.append(TO_UNITY @ (w @ rest[bone].T) @ TO_UNITY.T)
                rot[k, i] = quaternion(g[i] if PARENT[i] < 0 else g[PARENT[i]].T @ g[i])
            pos[k] = np.array((arm.matrix_world @ arm.pose.bones['Bip01 Pelvis'].head)[:]) @ TO_UNITY.T
        # Walking stays on the spot. The game moves the man and needs to know how fast the feet go.
        way = pos[-1] - pos[0]; way[1] = 0; speed = np.linalg.norm(way) / ((n - 1) / 30) if loop else 0
        if speed > 0.4: pos -= way * (np.arange(n) / (n - 1))[:, None]
        else: speed = 0
        pos[:, [0, 2]] -= (pos[:, [0, 2]].mean(0) if loop else pos[0, [0, 2]]) - hip[[0, 2]]
        for k in range(1, n): rot[k][(rot[k] * rot[k - 1]).sum(1) < 0] *= -1       # the short way round
        gap = np.degrees(2 * np.arccos(np.clip(np.abs((rot[0] * rot[-1]).sum(1)), 0, 1))).max()
        print('%-8s %-24s fps %.0f pictures %d seconds %.2f hip y %.2f..%.2f speed %.2f loop gap %.0f deg' % (name, file, fps, n, (n - 1) / 30, pos[:, 1].min(), pos[:, 1].max(), speed, gap))
        clips.append((name, loop, speed, rot, pos))
    with open(out, 'wb') as f:
        f.write(b'RTA1' + struct.pack('<ii', len(BONES), len(clips)))
        for name, loop, speed, rot, pos in clips:
            f.write(name.encode().ljust(12, b'\0') + struct.pack('<iif', len(rot), loop, speed)); f.write(np.round(pos * 8000).clip(-32767, 32767).astype('<i2').tobytes()); f.write(np.round(rot * 32767).astype('<i2').tobytes())
    print('KB', os.path.getsize(out) // 1024)


main(sys.argv[1], sys.argv[2])
