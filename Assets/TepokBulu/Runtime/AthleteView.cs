using System.Collections.Generic;
using TepokBulu.Core;
using UnityEngine;

namespace TepokBulu
{
    /// <summary>
    /// Shows a solved <see cref="AthletePose"/> on a rigged model. Works with the bundled rig (bones named like the Bone enum)
    /// and with any Humanoid avatar, whose own proportions are kept.
    /// </summary>
    public sealed class AthleteView : MonoBehaviour
    {
        public AthletePose Pose { get; private set; }
        public Transform Racket { get; private set; }
        readonly Transform[] bones = new Transform[17]; readonly Quaternion[] bind = new Quaternion[17]; bool ownRig; float hipRatio = 1f, hipBase;

        static readonly HumanBodyBones[] Human = { HumanBodyBones.Hips, HumanBodyBones.Spine, HumanBodyBones.Chest, HumanBodyBones.Neck, HumanBodyBones.Head, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand, HumanBodyBones.RightUpperLeg, HumanBodyBones.RightLowerLeg, HumanBodyBones.RightFoot, HumanBodyBones.LeftUpperLeg, HumanBodyBones.LeftLowerLeg, HumanBodyBones.LeftFoot };

        public static AthleteView Create(AthleteDefinition d, GameObject racketPrefab, Material racketFrame, float yaw, Transform parent)
        {
            var go = new GameObject(d.displayName); go.transform.SetParent(parent, false); var v = go.AddComponent<AthleteView>(); v.Build(d, racketPrefab, racketFrame, yaw); return v;
        }

        void Build(AthleteDefinition d, GameObject racketPrefab, Material racketFrame, float yaw)
        {
            Pose = new AthletePose(d.female, d.height, yaw); var pivot = new GameObject("Model").transform; pivot.SetParent(transform, false); pivot.SetPositionAndRotation(Vector3.zero, Quaternion.identity); var model = Instantiate(d.model, pivot); // the pivot keeps any axis rotation the importer put on the model root
            foreach (var r in model.GetComponentsInChildren<Renderer>()) { if (d.material) r.sharedMaterial = d.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On; if (r is SkinnedMeshRenderer s) { s.updateWhenOffscreen = true; s.quality = SkinQuality.Bone4; } }
            var names = new Dictionary<string, Transform>(); foreach (var t in model.GetComponentsInChildren<Transform>()) names[t.name] = t;
            ownRig = true; for (int i = 0; i < 17; i++) if (!names.TryGetValue(((Bone)i).ToString(), out bones[i])) ownRig = false;
            if (!ownRig)
            {
                var a = model.GetComponentInChildren<Animator>(); if (!a || !a.isHuman) { Debug.LogError($"{d.displayName}: model needs bones named like the Bone enum, or a Humanoid avatar in T-pose.", d); enabled = false; return; }
                for (int i = 0; i < 17; i++) bones[i] = a.GetBoneTransform(Human[i]); a.enabled = false; if (!bones[2]) bones[2] = a.GetBoneTransform(HumanBodyBones.UpperChest);
            }
            // bind rotations, with limbs first turned onto the solver's rest directions (so a T-pose avatar also lines up)
            for (int i = 0; i < 17; i++)
            {
                if (!bones[i]) continue; var q = bones[i].rotation; int c = ChildOf((Bone)i);
                if (!ownRig && c >= 0 && bones[c]) { Vector3 have = bones[c].position - bones[i].position, want = (Pose.Rest.Joint[c] - Pose.Rest.Joint[i]).U(); if (i >= (int)Bone.RightUpperArm) q = Quaternion.FromToRotation(have, want) * q; }
                bind[i] = q;
            }
            if (ownRig) pivot.localScale = Vector3.one * Pose.Scale; else { hipBase = bones[0].position.y; hipRatio = hipBase / (Pose.Rest[Bone.Hips].Y * Pose.Scale); }
            var racket = Instantiate(racketPrefab, transform); racket.name = "Racket"; Racket = racket.transform; foreach (var r in racket.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith("Frame") && racketFrame) { var m = new Material(racketFrame); m.SetColor("_BaseColor", d.racketColor); r.sharedMaterial = m; }
        }
        static int ChildOf(Bone b)
        {
            switch (b) { case Bone.RightUpperArm: case Bone.RightLowerArm: case Bone.LeftUpperArm: case Bone.LeftLowerArm: case Bone.RightUpperLeg: case Bone.RightLowerLeg: case Bone.LeftUpperLeg: case Bone.LeftLowerLeg: return (int)b + 1; default: return -1; }
        }

