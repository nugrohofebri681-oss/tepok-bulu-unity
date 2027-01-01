using System;
using System.Collections.Generic;
using System.Numerics;
using NUnit.Framework;
using TepokBulu.Core;

public class CoreTests
{
    static readonly AthleteStats Average = new AthleteStats(85, 85, 85, 85, 1.8f);

    [Test] public void FallingShuttleReachesTerminalSpeed()
    {
        var t = ShuttlePhysics.Fly(new Vector3(0, 30, 3), Vector3.Zero, 0, 0); int n = t.Points.Count;
        Assert.That((t.Points[n - 13].Y - t.Points[n - 1].Y) / .1f, Is.EqualTo(ShuttlePhysics.TerminalSpeed).Within(.1f));
    }
    [TestCase(ShotKind.Clear, 2.5f, -5.5f, 6f)] [TestCase(ShotKind.Lift, .4f, -1.8f, 6f)] [TestCase(ShotKind.Drop, 2.5f, -5f, 1.7f)] [TestCase(ShotKind.Net, .9f, -1.2f, .9f)] [TestCase(ShotKind.Drive, 1.4f, -3f, 5f)] [TestCase(ShotKind.ShortServe, .98f, -1.9f, 2.35f)] [TestCase(ShotKind.HighServe, .98f, -1.9f, 6.05f)]
    public void ShotsLandOnTargetAndClearTheNet(ShotKind k, float y, float z, float tz)
    {
        var c = new Vector3(.5f, y, z); var t = ShuttlePhysics.Fly(c, ShotSolver.Solve(c, -1.2f, tz, k), 0, 0);
        Assert.That(t.Net, Is.EqualTo(NetContact.None)); Assert.That(t.Landing.X, Is.EqualTo(-1.2f).Within(.12f)); Assert.That(t.Landing.Z, Is.EqualTo(tz).Within(.12f));
    }
    [Test] public void SmashIsFastAndStaysIn()
    {
        var c = new Vector3(0, 2.85f, -4.5f); var t = ShuttlePhysics.Fly(c, ShotSolver.Solve(c, 1.5f, 4.7f, ShotKind.Smash, 84f), 0, 0);
        Assert.That(t.Net, Is.EqualTo(NetContact.None)); Assert.That(MatchRules.InSingles(t.Landing)); Assert.That(t.LaunchSpeed * 3.6f, Is.GreaterThan(280f)); Assert.That(t.EndTime, Is.LessThan(.8f));
    }
    [Test] public void LowBallIsStoppedByTheNet() => Assert.That(ShuttlePhysics.Fly(new Vector3(0, 1.2f, -2), new Vector3(0, 0, 15), 0, 0).Net, Is.EqualTo(NetContact.Blocked));

    [Test] public void ScoringFollowsBwfRules()
    {
        var r = new MatchRules(21, 0); r.Restore(20, 20, 0); r.Award(0); Assert.That(r.IsOver, Is.False); Assert.That(r.GamePoint, Is.EqualTo(0)); r.Award(0); Assert.That(r.IsOver); Assert.That(r.Winner, Is.EqualTo(0));
        r = new MatchRules(21, 0); r.Restore(29, 29, 1); Assert.That(r.IsOver, Is.False); r.Award(1); Assert.That(r.IsOver); Assert.That(r.Server, Is.EqualTo(1));
        r = new MatchRules(21, 0); Assert.That(r.ServeFromRight); r.Award(0); Assert.That(r.ServeFromRight, Is.False);
    }
    [Test] public void ServiceBoxIsDiagonalAndBeyondTheShortLine()
    {
        Assert.That(MatchRules.InServiceBox(new Vector3(-1, 0, 3), -1)); Assert.That(MatchRules.InServiceBox(new Vector3(1, 0, 3), -1), Is.False); Assert.That(MatchRules.InServiceBox(new Vector3(-1, 0, 1.7f), -1), Is.False);
    }

