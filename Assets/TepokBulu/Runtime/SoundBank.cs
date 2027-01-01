using UnityEngine;

namespace TepokBulu
{
    /// <summary>Placeholder sound made in code. Assign recorded clips in the inspector to replace any of them.</summary>
    public sealed class SoundBank : MonoBehaviour
    {
        public AudioClip smash, hit, floor, squeak, net, crowdLoop; AudioSource fx, crowd; float crowdTarget = .12f;
        const int Rate = 44100;
        void Awake()
        {
            var r = new System.Random(4); float N() => (float)r.NextDouble() * 2f - 1f;
            fx = gameObject.AddComponent<AudioSource>(); crowd = gameObject.AddComponent<AudioSource>(); fx.playOnAwake = false;
            smash = smash ? smash : Clip("smash", .16f, (t, i) => (N() * .8f + Mathf.Sin(t * 5200f * Mathf.Exp(-t * 9f))) * Mathf.Exp(-t * 42f)); hit = hit ? hit : Clip("hit", .1f, (t, i) => (N() * .35f + Mathf.Sin(t * 3600f * Mathf.Exp(-t * 12f))) * Mathf.Exp(-t * 60f) * .7f);
            float lp = 0; floor = floor ? floor : Clip("floor", .12f, (t, i) => { lp += (N() - lp) * .06f; return lp * 4f * Mathf.Exp(-t * 40f); }); squeak = squeak ? squeak : Clip("squeak", .07f, (t, i) => Mathf.Sign(Mathf.Sin(t * (11000f + t * 60000f))) * .12f * Mathf.Sin(t / .07f * Mathf.PI)); float l2 = 0; net = net ? net : Clip("net", .18f, (t, i) => { l2 += (N() - l2) * .1f; return l2 * 3f * Mathf.Exp(-t * 20f); });
            if (!crowdLoop)
            {
                int n = Rate * 4; var d = new float[n]; float a = 0, b = 0; for (int i = 0; i < n; i++) { a += (N() - a) * .09f; b += (a - b) * .012f; d[i] = (a - b) * 1.6f; }
                int fade = Rate / 2; for (int i = 0; i < fade; i++) { float k = i / (float)fade; d[i] = d[i] * k + d[n - fade + i] * (1 - k); } crowdLoop = AudioClip.Create("crowd", n - fade, 1, Rate, false); var s = new float[n - fade]; System.Array.Copy(d, s, n - fade); crowdLoop.SetData(s, 0);
            }
            crowd.clip = crowdLoop; crowd.loop = true; crowd.volume = .12f; crowd.Play();
        }
        static AudioClip Clip(string n, float len, System.Func<float, int, float> f) { int c = (int)(len * Rate); var d = new float[c]; for (int i = 0; i < c; i++) d[i] = Mathf.Clamp(f(i / (float)Rate, i), -1f, 1f); var a = AudioClip.Create(n, c, 1, Rate, false); a.SetData(d, 0); return a; }
        public void Hit(float speed) { float p = Mathf.InverseLerp(5f, 80f, speed); fx.pitch = Random.Range(.96f, 1.05f); fx.PlayOneShot(p > .5f ? smash : hit, .35f + .65f * p); }
        public void Floor() => fx.PlayOneShot(floor, .7f);
        public void Net() => fx.PlayOneShot(net, .6f);
        public void Step(float speed) { if (speed > 2.8f && Random.value < .3f) fx.PlayOneShot(squeak, .25f); }
        public void Cheer(float a) => crowdTarget = Mathf.Max(crowdTarget, .12f + .8f * a);
        public void SetMuted(bool m) => AudioListener.volume = m ? 0f : 1f;
        void Update() { crowd.volume = Mathf.Lerp(crowd.volume, crowdTarget, Time.unscaledDeltaTime * 5f); crowdTarget = Mathf.MoveTowards(crowdTarget, .12f, Time.unscaledDeltaTime * .3f); }
    }
}
