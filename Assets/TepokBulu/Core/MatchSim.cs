using System;
using System.Collections.Generic;
using System.Numerics;

namespace TepokBulu.Core
{
    /// <summary>Athlete ratings, 0 to 100.</summary>
    [Serializable] public struct AthleteStats { public int Speed, Power, Control, Stamina; public float Height; public AthleteStats(int s, int p, int c, int st, float h) { Speed = s; Power = p; Control = c; Stamina = st; Height = h; } }

    public sealed class AiLevel
    {
        public readonly string Name; public readonly float TimeScale, Speed, Reaction, Error, Smart, Power;
        public AiLevel(string n, float ts, float v, float r, float e, float s, float p) { Name = n; TimeScale = ts; Speed = v; Reaction = r; Error = e; Smart = s; Power = p; }
        public static readonly AiLevel[] All = { new AiLevel("Pemula", .68f, 3.9f, .34f, .46f, .45f, .72f), new AiLevel("Nasional", .8f, 4.75f, .25f, .34f, .72f, .88f), new AiLevel("Dunia", .94f, 5.35f, .18f, .23f, .92f, 1f) };
    }

    public enum StrokeMode { Overhead, Forehand, Backhand, NetPlay, Serve }
    public enum Phase { Serve, Rally, PointOver }

    /// <summary>Where, when and how a player will meet the shuttle.</summary>
    public sealed class ContactPlan
    {
        public float Time, Jump, Lunge, Stretch, LeadTime, Score; public Vector3 Contact, BodySpot; public StrokeMode Mode; public ShotButton Button; public ShotKind Kind; public Trajectory Flight; public bool SwingStarted;
        public StrokeMode Stroke => Kind == ShotKind.Net && Mode == StrokeMode.Forehand ? StrokeMode.NetPlay : Mode;
    }

    public sealed class PlayerSim
    {
        public readonly int Index; public readonly float Side; public readonly bool Human; public readonly AthleteStats Stats;
        /// <summary>World z direction towards the net. The same sign is this player's right on world x.</summary>
        public float Forward => -Side;
        public Vector3 Position, Velocity, Home, LungeDirection = Vector3.UnitZ;
        public float Energy = 1f, JumpHeight, Lunge, Crouch = 1f, MaxSpeed, Power, Error, Endurance;
        public ContactPlan Plan; public ShotButton? Intent; public float IntentTime;
        internal float ThinkAt, RecoverUntil, GuessAt, JumpPeak, JumpTime, HeldLunge; internal bool Decided, Jumping; internal Trajectory Leave, GuessFlight; internal ContactPlan Guess;
        public float BodyScale => Stats.Height / 1.8f;
        internal PlayerSim(int i, float side, bool human, AthleteStats s) { Index = i; Side = side; Human = human; Stats = s; }
    }

    public struct HitInfo { public int Player, RallyLength; public ShotKind Kind; public float Speed; public Vector3 Contact; }
    public struct PointInfo { public int Winner, RallyLength; public PointReason Reason; public ShotKind LastShot; public bool GameOver; }

    public sealed class MatchConfig { public AthleteStats Near, Far; public AiLevel Level = AiLevel.All[0]; public int Target = 11, Seed = 1, Round, FirstServer; public bool NearIsHuman = true, RunAssist = true; }

    /// <summary>
    /// The whole match without any engine types. Player 0 is the near player (z below 0, facing +z), player 1 the far one.
    /// Call Step with game time; subscribe to the events for sound, animation and interface.
    /// </summary>
    public sealed class MatchSim
    {
        public readonly MatchConfig Config; public readonly MatchRules Rules; public readonly PlayerSim[] Players = new PlayerSim[2];
        public float Time { get; private set; } public Phase Phase { get; private set; } public float PhaseStart { get; private set; }
        public Trajectory Flight { get; private set; } public int RallyLength { get; private set; }
        public float LastHitTime { get; private set; } public int LastHitter { get; private set; }
        /// <summary>World x sign of the server's court.</summary>
        public float ServeSide { get; private set; }
        public bool ServePending => serveAt > 0f; public Vector3 ServeContact { get; private set; } public float ServeTime => serveAt;
        /// <summary>Stick: x right, y towards the opponent. Runs the player, or aims once a shot is chosen.</summary>
        public Vector2 Stick;