    static MatchSim Play(int level, int seed, out List<HitInfo> hits, bool human = false, Action<MatchSim> each = null, float limit = 2400f)
    {
        var s = new MatchSim(new MatchConfig { Near = Average, Far = Average, Level = AiLevel.All[level], Target = 11, Seed = seed, NearIsHuman = human }); var list = new List<HitInfo>(); s.Hit += list.Add;
        while (!s.Rules.IsOver && s.Time < limit) { each?.Invoke(s); s.Step(1f / 60f); if (s.Phase == Phase.PointOver && s.Time - s.PhaseStart > 1f && !s.Rules.IsOver) s.BeginServe(); }
        hits = list; return s;
    }
    [Test] public void ComputerMatchesFinishAtEveryLevel([Values(0, 1, 2)] int level)
    {
        for (int seed = 1; seed <= 4; seed++) { var s = Play(level, seed, out var h); Assert.That(s.Rules.IsOver, "level " + level + " seed " + seed + " " + s.Rules.Score[0] + "-" + s.Rules.Score[1]); Assert.That(h.Exists(x => x.Kind == ShotKind.Smash)); }
    }
    [Test] public void SameSeedGivesTheSameMatch() { Play(1, 7, out var a); Play(1, 7, out var b); Assert.That(a.Count, Is.EqualTo(b.Count)); Assert.That(a[a.Count - 1].Contact, Is.EqualTo(b[b.Count - 1].Contact)); }
    [Test] public void HarderLevelsBeatTheSameSimpleHuman()
    {
        float Share(int level) { int me = 0, all = 0; for (int seed = 1; seed <= 4; seed++) { var r = new Random(seed); Trajectory seen = null; var s = Play(level, seed, out _, true, m => { if (m.Phase == Phase.Serve) { if (r.NextDouble() < .05) m.Press(ShotButton.Lob); } else if (m.Phase == Phase.Rally && m.Flight.HitBy == 1 && m.Flight != seen && m.Time - m.Flight.StartTime > .22f) { seen = m.Flight; m.Stick = new Vector2((float)r.NextDouble() * 1.6f - .8f, 0); m.Press((ShotButton)r.Next(3)); } else if (m.Phase == Phase.Rally && m.Flight.HitBy == 0) m.Stick = Vector2.Zero; }); me += s.Rules.Score[0]; all += s.Rules.Score[0] + s.Rules.Score[1]; } return me / (float)all; }
        float easy = Share(0), hard = Share(2); TestContext.WriteLine($"points won: {easy:P0} vs Pemula, {hard:P0} vs Dunia"); Assert.That(easy, Is.GreaterThan(.5f)); Assert.That(hard, Is.LessThan(easy - .2f));
    }

    [Test] public void RacketMeetsTheShuttleInRealMatches()
    {
        var gaps = new List<float>(); var poses = new AthletePose[2]; MatchSim cur = null;
        Play(1, 3, out _, false, m =>
        {
            if (cur == null) { cur = m; for (int i = 0; i < 2; i++) { int n = i; poses[i] = new AthletePose(false, 1.8f, i == 0 ? 0f : MathF.PI); poses[i].Teleport(m.Players[i].Position); } m.SwingStarted += (i, mode, t, c) => poses[i].Swing(mode, t, c); m.Hit += h => { poses[h.Player].Root = m.Players[h.Player].Position; gaps.Add(Vector3.Distance(poses[h.Player].RacketHeadPosition, h.Contact)); }; }
            for (int i = 0; i < 2; i++) { var p = m.Players[i]; var a = poses[i]; a.Root = p.Position; a.Velocity = p.Velocity; a.JumpHeight = p.JumpHeight; a.Lunge = p.Lunge; a.LungeDirection = p.LungeDirection; a.Crouch = p.Crouch; a.Update(1f / 60f, m.Time); foreach (var q in a.Position) Assert.That(float.IsFinite(q.X + q.Y + q.Z)); }
        });
        gaps.Sort(); TestContext.WriteLine($"racket to shuttle at contact: median {gaps[gaps.Count / 2] * 100:F1} cm, 90% within {gaps[gaps.Count * 9 / 10] * 100:F1} cm, {gaps.Count} hits"); Assert.That(gaps[gaps.Count / 2], Is.LessThan(.12f)); Assert.That(gaps[gaps.Count * 9 / 10], Is.LessThan(.35f));
    }
    [Test] public void LimbsKeepTheirLength()
    {
        var a = new AthletePose(false, 1.8f, 0); a.Teleport(Vector3.Zero); a.Lunge = 1f; a.LungeDirection = Vector3.Normalize(new Vector3(1, 0, 1)); a.Swing(StrokeMode.Forehand, .4f, new Vector3(.8f, .4f, .8f));
        for (int i = 0; i < 60; i++) { a.Update(1f / 60f, i / 60f); float L(Bone x, Bone y) => Vector3.Distance(a.Position[(int)x], a.Position[(int)y]); Assert.That(L(Bone.RightUpperArm, Bone.RightLowerArm), Is.EqualTo(RestRig.UpperArm).Within(.002f)); Assert.That(L(Bone.RightLowerArm, Bone.RightHand), Is.EqualTo(RestRig.Forearm).Within(.01f)); Assert.That(L(Bone.LeftUpperLeg, Bone.LeftLowerLeg), Is.EqualTo(RestRig.Thigh).Within(.002f)); }
    }
}