        /// <summary>Copies the solved pose to the transforms. Bones are ordered parent first.</summary>
        public void Apply()
        {
            for (int i = 0; i < 17; i++)
            {
                if (!bones[i]) continue; bones[i].rotation = Pose.Rotation[i].U() * bind[i];
                if (ownRig) bones[i].position = Pose.Position[i].U(); else if (i == 0) { var p = Pose.Position[0].U(); p.y *= hipRatio; bones[0].position = p; }
            }
            var grip = ownRig || !bones[7] ? Pose.RacketPosition.U() : bones[7].position + (Pose.RacketPosition - Pose.Position[7]).U(); Racket.SetPositionAndRotation(grip, Pose.RacketRotation.U());
        }

        // ------------------------------------------------------------ replay
        public const int SnapshotSize = 18;
        public void Save(Pose[] to, int at) { for (int i = 0; i < 17; i++) to[at + i] = bones[i] ? new Pose(bones[i].position, bones[i].rotation) : UnityEngine.Pose.identity; to[at + 17] = new Pose(Racket.position, Racket.rotation); }
        public void Load(Pose[] a, Pose[] b, float t, int at)
        {
            for (int i = 0; i < 17; i++) if (bones[i]) bones[i].SetPositionAndRotation(Vector3.Lerp(a[at + i].position, b[at + i].position, t), Quaternion.Slerp(a[at + i].rotation, b[at + i].rotation, t));
            Racket.SetPositionAndRotation(Vector3.Lerp(a[at + 17].position, b[at + 17].position, t), Quaternion.Slerp(a[at + 17].rotation, b[at + 17].rotation, t));
        }
        /// <summary>Fixed seated pose for the umpire and line judges.</summary>
        public void Sit(Vector3 seat, float yaw)
        {
            var q = Quaternion.Euler(0, yaw * Mathf.Rad2Deg, 0); var rest = Pose.Rest; float k = Pose.Scale; var hip = seat + Vector3.up * .11f; Racket.gameObject.SetActive(false);
            Vector3 From(Bone p, Bone c) => bones[(int)p].position + q * (rest[c] - rest[p]).U() * k;
            void Put(Bone b, Vector3 p, Quaternion r) { bones[(int)b].SetPositionAndRotation(p, r * bind[(int)b]); }
            Quaternion Dir(Bone b, Vector3 local) => q * Quaternion.FromToRotation((rest[b + 1] - rest[b]).U(), local);
            Put(Bone.Hips, hip, q); Put(Bone.Spine, From(Bone.Hips, Bone.Spine), q); Put(Bone.Chest, From(Bone.Spine, Bone.Chest), q); Put(Bone.Neck, From(Bone.Chest, Bone.Neck), q); Put(Bone.Head, From(Bone.Neck, Bone.Head), q);
            foreach (var s in new[] { 1f, -1f })
            {
                Bone a = s > 0 ? Bone.RightUpperArm : Bone.LeftUpperArm, l = s > 0 ? Bone.RightUpperLeg : Bone.LeftUpperLeg; Vector3 up = new Vector3(s * .12f, -1f, .12f).normalized, fore = new Vector3(-s * .25f, -.25f, 1f).normalized, thigh = new Vector3(s * .12f, -.02f, 1f).normalized, shin = new Vector3(0, -1f, .1f).normalized;
                Vector3 p = From(Bone.Chest, a); Put(a, p, Dir(a, up)); p += q * up * RestRig.UpperArm * k; Put(a + 1, p, Dir(a + 1, fore)); p += q * fore * RestRig.Forearm * k; Put(a + 2, p, q * Quaternion.Euler(70, 0, 0));
                p = From(Bone.Hips, l); Put(l, p, Dir(l, thigh)); p += q * thigh * RestRig.Thigh * k; Put(l + 1, p, Dir(l + 1, shin)); p += q * shin * RestRig.Shin * k; Put(l + 2, p, q);
            }
        }
    }
}