        public event Action ServeReady; public event Action<int, StrokeMode, float, Vector3> SwingStarted; public event Action<HitInfo> Hit; public event Action<PointInfo> PointEnded; public event Action NetTouched;

        readonly Random rng; float serveAt; ShotKind serveKind; float serveAim; Vector2? aimHold; bool netReported;

        public MatchSim(MatchConfig c)
        {
            Config = c; rng = new Random(c.Seed); Rules = new MatchRules(c.Target, c.FirstServer);
            Players[0] = Make(0, -1f, c.NearIsHuman, c.Near); Players[1] = Make(1, 1f, false, c.Far); BeginServe(); foreach (var p in Players) p.Position = p.Home;
        }
        PlayerSim Make(int i, float side, bool human, AthleteStats s)
        {
            var l = Config.Level; int r = Config.Round;
            return new PlayerSim(i, side, human, s)
            {
                MaxSpeed = human ? 5.35f * (.55f + .45f * s.Speed / 85f) : l.Speed * (.7f + .3f * s.Speed / 85f) * (1f + .03f * r), Power = (.6f + .4f * s.Power / 85f) * (human ? 1f : l.Power),
                Error = (human ? .2f : l.Error * (1f - .07f * r)) / (s.Control / 85f), Endurance = s.Stamina / 85f
            };
        }
        float Rand(float a, float b) => a + (float)rng.NextDouble() * (b - a);
        float Rand01() => (float)rng.NextDouble();
        float Gauss() => Rand01() + Rand01() + Rand01() + Rand01() - 2f;
        static float Sign(float v) => v < 0f ? -1f : 1f;

        // ---------------------------------------------------------------- serving
        public void BeginServe()
        {
            var s = Players[Rules.Server]; var r = Players[1 - Rules.Server]; ServeSide = (Rules.ServeFromRight ? 1f : -1f) * s.Forward;
            Phase = Phase.Serve; PhaseStart = Time; Flight = null; RallyLength = 0; serveAt = 0f; aimHold = null;
            foreach (var p in Players) { p.Plan = null; p.Intent = null; p.JumpHeight = 0f; p.Jumping = false; p.Lunge = 0f; p.Energy = Math.Min(1f, p.Energy + .1f); }
            s.Home = new Vector3(ServeSide * .55f, 0f, s.Side * 2.55f); r.Home = new Vector3(-ServeSide * .95f, 0f, r.Side * 3.7f); ServeReady?.Invoke();
        }
        void StartServe(ShotKind kind, float aim)
        {
            if (serveAt > 0f) return; var s = Players[Rules.Server]; serveAt = Time + .42f; serveKind = kind; serveAim = aim;
            ServeContact = s.Position + new Vector3(-.06f * s.Forward, .98f * s.BodyScale, .66f * s.Forward); SwingStarted?.Invoke(s.Index, StrokeMode.Serve, serveAt, ServeContact);
        }
        void LaunchServe()
        {
            var s = Players[Rules.Server]; bool high = serveKind == ShotKind.HighServe; float e = s.Error * .55f;
            float tx = -ServeSide * MathX.Clamp(1.25f - serveAim * ServeSide + Gauss() * e, .08f, 2.7f), tz = s.Forward * ((high ? 6.05f : 2.35f) + Gauss() * e * .9f);
            Launch(s, ServeContact, ShotSolver.Solve(ServeContact, tx, tz, serveKind, 0f, Gauss() * e * .1f), serveKind, true);
        }

        // ---------------------------------------------------------------- human input
        public void Press(ShotButton b)
        {
            var p = Players[0]; if (!p.Human) return;
            if (Phase == Phase.Serve) { if (Rules.Server == 0 && Time - PhaseStart > .5f) StartServe(b == ShotButton.Lob ? ShotKind.HighServe : ShotKind.ShortServe, Stick.X); return; }
            if (Phase != Phase.Rally) return; p.Intent = b; p.IntentTime = Time; if (p.Plan != null && p.Plan.SwingStarted) return;
            if (Flight.HitBy == 1) { var c = FindContact(p, Flight, b); if (c != null) Commit(p, c, b); }
        }
        bool StickActive => MathF.Abs(Stick.X) + MathF.Abs(Stick.Y) > .15f;
        /// <summary>Where the near player's shot is aimed right now, for the target marker.</summary>
        public Vector2 HumanTarget(ShotKind k)
        {
            float x = (StickActive ? Stick.X : Sign(-Players[1].Position.X) * .5f) * 2.36f, y = Stick.Y, back = Math.Min(0f, y), z;
            switch (k) { case ShotKind.Clear: case ShotKind.Lift: z = 6.05f + back * 1.3f; break; case ShotKind.Drop: z = 1.65f + y * .55f; break; case ShotKind.Net: z = .85f + Math.Max(0f, y) * .7f; break; default: z = 4.7f + y * 1.3f; break; }
            return new Vector2(x, z);
        }

