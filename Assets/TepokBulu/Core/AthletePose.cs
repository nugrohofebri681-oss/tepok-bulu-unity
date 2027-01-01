using System;
using System.Collections.Generic;
using System.Numerics;

namespace TepokBulu.Core
{
    public enum Bone { Hips, Spine, Chest, Neck, Head, RightUpperArm, RightLowerArm, RightHand, LeftUpperArm, LeftLowerArm, LeftHand, RightUpperLeg, RightLowerLeg, RightFoot, LeftUpperLeg, LeftLowerLeg, LeftFoot }

    /// <summary>A stroke as timed keys: seconds from contact, hand offset from the shoulder (right, up, forward), racket direction, trunk turn, lean.</summary>
    public sealed class Stroke
    {
        public readonly float Prepare, Recover; readonly float[][] keys; readonly int contact;
        public Stroke(float prepare, float recover, params float[][] k) { Prepare = prepare; Recover = recover; keys = k; contact = Array.FindIndex(k, a => a == null); }
        public bool HasContact => contact >= 0;
        /// <summary>Non-uniform Catmull-Rom through the keys, with the contact key supplied by the caller.</summary>
        public void Sample(float time, float[] contactKey, float[] o)
        {
            int n = keys.Length + (HasContact ? 1 : 0); float[] K(int i) => i == contact ? contactKey : i == keys.Length ? Strokes.ReadyAt(Recover) : keys[i];
            float t = MathX.Clamp(time, K(0)[0], K(n - 1)[0]); int s = 0; while (s < n - 2 && t > K(s + 1)[0]) s++;
            float[] a = K(s), b = K(s + 1), p = s > 0 ? K(s - 1) : a, q = s + 2 < n ? K(s + 2) : b; float d = b[0] - a[0], u = MathX.Clamp01((t - a[0]) / d), u2 = u * u, u3 = u2 * u;
            for (int j = 1; j < 9; j++) { float ma = (b[j] - p[j]) / (b[0] - p[0]) * d, mb = (q[j] - a[j]) / (q[0] - a[0]) * d; o[j - 1] = (2 * u3 - 3 * u2 + 1) * a[j] + (u3 - 2 * u2 + u) * ma + (3 * u2 - 2 * u3) * b[j] + (u3 - u2) * mb; }
        }
    }

