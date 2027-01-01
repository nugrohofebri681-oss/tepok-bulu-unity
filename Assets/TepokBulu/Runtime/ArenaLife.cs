using UnityEngine;

namespace TepokBulu
{
    /// <summary>Crowd reactions, scrolling boards and the net's wobble. Renderers are found by name inside the arena model.</summary>
    public sealed class ArenaLife : MonoBehaviour
    {
        [Range(0, 8)] public int visibleCrowdGroups = 8;
        Transform[] crowd = new Transform[0]; Transform net, tape; Quaternion netRest, tapeRest; Material led; float excitement, wobble, scroll;
        void Awake()
        {
            var list = new System.Collections.Generic.List<Transform>(); foreach (var t in GetComponentsInChildren<Transform>()) { if (t.name.StartsWith("Crowd_")) list.Add(t); else if (t.name == "Net") net = t; else if (t.name == "NetTape") tape = t; }
            crowd = list.ToArray(); if (net) netRest = net.localRotation; if (tape) tapeRest = tape.localRotation;
            foreach (var r in GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Led_")) { if (!led) led = new Material(r.sharedMaterial); r.sharedMaterial = led; } // a copy, so scrolling never edits the asset
            SetCrowd(visibleCrowdGroups);
        }
        public void SetCrowd(int groups) { visibleCrowdGroups = groups; for (int i = 0; i < crowd.Length; i++) crowd[i].gameObject.SetActive(i < groups); }
        public void Cheer(float amount) => excitement = Mathf.Max(excitement, amount);
        public void TouchNet() => wobble = 1f;
        void Update()
        {
            float t = Time.time; excitement = Mathf.MoveTowards(excitement, 0f, Time.deltaTime * .33f); wobble *= Mathf.Exp(-5f * Time.deltaTime); scroll += Time.deltaTime * .012f; if (led) led.SetTextureOffset("_BaseMap", new Vector2(scroll % 1f, 0));
            for (int i = 0; i < crowd.Length; i++) { float on = excitement > i / (float)crowd.Length ? 1f : 0f; var p = crowd[i].localPosition; p.y = on * Mathf.Abs(Mathf.Sin(t * (6f + i * .35f) + i * 1.7f)) * .16f; crowd[i].localPosition = Vector3.Lerp(crowd[i].localPosition, p, Time.deltaTime * 14f); }
            var q = Quaternion.Euler(Mathf.Sin(t * 26f) * wobble * 2f, 0, 0); if (net) net.localRotation = q * netRest; if (tape) tape.localRotation = q * tapeRest;
        }
    }
}