        // ---------------------------------------------------------------- planning
        /// <summary>Best reachable meeting point on a flight, or null when the shuttle is out of reach.</summary>
        public ContactPlan FindContact(PlayerSim p, Trajectory t, ShotButton want)
        {
            float k = p.BodyScale, speed = p.MaxSpeed * (.78f + .22f * p.Energy), ideal = want == ShotButton.Smash ? 2.9f : 2.55f, top = (want == ShotButton.Smash ? 2.98f : 2.75f) * (.55f + .45f * k); ContactPlan best = null;
            for (int i = Math.Max(0, (int)MathF.Ceiling((Time - t.StartTime) * Trajectory.SampleRate)) + 6; i < t.Points.Count; i += 3)
            {
                Vector3 c = t.Points[i]; if (c.Z * p.Side < .12f || c.Y > top || c.Y < .14f || MathF.Abs(c.Z) > 8.3f) continue;
                float when = t.StartTime + i / Trajectory.SampleRate; var flat = new Vector3(c.X - p.Position.X, 0f, c.Z - p.Position.Z); float d = flat.Length(); Vector3 u = d > .01f ? flat / d : new Vector3(0f, 0f, p.Forward), spot; StrokeMode mode; float lunge = 0f;
                if (c.Y > 1.92f) { spot = new Vector3(c.X - p.Forward * .2f, 0f, c.Z - p.Forward * .3f); mode = StrokeMode.Overhead; }
                else
                {
                    float reach = MathX.Clamp(d, .55f, c.Y < 1f ? 1.12f : .95f); spot = new Vector3(c.X - u.X * reach - p.Forward * .12f, 0f, c.Z - u.Z * reach); if (spot.Z * p.Side < .5f) spot.Z = p.Side * .5f;
                    lunge = MathX.Clamp((1.55f - c.Y) * .9f, .15f, 1f) * MathX.Clamp((d - .4f) * 1.6f, .3f, 1f); mode = (c.X - spot.X) * p.Forward < -.1f ? StrokeMode.Backhand : StrokeMode.Forehand;
                }
                float run = MathX.Hypot(spot.X - p.Position.X, spot.Z - p.Position.Z), need = Math.Max(0f, run - .12f) / speed + Math.Min(.12f, run * .2f), slack = when - Time - need - .07f; if (slack < -.13f) continue;
                float score = Math.Min(c.Y, ideal) * 1.6f - Math.Max(0f, c.Y - ideal) * 2f - (when - Time) * (want == ShotButton.Smash ? .5f : 1.15f) + Math.Min(slack, .25f) * 2f;
                if (best == null || score > best.Score) best = new ContactPlan { Score = score, Time = when, Contact = c, BodySpot = spot, Mode = mode, Jump = mode == StrokeMode.Overhead ? MathX.Clamp(c.Y - 2.36f * k, 0f, .62f) : 0f, Lunge = lunge, Stretch = MathX.Clamp01(-slack * 7f + .1f), Flight = t };
            }
            return best;
        }
        static ShotKind KindFor(ShotButton b, ContactPlan c)
        {
            bool over = c.Mode == StrokeMode.Overhead; if (b == ShotButton.Smash) return over ? ShotKind.Smash : ShotKind.Drive; if (b == ShotButton.Lob) return over ? ShotKind.Clear : ShotKind.Lift;
            return over && MathF.Abs(c.Contact.Z) >= 2.7f ? ShotKind.Drop : ShotKind.Net;
        }
        void Commit(PlayerSim p, ContactPlan c, ShotButton b) { c.Button = b; c.Kind = KindFor(b, c); c.LeadTime = c.Time - Time; p.Plan = c; p.Intent = null; }