    public static class Strokes
    {
        static float[] K(params float[] v) => v;
        internal static readonly float[] Ready = { .06f, -.27f, .33f, -.25f, .8f, .5f, .12f, .3f };
        internal static float[] ReadyAt(float t) { var r = new float[9]; r[0] = t; Array.Copy(Ready, 0, r, 1, 8); return r; }
        public static readonly Stroke
            Overhead = new Stroke(.52f, .5f, K(-.5f, .2f, .1f, .02f, .1f, .95f, -.1f, .95f, -.1f), K(-.2f, .2f, .2f, -.2f, .05f, -.7f, -.62f, .85f, -.18f), K(-.075f, .13f, .42f, -.06f, .12f, -.05f, -1f, .25f, -.05f), null, K(.07f, .02f, .24f, .44f, -.1f, -.15f, 1f, -.35f, .24f), K(.2f, -.24f, -.3f, .3f, -.5f, -.8f, .3f, -.55f, .34f)),
            Forehand = new Stroke(.38f, .5f, K(-.36f, .34f, -.08f, .2f, .5f, .7f, 0f, .35f, .25f), K(-.13f, .36f, -.2f, .06f, .55f, .2f, -.75f, .45f, .35f), null, K(.11f, .05f, .1f, .46f, -.2f, .7f, .65f, -.2f, .25f), K(.26f, -.16f, .16f, .3f, -.5f, .85f, -.1f, -.35f, .2f)),
            Backhand = new Stroke(.38f, .5f, K(-.36f, -.34f, -.06f, .26f, -.55f, .65f, 0f, -.75f, .25f), K(-.13f, -.36f, -.16f, .18f, -.7f, .2f, -.6f, -.85f, .32f), null, K(.11f, .04f, .05f, .48f, .35f, .6f, .65f, -.2f, .25f), K(.26f, .2f, .05f, .38f, .6f, .75f, .1f, .05f, .2f)),
            NetPlay = new Stroke(.34f, .45f, K(-.32f, .2f, -.12f, .34f, .2f, .7f, .5f, .25f, .3f), K(-.12f, .22f, -.14f, .42f, .2f, .1f, .9f, .2f, .4f), null, K(.12f, .1f, -.06f, .52f, 0f, .25f, .95f, .1f, .4f)),
            Serve = new Stroke(.7f, .5f, K(-.6f, -.14f, -.16f, .24f, -.45f, -.5f, .2f, 0f, .1f), K(-.14f, -.18f, -.15f, .2f, -.4f, -.75f, -.15f, 0f, .12f), null, K(.14f, -.02f, .02f, .44f, -.2f, .55f, .8f, -.1f, .1f)),
            Win = new Stroke(0f, 2.4f, K(0f, .02f, -.2f, .3f, .1f, .9f, .3f, .2f, .1f), K(.3f, .2f, .42f, .12f, .1f, .98f, 0f, .1f, -.12f), K(1.9f, .2f, .4f, .14f, .05f, .98f, .1f, .1f, -.12f)),
            Lose = new Stroke(0f, 2.2f, K(0f, .05f, -.42f, .12f, 0f, -.4f, .9f, 0f, .3f), K(.5f, .08f, -.5f, .1f, .1f, -.85f, .5f, 0f, .4f), K(1.8f, .08f, -.5f, .1f, .1f, -.85f, .5f, 0f, .38f)),
            Idle = new Stroke(0f, 1e9f, K(0f, .09f, -.49f, .1f, .2f, -.3f, .93f, 0f, .02f), K(1f, .09f, -.49f, .1f, .2f, -.3f, .93f, 0f, .02f));
        public static Stroke Get(StrokeMode m) => m == StrokeMode.Overhead ? Overhead : m == StrokeMode.Forehand ? Forehand : m == StrokeMode.Backhand ? Backhand : m == StrokeMode.NetPlay ? NetPlay : Serve;
    }

    /// <summary>Joint positions of the rest pose, facing +z with arms 70 degrees from straight down. Must match the FBX rig.</summary>
    public sealed class RestRig
    {
        public const float UpperArm = .29f, Forearm = .262f, Thigh = .435f, Shin = .425f, Ankle = .085f;
        public readonly Vector3[] Joint = new Vector3[17];
        public RestRig(bool female)
        {
            this[Bone.Hips] = new Vector3(0, .95f, 0); this[Bone.Spine] = new Vector3(0, 1.07f, 0); this[Bone.Chest] = new Vector3(0, 1.22f, 0); this[Bone.Neck] = new Vector3(0, 1.49f, -.008f); this[Bone.Head] = new Vector3(0, 1.58f, .008f);
            for (int i = 0; i < 2; i++)
            {
                float s = i == 0 ? 1f : -1f; var a = new Vector3(s * .94f, -.342f, 0f); var sh = new Vector3(s * (female ? .158f : .182f), 1.445f, -.012f); Bone u = i == 0 ? Bone.RightUpperArm : Bone.LeftUpperArm, l = i == 0 ? Bone.RightUpperLeg : Bone.LeftUpperLeg;
                this[u] = sh; this[u + 1] = sh + a * UpperArm; this[u + 2] = this[u + 1] + a * Forearm; var hip = new Vector3(s * .092f, .92f, 0f); var d = Vector3.Normalize(new Vector3(s * .235f, Ankle, 0f) - hip); this[l] = hip; this[l + 1] = hip + d * Thigh; this[l + 2] = hip + d * (Thigh + Shin);
            }
        }
        public Vector3 this[Bone b] { get => Joint[(int)b]; private set => Joint[(int)b] = value; }
    }

