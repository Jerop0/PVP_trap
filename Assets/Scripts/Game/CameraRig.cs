using RuneTrap.Core;
using UnityEngine;

namespace RuneTrap
{
    // The camera over the right shoulder. It looks along exactly the same line on which the bullets fly, so the middle of the screen is the target.
    public class CameraRig
    {
        public readonly Camera Cam;
        float far = 2.6f, fov = 64, shake;
        Vector3 at; Quaternion turn = Quaternion.identity;
        public bool Scoped { get; private set; }       // through the sniper scope: the own soldier is not drawn
        public CameraRig(Camera cam) { Cam = cam; cam.nearClipPlane = 0.06f; cam.farClipPlane = 420; cam.allowHDR = false; }

        public void Shake(float s) { if (!Settings.Calm) shake = Mathf.Min(0.6f, shake + s); }

        // pos: the feet; yaw and pitch in degrees, pitch up.
        public void Follow(Fight f, Vector3 pos, float low, float yaw, float pitch, Weapon w, float aiming, float dt)
        {
            V3 p = f.Shoulder(new V3(pos.x, pos.y, pos.z), low, yaw * Mathf.Deg2Rad);
            Vector3 pivot = new Vector3(p.X, p.Y, p.Z);
            turn = Quaternion.Euler(-pitch, yaw, 0);
            Vector3 ahead = turn * Vector3.forward;
            Scoped = w != null && w.Scope && aiming > 0.92f;
            float want = Scoped ? 0 : Mathf.Lerp(Settings.Near ? 1.8f : 2.35f, 1.55f, aiming) + low * 0.12f;
            RayHit h = f.World.Ray(p, new V3(-ahead.x, -ahead.y, -ahead.z), want + 0.25f);
            if (h.Any) want = Mathf.Max(0, Mathf.Min(want, h.T - 0.22f));
            far = want < far ? want : Mathf.MoveTowards(far, want, dt * 7);
            if (Scoped) far = 0;
            float zoom = w == null ? 1 : Scoped ? w.Zoom : Mathf.Lerp(1, w.Scope ? 1.35f : w.Zoom, aiming);
            fov = Mathf.Lerp(fov, 2 * Mathf.Atan(Mathf.Tan(32 * Mathf.Deg2Rad) / zoom) * Mathf.Rad2Deg, 1 - Mathf.Exp(-16 * dt));
            if (Scoped) fov = 2 * Mathf.Atan(Mathf.Tan(32 * Mathf.Deg2Rad) / zoom) * Mathf.Rad2Deg;
            shake = Mathf.MoveTowards(shake, 0, dt * 1.6f);
            Vector3 rock = shake > 0 ? new Vector3(Mathf.PerlinNoise(Time.time * 22, 0) - 0.5f, Mathf.PerlinNoise(0, Time.time * 22) - 0.5f, 0) * shake * 0.35f : Vector3.zero;
            at = pivot - ahead * far + turn * rock;
            Place(fov);
        }

        // After a kill: the camera stays with the fallen soldier and turns slowly.
        public void Fallen(Vector3 body, float dt, World world)
        {
            Scoped = false;
            turn = Quaternion.Slerp(turn, Quaternion.Euler(24, turn.eulerAngles.y + 10, 0), dt * 2);
            Vector3 back = turn * Vector3.back; V3 o = new V3(body.x, body.y + 0.9f, body.z);
            RayHit h = world.Ray(o, new V3(back.x, back.y, back.z), 4);
            at = Vector3.Lerp(at, body + Vector3.up * 0.9f + back * Mathf.Max(0.4f, (h.Any ? h.T : 4) - 0.3f), 1 - Mathf.Exp(-5 * dt));
            fov = Mathf.Lerp(fov, 58, dt * 4);
            Place(fov);
        }

        public void Look(Vector3 pos, Vector3 target, float angle) { Scoped = false; at = pos; turn = Quaternion.LookRotation(target - pos); fov = angle; far = 2.4f; Place(angle); }
        void Place(float angle) { Cam.transform.position = at; Cam.transform.rotation = turn; Cam.fieldOfView = angle; }
        public Vector3 Eye { get { return at; } }
    }
}