        // ---------------------------------------------------------------- striking
        void Strike(PlayerSim p)
        {
            var c = p.Plan; var o = Players[1 - p.Index]; var l = Config.Level; var k = c.Kind; p.Plan = null; float tx, tz;
            if (p.Human) { var a = HumanTarget(k); tx = a.X; tz = a.Y; }
            else
            {
                tx = (Rand01() < l.Smart ? -Sign(o.Position.X == 0f ? Rand(-1f, 1f) : o.Position.X) : Sign(Rand(-1f, 1f))) * Rand(1.1f, 2.2f);
                tz = k == ShotKind.Smash || k == ShotKind.Drive ? Rand(3.6f, 5.6f) : k == ShotKind.Drop ? Rand(1.3f, 2.2f) : k == ShotKind.Net ? Rand(.7f, 1.3f) : Rand(5.6f, 6.2f);
            }
            float late = p.Human ? MathX.Clamp((.34f - c.LeadTime) * 2f, 0f, .6f) : 0f, e = p.Error * (1f + c.Stretch * 1.3f + (1f - p.Energy) * .8f + late); tx += Gauss() * e; tz += Gauss() * e * 1.25f;
            if (k == ShotKind.Net) tx = c.Contact.X + MathX.Clamp(tx - c.Contact.X, -3f, 3f); tx = MathX.Clamp(tx, -3.3f, 3.3f); tz = MathX.Clamp(tz, k == ShotKind.Net ? .4f : .35f, 7.4f);
            float v0 = (54f + 30f * p.Power * (1f - .45f * c.Stretch)) * (c.Jump > .12f ? 1.06f : 1f) * (.86f + .14f * p.Energy), wob = Gauss() * e * (k == ShotKind.Smash ? .3f : k == ShotKind.Drive ? .32f : k == ShotKind.Drop ? .26f : k == ShotKind.Net ? .17f : .1f);
            p.Energy = Math.Max(0f, p.Energy - (k == ShotKind.Smash ? .05f : k == ShotKind.Clear ? .018f : k == ShotKind.Lift ? .016f : .008f) / p.Endurance); if (p.Human) aimHold = Stick;
            Launch(p, c.Contact, ShotSolver.Solve(c.Contact, tx, p.Forward * tz, k, v0, wob), k, false);
        }
        void Launch(PlayerSim p, Vector3 from, Vector3 v, ShotKind kind, bool serve)
        {
            Flight = ShuttlePhysics.Fly(from, v, Time, p.Index); Flight.Kind = kind; Flight.IsServe = serve; Phase = Phase.Rally; RallyLength = serve ? 1 : RallyLength + 1; LastHitTime = Time; LastHitter = p.Index; p.RecoverUntil = Time + .23f; netReported = false;
            var o = Players[1 - p.Index]; o.Plan = null; o.Decided = false; o.ThinkAt = Time + Config.Level.Reaction * Rand(.8f, 1.25f); if (o.Intent.HasValue && Time - o.IntentTime > .9f) o.Intent = null;
            Hit?.Invoke(new HitInfo { Player = p.Index, Kind = kind, Speed = v.Length(), Contact = from, RallyLength = RallyLength });
        }

        // ---------------------------------------------------------------- computer player
        void Decide(PlayerSim p)
        {
            p.Decided = true; var t = Flight; var l = Config.Level; if (t.Net == NetContact.Blocked) return;
            float outBy = Math.Max(MathF.Abs(t.Landing.X) - Court.HalfSingles, MathF.Abs(t.Landing.Z) - Court.HalfLength);
            if ((outBy > .1f && Rand01() < l.Smart * .92f) || (t.IsServe && !MatchRules.InServiceBox(t.Landing, -ServeSide) && Rand01() < l.Smart)) { p.Leave = t; return; }
            var c = FindContact(p, t, ShotButton.Smash) ?? FindContact(p, t, ShotButton.Lob); if (c == null) return;
            float y = c.Contact.Y, z = MathF.Abs(c.Contact.Z), q = Rand01(); bool deep = MathF.Abs(Players[1 - p.Index].Position.Z) > 4.3f; ShotButton b;
            if (c.Mode == StrokeMode.Overhead && y > 2.15f) b = q < (z < 5f ? .62f : .4f) * (.6f + .4f * l.Smart) * (.5f + .5f * p.Energy) ? ShotButton.Smash : q < (deep ? .88f : .7f) ? ShotButton.Drop : ShotButton.Lob;
            else if (z < 2.8f) b = y > 1.5f && q < .6f ? ShotButton.Smash : q < (deep ? .62f : .35f) ? ShotButton.Drop : ShotButton.Lob;
            else b = y > 1.1f && q < .3f ? ShotButton.Smash : q < .55f ? ShotButton.Drop : ShotButton.Lob;
            Commit(p, (b == ShotButton.Smash ? null : FindContact(p, t, b)) ?? c, b);
        }