    /// <summary>
    /// Full-body animation solved each frame: planted footsteps, two-bone IK, and strokes that pass through the real contact point.
    /// Rotations are relative to the rest pose, so any humanoid rig can be driven by composing them with its own bind rotations.
    /// </summary>
    public sealed class AthletePose
    {
        public const float RacketHead = .47f; // grip to string centre
        public readonly Vector3[] Position = new Vector3[17]; public readonly Quaternion[] Rotation = new Quaternion[17];
        public Vector3 RacketPosition { get; private set; } public Quaternion RacketRotation { get; private set; } = Quaternion.Identity;
        public Vector3 RacketHeadPosition => RacketPosition + racketDir * RacketHead;
        public Vector3 Root, Velocity, LungeDirection = Vector3.UnitZ, LookAt = new Vector3(0, 1.5f, 0);
        public float JumpHeight, Lunge, Crouch = 1f, BaseYaw, Yaw; public readonly float Scale; public event Action<float> Footstep;

        readonly RestRig rest; Stroke stroke; float strokeTime; Vector3 strokeContact, racketDir = Vector3.UnitY; StrokeMode mode;
        Vector3 hand = new Vector3(.06f, -.27f, .33f), dir = Vector3.Normalize(new Vector3(-.25f, .8f, .5f)), freeHand = new Vector3(.14f, -.24f, .3f), face = Vector3.UnitZ, grip, shoulder; float twist, lean = .2f, hipHeight = .9f; Quaternion headRot = Quaternion.Identity;
        readonly float[] key = new float[9], sample = new float[8];
        sealed class Foot { public float Sign, T = 1f, Duration = .2f, Yaw, FromYaw, ToYaw, Lift; public Vector3 P, From, To; }
        readonly Foot[] feet = { new Foot { Sign = 1f }, new Foot { Sign = -1f } };

        public AthletePose(bool female, float height, float yaw) { rest = new RestRig(female); Scale = height / 1.8f; BaseYaw = Yaw = yaw; headRot = Quaternion.CreateFromAxisAngle(MathX.Up, yaw); face = Fr(0, 0, 1); foreach (var f in feet) f.Yaw = f.FromYaw = f.ToYaw = yaw + f.Sign * .2f; }
        public RestRig Rest => rest;
        public void Teleport(Vector3 p) { Root = p; Velocity = Vector3.Zero; foreach (var f in feet) { f.P = FootHome(f, 0f); f.T = 1f; f.Lift = 0f; } }
        public void Swing(StrokeMode m, float contactTime, Vector3 contact) { mode = m; stroke = Strokes.Get(m); strokeTime = contactTime; strokeContact = contact; }
        public void Play(Stroke s, float startTime) { stroke = s; strokeTime = startTime; }
        public void Stop() => stroke = null;

        /// <summary>Right, up, forward to world.</summary>
        Vector3 Fr(float r, float u, float f) { float s = MathF.Sin(Yaw), c = MathF.Cos(Yaw); return new Vector3(r * c + f * s, u, -r * s + f * c); }
        static Vector3 Rot(Vector3 v, Quaternion q) => Vector3.Transform(v, q);
        static Quaternion Axis(Vector3 a, float r) => Quaternion.CreateFromAxisAngle(a, r);
        Vector3 FootHome(Foot f, float lead)
        {
            Vector3 o = Lunge > .05f ? Fr(f.Sign * .12f, 0, 0) + LungeDirection * ((f.Sign > 0 ? .62f : -.42f) * Lunge) : Fr(f.Sign * (.115f + .135f * Crouch), 0, f.Sign > 0 ? .07f : -.05f);
            o += Root + Velocity * lead; o.Y = 0f; return o;
        }

