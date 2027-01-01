using UnityEngine;

namespace TepokBulu
{
    /// <summary>Television angle for play, a close portrait for the menu and a tracking shot for replays.</summary>
    [RequireComponent(typeof(Camera))]
    public sealed class BroadcastCamera : MonoBehaviour
    {
        [Header("Play")] public Vector3 playPosition = new Vector3(0, 5.5f, -13.7f); public Vector3 playTarget = new Vector3(0, .3f, .35f); public float playFov = 35f;
        [Header("Menu")] public Vector3 menuPosition = new Vector3(0, 1.35f, -7.1f); public Vector3 menuTarget = new Vector3(0, .98f, -3f); public float menuFov = 30f; [Range(0, .6f)] public float menuShift = .4f;
        Camera cam; Vector3 pos, target; float shake, fov; bool snap = true;
        void Awake() { cam = GetComponent<Camera>(); }
        public void Cut() => snap = true;
        public void Shake(float amount) => shake = Mathf.Max(shake, amount);

        public void Menu(float time) { float s = Mathf.Sin(time * .25f) * .35f; snap = true; Frame(menuPosition + Vector3.right * s, menuTarget, menuFov, 1f, 0f); ShiftView(menuShift); }
        public void Play(float playerX, float shuttleX, float dt) { ShiftView(0); Frame(playPosition + Vector3.right * playerX * .2f, playTarget + Vector3.right * (playerX * .16f + shuttleX * .06f), Mathf.Clamp(2f * Mathf.Atan(.43f / cam.aspect) * Mathf.Rad2Deg, playFov, 60f), 4f, dt); }
        public void Replay(Vector3 contact, float forward, Vector3 shuttle, float afterHit, float dt)
        {
            ShiftView(0); var p = new Vector3(contact.x + (contact.x > 0 ? -3.1f : 3.1f), 1.15f, contact.z + forward * 3.1f); if (Mathf.Abs(p.z) < .6f) p.z = -forward * .6f;
            Frame(p, Vector3.Lerp(new Vector3(contact.x, 1.55f, contact.z), shuttle, Mathf.SmoothStep(0, 1, afterHit / .3f) * .85f), 42f, 9f, dt);
        }
        void Frame(Vector3 p, Vector3 t, float f, float rate, float dt)
        {
            float k = snap ? 1f : 1f - Mathf.Exp(-rate * dt); snap = false; pos = Vector3.Lerp(pos, p, k); target = Vector3.Lerp(target, t, k); fov = f; var j = shake > .001f ? Random.insideUnitSphere * shake : Vector3.zero; shake *= Mathf.Exp(-9f * dt);
            transform.position = pos + j; transform.rotation = Quaternion.LookRotation(target - pos); cam.fieldOfView = fov;
        }
        void ShiftView(float s) { cam.ResetProjectionMatrix(); if (s == 0f) return; var m = cam.projectionMatrix; m.m02 = -s; cam.projectionMatrix = m; } // moves the subject right of the menu panel
    }
}