        // ---------------------------------------------------------------- simulation
        /// <summary>Advances the match. Use steps of 1/60 s or less.</summary>
        public void Step(float dt)
        {
            Time += dt;
            if (Phase == Phase.Serve)
            {
                if (!Players[Rules.Server].Human && serveAt <= 0f && Time - PhaseStart > 1.5f) StartServe(Rand01() < .68f ? ShotKind.ShortServe : ShotKind.HighServe, Rand(-1f, 1f));
                if (serveAt > 0f && Time >= serveAt) { serveAt = 0f; LaunchServe(); }
            }
            else if (Phase == Phase.Rally)
            {
                var p = Players[1 - Flight.HitBy]; if (p.Plan != null && p.Plan.Flight != Flight) p.Plan = null;
                if (Flight.Net != NetContact.Blocked)
                {
                    if (!p.Human) { if (!p.Decided && Time >= p.ThinkAt) Decide(p); else if (p.Decided && p.Plan == null && p.Leave != Flight && Rand01() < .15f) { var c = FindContact(p, Flight, ShotButton.Lob); if (c != null) Commit(p, c, c.Mode != StrokeMode.Overhead && Rand01() < .5f ? ShotButton.Drop : ShotButton.Lob); } }
                    else if (p.Intent.HasValue && p.Plan == null) { var c = FindContact(p, Flight, p.Intent.Value); if (c != null) Commit(p, c, p.Intent.Value); }
                }
                if (Flight.Net != NetContact.None && !netReported && MathF.Abs(Flight.At(Time).Z) < .12f) { netReported = true; NetTouched?.Invoke(); }
                if (p.Plan != null && Time >= p.Plan.Time) Strike(p); else if (Time >= Flight.EndTime) Land();
            }
            foreach (var p in Players) Move(p, dt);
        }
        void Land()
        {
            var t = Flight; int by = t.HitBy; bool own = t.Landing.Z * Players[by].Side > 0f, good = !own && t.Net != NetContact.Blocked && (t.IsServe ? MatchRules.InServiceBox(t.Landing, -ServeSide) : MatchRules.InSingles(t.Landing));
            var why = good ? (t.IsServe ? PointReason.UnreturnedServe : PointReason.InCourt) : t.Net == NetContact.Blocked ? PointReason.NetFault : t.IsServe ? PointReason.ServeFault : PointReason.Out; int w = good ? by : 1 - by;
            Rules.Award(w); Phase = Phase.PointOver; PhaseStart = Time; foreach (var p in Players) { p.Plan = null; p.Intent = null; }
            PointEnded?.Invoke(new PointInfo { Winner = w, Reason = why, RallyLength = RallyLength, LastShot = t.Kind, GameOver = Rules.IsOver });
        }
        void Move(PlayerSim p, float dt)
        {
            if (p.Human && aimHold.HasValue && (Vector2.Distance(Stick, aimHold.Value) > .4f || Stick.Length() < .15f)) aimHold = null; // a stick still held for aiming must not drag the runner
            float top = p.MaxSpeed * (.78f + .22f * p.Energy), accel = 20f; var c = p.Plan; bool incoming = Phase == Phase.Rally && Flight.HitBy != p.Index; Vector3 want = Vector3.Zero;
            Vector3 Go(float x, float z, float v) { var d = new Vector3(x - p.Position.X, 0f, z - p.Position.Z); float l = d.Length(); return l > .04f ? d / l * Math.Min(v, l * 7f) : Vector3.Zero; }
            if (Phase == Phase.Serve) want = Go(p.Home.X, p.Home.Z, 3.2f);
            else if (c != null) { var d = c.BodySpot - p.Position; d.Y = 0f; float l = d.Length(), left = Math.Max(.03f, c.Time - Time - .05f); if (l > .02f) want = d / l * Math.Min(l / left, top * (left < .2f ? 1.5f : 1.05f)); accel = 34f; }
            else if (Phase == Phase.PointOver) { }
            else if (Time < p.RecoverUntil) accel = 12f;
            else if (p.Human && !aimHold.HasValue && Stick.Length() > .15f && !p.Intent.HasValue) want = new Vector3(Stick.X, 0f, Stick.Y) * top;
            else if (incoming && (p.Human ? Config.RunAssist || p.Intent.HasValue : p.Decided && p.Leave != Flight))
            {
                if (p.GuessFlight != Flight || Time > p.GuessAt) { p.Guess = FindContact(p, Flight, ShotButton.Lob); p.GuessFlight = Flight; p.GuessAt = Time + .15f; }
                var g = p.Guess?.BodySpot ?? Flight.Landing; if (Flight.Net != NetContact.Blocked) want = Go(g.X, g.Z, top * (p.Human ? .88f : 1f));
            }
            else if (!p.Human || Config.RunAssist) { bool mine = Flight != null && Flight.HitBy == p.Index; want = Go(mine ? MathX.Clamp(Flight.Landing.X * .16f, -.4f, .4f) : 0f, p.Side * (Flight != null && Flight.Kind == ShotKind.Net ? 2.9f : 3.75f), top * .8f); }
            var dv = want - p.Velocity; float m = dv.Length(); if (m > accel * dt) dv *= accel * dt / m; p.Velocity += dv; p.Position += p.Velocity * dt;
            p.Position.X = MathX.Clamp(p.Position.X, -4f, 4f); float depth = MathX.Clamp(p.Position.Z * p.Side, .45f, 8.4f); if (depth != p.Position.Z * p.Side) { p.Position.Z = depth * p.Side; p.Velocity.Z = 0f; } p.Energy = Math.Max(0f, p.Energy - p.Velocity.Length() * dt * .0035f / p.Endurance);

            if (c != null && c.Jump > .05f) { p.Jumping = true; p.JumpPeak = c.Jump; p.JumpTime = c.Time; }
            if (p.Jumping) { float h = p.JumpPeak - .5f * MathX.Gravity * (Time - p.JumpTime) * (Time - p.JumpTime); if (Time > p.JumpTime && h <= 0f) p.Jumping = false; p.JumpHeight = Math.Max(0f, h); } else p.JumpHeight = 0f;
            float lunge = 0f; if (c != null && c.Mode != StrokeMode.Overhead && c.Time - Time < .34f) { lunge = p.HeldLunge = c.Lunge; p.LungeDirection = MathX.Norm(new Vector3(c.Contact.X - p.Position.X, 0f, c.Contact.Z - p.Position.Z), new Vector3(0f, 0f, p.Forward)); } else if (Time < p.RecoverUntil) lunge = p.HeldLunge; else p.HeldLunge = 0f;
            p.Lunge = MathX.Lerp(p.Lunge, lunge, MathX.Damp(13f, dt)); p.Crouch = MathX.Lerp(p.Crouch, Phase == Phase.PointOver ? .2f : Phase == Phase.Serve && Rules.Server == p.Index ? .15f : c != null && c.Mode == StrokeMode.Overhead ? .45f : 1f, MathX.Damp(7f, dt));
            if (c != null && !c.SwingStarted && Time > c.Time - Strokes.Get(c.Stroke).Prepare - .12f) { c.SwingStarted = true; SwingStarted?.Invoke(p.Index, c.Stroke, c.Time, c.Contact); }
        }
        /// <summary>Shuttle position, including the server's hand before a serve.</summary>
        public Vector3 ShuttlePosition(Vector3 serverHand)
        {
            if (Flight == null) return serveAt > 0f ? Vector3.Lerp(serverHand, ServeContact, MathX.Ease((Time - serveAt + .1f) / .1f)) : serverHand; var p = Flight.At(Time);
            if (Time > Flight.EndTime) { float t = Time - Flight.EndTime; p.Y = .035f + MathF.Abs(MathF.Sin(t * 9f)) * .1f * MathF.Exp(-t * 5f); } return p;
        }
    }
}