        public void Update(float dt, float now)
        {
            float k = Scale, speed = MathX.Hypot(Velocity.X, Velocity.Z); bool air = JumpHeight > .02f;
            Yaw = MathX.Lerp(Yaw, BaseYaw + MathX.Clamp((Velocity.X * MathF.Cos(BaseYaw) - Velocity.Z * MathF.Sin(BaseYaw)) * .14f, -.6f, .6f), MathX.Damp(9f, dt));
            // stroke
            float s = 99f; bool exact = false; if (stroke == null) Array.Copy(Strokes.Ready, sample, 8);
            else { s = now - strokeTime; if (stroke.HasContact) ContactKey(); stroke.Sample(s, key, sample); exact = stroke.HasContact && MathF.Abs(s) < .11f; }
            var st = stroke; float a = exact ? 1f : MathX.Damp(st != null ? 16f : 9f, dt);
            hand = Vector3.Lerp(hand, new Vector3(sample[0], sample[1], sample[2]), a); dir = MathX.Norm(Vector3.Lerp(dir, MathX.Norm(new Vector3(sample[3], sample[4], sample[5]), dir), a), MathX.Up); twist = MathX.Lerp(twist, sample[6], a); lean = MathX.Lerp(lean, sample[7] + MathX.Clamp(speed * .015f, 0f, .08f), MathX.Damp(14f, dt));
            if (st != null && s > st.Recover + .25f) stroke = null;
            StepFeet(dt, speed, air);
            // trunk
            float want = (.945f - .1f * Crouch - .25f * Lunge) * k + (speed > 1f && !air ? .018f * MathF.Sin(now * 17f) : 0f); hipHeight = MathX.Lerp(hipHeight, want, MathX.Damp(12f, dt)); var hip = new Vector3(Root.X, hipHeight + JumpHeight, Root.Z);
            if (!air) { var mid = (feet[0].P + feet[1].P) * .5f; hip.X = MathX.Lerp(hip.X, mid.X, .22f); hip.Z = MathX.Lerp(hip.Z, mid.Z, .22f); }
            var yq = Axis(MathX.Up, Yaw); Quaternion Trunk(float t, float l) => yq * Axis(MathX.Up, t) * Axis(Vector3.UnitX, l); var qh = Trunk(twist * .35f, lean * .45f); var qs = Trunk(twist * .65f, lean * .8f); var qc = Trunk(twist, lean * 1.05f + .01f * MathF.Sin(now * 2.2f));
            Set(Bone.Hips, hip, qh); Set(Bone.Spine, From(Bone.Hips, Bone.Spine), qs); Set(Bone.Chest, From(Bone.Spine, Bone.Chest), qc);
            // head follows the shuttle
            var neck = From(Bone.Chest, Bone.Neck); var ld = LookAt - neck; ld.Y -= .15f; ld = Rot(MathX.Norm(ld, Vector3.UnitZ), Quaternion.Conjugate(yq)); var aim = yq * Axis(MathX.Up, MathX.Clamp(MathF.Atan2(ld.X, ld.Z), -1.1f, 1.1f)) * Axis(Vector3.UnitX, MathX.Clamp(-MathF.Asin(MathX.Clamp(ld.Y, -1f, 1f)), -.75f, .5f));
            headRot = Quaternion.Normalize(Quaternion.Slerp(headRot, aim, MathX.Damp(11f, dt))); Set(Bone.Neck, neck, Quaternion.Normalize(Quaternion.Slerp(qc, headRot, .5f))); Set(Bone.Head, From(Bone.Neck, Bone.Head), headRot);
            // racket arm
            shoulder = Shoulder(1f, qc, hand.Y); racketDir = Fr(dir.X, dir.Y, dir.Z); grip = shoulder + Fr(hand.X, hand.Y, hand.Z); Arm(Bone.RightUpperArm, 1f, shoulder, ref grip, racketDir, qc);
            var fw = MathX.Reject(Fr(0, .15f, 1), racketDir); if (fw.LengthSquared() < .02f) fw = MathX.Reject(MathX.Up, racketDir); face = MathX.Norm(MathX.Reject(Vector3.Lerp(face, Vector3.Normalize(fw), MathX.Damp(30f, dt)), racketDir), Vector3.Normalize(fw));
            RacketPosition = grip; RacketRotation = MathX.FromBasis(Vector3.Cross(racketDir, face), racketDir, face);
            FreeArm(dt, now, speed, s, st, qc); foreach (var f in feet) Leg(f, qh, air);
        }
        void ContactKey() // puts the string centre on the shuttle at time zero
        {
            var sh = shoulder == Vector3.Zero ? new Vector3(Root.X, 1.45f, Root.Z) : shoulder; var d = strokeContact - sh; float sn = MathF.Sin(Yaw), c = MathF.Cos(Yaw), r = d.X * c - d.Z * sn, f = d.X * sn + d.Z * c, u = d.Y;
            Vector3 n = mode == StrokeMode.Overhead ? new Vector3(MathX.Clamp(r - .1f, -.5f, .5f) * .5f, .97f, .22f) : mode == StrokeMode.Serve ? new Vector3(-.35f, -.62f, .6f) : new Vector3(r, u, f + .1f); n = Vector3.Normalize(n);
            key[0] = 0f; key[1] = r - n.X * RacketHead; key[2] = u - n.Y * RacketHead; key[3] = f - n.Z * RacketHead; key[4] = n.X; key[5] = n.Y; key[6] = n.Z;
            switch (mode) { case StrokeMode.Overhead: key[7] = -.12f; key[8] = .12f; break; case StrokeMode.Forehand: key[7] = .05f; key[8] = .34f; break; case StrokeMode.Backhand: key[7] = -.45f; key[8] = .34f; break; case StrokeMode.NetPlay: key[7] = .12f; key[8] = .44f; break; default: key[7] = 0f; key[8] = .12f; break; }
        }
        void StepFeet(float dt, float speed, bool air)
        {
            foreach (var f in feet)
            {
                if (air) { f.T = 1f; f.Lift = 0f; f.P = Vector3.Lerp(f.P, FootHome(f, 0f) + Fr(0, 0, f.Sign > 0 ? -.1f : -.22f), MathX.Damp(10f, dt)); f.P.Y = 0f; continue; }
                var o = f == feet[0] ? feet[1] : feet[0];
                if (f.T < 1f) { f.T = Math.Min(1f, f.T + dt / f.Duration); float e = MathX.Ease(f.T); f.To = Vector3.Lerp(f.To, FootHome(f, .05f), .25f); f.P = Vector3.Lerp(f.From, f.To, e); f.Lift = MathF.Sin(MathF.PI * f.T) * (.05f + Math.Min(.12f, speed * .03f)); f.Yaw = MathX.Lerp(f.FromYaw, f.ToYaw, e); continue; }
                f.Lift = 0f; var h = FootHome(f, Math.Min(.16f, .05f + speed * .025f)); float err = Vector3.Distance(h, f.P), other = Vector3.Distance(FootHome(o, 0f), o.P);
                if (err > .1f + speed * .035f && (o.T >= 1f || (o.T > .62f && speed > 2.4f)) && err >= other * .8f) { f.From = f.P; f.To = h; f.T = 0f; f.Duration = MathX.Clamp(.24f - speed * .02f, .13f, .24f); f.FromYaw = f.Yaw; f.ToYaw = Yaw + f.Sign * .22f; Footstep?.Invoke(speed); }
            }
        }
        void FreeArm(float dt, float now, float speed, float s, Stroke st, Quaternion qc)
        {
            float point = st == Strokes.Overhead ? MathX.Ease((s + .6f) / .25f) * (1f - MathX.Ease((s + .2f) / .2f)) : 0f, hold = st == Strokes.Serve ? 1f - MathX.Ease((s + .02f) / .1f) : 0f, sw = MathF.Sin(now * 11f) * Math.Min(.14f, speed * .035f);
            var t = st == Strokes.Idle || st == Strokes.Lose ? new Vector3(.08f, -.51f, .07f) : st == Strokes.Win ? new Vector3(.14f, -.1f, .36f) : new Vector3(.16f + .1f * Lunge, -.24f + sw * .4f + .1f * Lunge, .28f + sw - .62f * Lunge);
            t = Vector3.Lerp(t, new Vector3(.1f, .4f, .3f), point); t = Vector3.Lerp(t, new Vector3(-.02f, -.24f, .46f), hold); freeHand = Vector3.Lerp(freeHand, t, MathX.Damp(12f, dt));
            var sh = Shoulder(-1f, qc, freeHand.Y); var g = sh + Fr(-freeHand.X, freeHand.Y, freeHand.Z); Arm(Bone.LeftUpperArm, -1f, sh, ref g, Vector3.Normalize(Fr(.45f, .75f, .3f)), qc);
        }
        Vector3 Shoulder(float sign, Quaternion qc, float handUp) { float up = MathX.Clamp(handUp * .16f + .02f, 0f, .085f); var b = sign > 0 ? Bone.RightUpperArm : Bone.LeftUpperArm; return Position[(int)Bone.Chest] + Rot((rest[b] - rest[Bone.Chest] + new Vector3(-sign * up * .35f, up, 0f)) * Scale, qc); }
        void Arm(Bone upper, float sign, Vector3 s, ref Vector3 g, Vector3 rd, Quaternion qc)
        {
            float k = Scale; var z = MathX.Reject(g - s, rd); if (z.LengthSquared() < .004f) z = MathX.Reject(Fr(0, 0, 1), rd); z = MathX.Norm(z, Fr(1, 0, 0)); var wrist = g - z * (.066f * k) - rd * (.03f * k); float max = (RestRig.UpperArm + RestRig.Forearm) * k * .995f; var d = wrist - s;
            if (d.Length() > max) { var fix = Vector3.Normalize(d) * max - d; wrist += fix; g += fix; }
            var elbow = TwoBone(s, wrist, RestRig.UpperArm * k, RestRig.Forearm * k, Fr(sign * .5f, g.Y > s.Y ? .1f : -.7f, -.5f)); var q1 = Aim(qc, rest[upper + 1] - rest[upper], elbow - s); Set(upper, s, q1); Set(upper + 1, elbow, Aim(q1, rest[upper + 2] - rest[upper + 1], wrist - elbow)); Set(upper + 2, wrist, MathX.FromBasis(Vector3.Cross(rd, z), rd, z));
        }
        void Leg(Foot f, Quaternion qh, bool air)
        {
            float k = Scale; Bone b = f.Sign > 0 ? Bone.RightUpperLeg : Bone.LeftUpperLeg; var h = From(Bone.Hips, b); var an = f.P; an.Y = RestRig.Ankle * k + f.Lift + JumpHeight; float pitch = air ? .6f : f.T < 1f ? .5f * MathF.Sin(MathF.PI * f.T) : 0f, max = (RestRig.Thigh + RestRig.Shin) * k * .992f, d = Vector3.Distance(an, h);
            if (d > max) { an = Vector3.Lerp(an, h, (d - max) / d); pitch = MathX.Clamp01(pitch + (an.Y - RestRig.Ankle * k) * 5f); } // heel lifts when the leg runs out of length
            var knee = TwoBone(h, an, RestRig.Thigh * k, RestRig.Shin * k, Lunge > .2f && f.Sign > 0 ? LungeDirection + MathX.Up * .2f : Fr(f.Sign * .22f, 0, 1)); var q1 = Aim(qh, rest[b + 1] - rest[b], knee - h); Set(b, h, q1); Set(b + 1, knee, Aim(q1, rest[b + 2] - rest[b + 1], an - knee)); Set(b + 2, an, Axis(MathX.Up, f.Yaw) * Axis(Vector3.UnitX, pitch));
        }
        void Set(Bone b, Vector3 p, Quaternion q) { Position[(int)b] = p; Rotation[(int)b] = Quaternion.Normalize(q); }
        Vector3 From(Bone parent, Bone child) => Position[(int)parent] + Rot((rest[child] - rest[parent]) * Scale, Rotation[(int)parent]);
        static Vector3 TwoBone(Vector3 a, Vector3 b, float l1, float l2, Vector3 pole) { var d = b - a; float l = MathX.Clamp(d.Length(), .05f, l1 + l2 - .0005f); var n = MathX.Norm(d, -MathX.Up); var p = MathX.Norm(MathX.Reject(pole, n), Vector3.UnitZ); float x = (l1 * l1 - l2 * l2 + l * l) / (2f * l); return a + n * x + p * MathF.Sqrt(Math.Max(0f, l1 * l1 - x * x)); }
        static Quaternion Aim(Quaternion r, Vector3 restDir, Vector3 worldDir) => r * MathX.FromTo(restDir, Rot(worldDir, Quaternion.Conjugate(r)));
    }
}
