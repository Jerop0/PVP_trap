using UnityEngine;

namespace RuneTrap
{
    // Follows the hero, keeps the nearest danger in view, and shakes only a little.
    public class CameraRig
    {
        public readonly Camera Cam;
        Vector3 focus, speed;
        float back = 15, shake, seed;

        public CameraRig(Camera c) { Cam = c; c.fieldOfView = 42; c.nearClipPlane = 0.3f; c.farClipPlane = 90; }

        public void Jump(Vector3 hero, Vector3 foe) { focus = Aim(hero, foe); back = Distance(hero, foe); speed = Vector3.zero; shake = 0; Place(); }

        static Vector3 Aim(Vector3 hero, Vector3 foe)
        {
            Vector3 to = foe - hero;
            // The hero stays near the middle; the view leans towards the enemy.
            return hero + Vector3.ClampMagnitude(to * 0.4f, 3.6f) + Vector3.forward * 0.6f;
        }

        static float Distance(Vector3 hero, Vector3 foe) { return Mathf.Lerp(13.5f, 19f, Mathf.InverseLerp(4, 14, (foe - hero).magnitude)); }

        public void Follow(Vector3 hero, Vector3 foe, float newShake, bool heavy)
        {
            float dt = Time.deltaTime, calm = Settings.Calm ? 1.8f : 1;
            focus = Vector3.SmoothDamp(focus, Aim(hero, foe), ref speed, 0.16f * calm / Mathf.Max(0.3f, Settings.CameraSpeed), 60, Mathf.Max(0.0001f, dt));
            back = Mathf.Lerp(back, Distance(hero, foe) + (heavy ? 1.2f : 0), 1 - Mathf.Exp(-2.2f * dt / calm));
            shake = Settings.Calm ? 0 : Mathf.Max(Mathf.Max(0, shake - dt * 2.2f), newShake);
            Place();
        }

        void Place()
        {
            Quaternion angle = Quaternion.Euler(55, 0, 0);
            seed += Time.deltaTime * 22;
            float k = shake * shake * 0.28f;
            var off = new Vector3(Mathf.PerlinNoise(seed, 0) - 0.5f, Mathf.PerlinNoise(0, seed) - 0.5f, 0) * k;
            Cam.transform.rotation = angle;
            Cam.transform.position = focus - angle * Vector3.forward * back + angle * off;
        }

        // The hero in the lobby and on the hero pages. side -1 = hero left of the middle, 0 = middle.
        public void Showcase(float side, float close)
        {
            float t = 1 - Mathf.Exp(-6 * Time.deltaTime);
            var goal = new Vector3(-side * 1.45f, 1.55f, -Mathf.Lerp(7.4f, 5.2f, close));
            bool far = (Cam.transform.position - goal).magnitude > 6;
            Cam.transform.position = far ? goal : Vector3.Lerp(Cam.transform.position, goal, t);
            Cam.transform.rotation = far ? Quaternion.Euler(7, 0, 0) : Quaternion.Slerp(Cam.transform.rotation, Quaternion.Euler(7, 0, 0), t);
        }
    }
}
