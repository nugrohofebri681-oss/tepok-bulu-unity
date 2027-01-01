using System.Collections.Generic;
using TepokBulu.Core;
using UnityEngine;
using UnityEngine.EventSystems;

namespace TepokBulu
{
    /// <summary>Runs the game flow and connects the engine-free simulation to models, camera, sound and interface.</summary>
    public sealed class MatchDirector : MonoBehaviour
    {
        [Header("Scene")] public BroadcastCamera view; public Hud hud; public SoundBank sound; public ArenaLife arena;
        [Header("Content")] public List<AthleteDefinition> athletes = new List<AthleteDefinition>(); public AthleteDefinition umpire, lineJudge; public GameObject racketPrefab, shuttlePrefab; public Material racketFrame, shuttleCork, shuttleFeather, racketGrip, racketStrings, trailMaterial, markerMaterial;
        [Header("Feel")] [Range(1f, 3f)] public float shuttleScale = 1.8f; public float serveAgainDelay = 1.75f;

        enum State { Menu, Playing, Replay, Paused, Result } State state = State.Menu;
        static readonly string[] Rounds = { "Perempat final", "Semifinal", "Final" };
        GameSettings settings; MatchSim sim; readonly AthleteView[] players = new AthleteView[2]; AthleteView hero; Transform shuttle; TrailRenderer trail; Transform aimMarker, landMarker; Material aimMat, landMat; AthleteDefinition me, foe;
        int roundIndex, longest, smashPoints, sinceReplay; float fastest, clock, resultClock; bool replayWanted, gameOver; PointInfo lastPoint; Quaternion shuttleRot = Quaternion.identity; Vector3 lastShuttle;

        sealed class FrameData { public float Time; public readonly Pose[] Poses = new Pose[AthleteView.SnapshotSize * 2 + 1]; }
        readonly FrameData[] film = new FrameData[300]; int filmStart, filmCount; float replayTime, replayEnd; FrameData Film(int i) => film[(filmStart + i) % film.Length];

        void Start()
        {
            settings = GameSettings.Load(); hud.Build(); if (!EventSystem.current) new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule)); hud.Shot += b => { if (state == State.Playing) { sim.Stick = Stick(); sim.Press(b); } }; hud.PausePressed += Pause; hud.SkipReplay += EndReplay; sound.SetMuted(settings.muted);
            for (int i = 0; i < film.Length; i++) film[i] = new FrameData();
            shuttle = Instantiate(shuttlePrefab, transform).transform; shuttle.name = "Shuttle"; Paint(shuttle, "Cork", shuttleCork); Paint(shuttle, "Feathers", shuttleFeather); trail = shuttle.gameObject.AddComponent<TrailRenderer>(); trail.time = .16f; trail.startWidth = .07f; trail.endWidth = 0f; trail.minVertexDistance = .05f; trail.sharedMaterial = trailMaterial; trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            aimMarker = Ring("Aim", .2f, .27f, out aimMat); landMarker = Ring("Landing", .13f, .18f, out landMat);
            if (umpire) Official(umpire, new Vector3(4.15f, 1.47f, 0), -90); if (lineJudge) { Official(lineJudge, new Vector3(-4.5f, .46f, -7.6f), 90); Official(lineJudge, new Vector3(4.5f, .46f, 7.6f), -90); } ToMenu();
        }
        void Official(AthleteDefinition d, Vector3 seat, float yawDegrees) { var v = AthleteView.Create(d, racketPrefab, null, yawDegrees * Mathf.Deg2Rad, transform); v.Sit(seat, yawDegrees * Mathf.Deg2Rad); }
        static void Paint(Transform root, string part, Material m) { if (m) foreach (var r in root.GetComponentsInChildren<Renderer>()) if (r.name.StartsWith(part)) r.sharedMaterial = m; }
        AthleteView Spawn(AthleteDefinition d, float yaw) { var v = AthleteView.Create(d, racketPrefab, racketFrame, yaw, transform); Paint(v.Racket, "Grip", racketGrip); Paint(v.Racket, "Strings", racketStrings); v.Pose.Footstep += sound.Step; return v; }
        Transform Ring(string n, float r0, float r1, out Material mat)
        {
            const int k = 48; var v = new Vector3[k * 2]; var t = new int[k * 6]; for (int i = 0; i < k; i++) { float a = i * Mathf.PI * 2 / k; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v[i * 2] = d * r0; v[i * 2 + 1] = d * r1; int j = (i + 1) % k; t[i * 6] = i * 2; t[i * 6 + 1] = j * 2; t[i * 6 + 2] = i * 2 + 1; t[i * 6 + 3] = i * 2 + 1; t[i * 6 + 4] = j * 2; t[i * 6 + 5] = j * 2 + 1; }
            var m = new Mesh { vertices = v, triangles = t }; m.RecalculateNormals(); m.RecalculateBounds(); var g = new GameObject(n, typeof(MeshFilter), typeof(MeshRenderer)); g.transform.SetParent(transform, false); g.GetComponent<MeshFilter>().sharedMesh = m; mat = new Material(markerMaterial); var r = g.GetComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; g.SetActive(false); return g.transform;
        }

        // ------------------------------------------------------------ flow
        List<AthleteDefinition> Team => athletes.FindAll(a => a && !a.rival);
        AthleteDefinition Chosen { get { var l = Team.FindAll(a => a.female == settings.female); return l[Mathf.Clamp(settings.athlete, 0, l.Count - 1)]; } }
        void ToMenu() { state = State.Menu; sim = null; DestroyPlayers(); ShowHero(); roundIndex = 0; hud.ShowMenu(Team, settings, ShowHero, StartMatch); shuttle.gameObject.SetActive(false); aimMarker.gameObject.SetActive(false); landMarker.gameObject.SetActive(false); view.Cut(); }
        void ShowHero() { if (hero) Destroy(hero.gameObject); hero = Spawn(Chosen, Mathf.PI); var p = hero.Pose; p.Crouch = .08f; p.LookAt = new System.Numerics.Vector3(0, 1.5f, -9); p.Teleport(new System.Numerics.Vector3(0, 0, -3)); p.Play(Strokes.Idle, 0); for (int i = 0; i < 40; i++) p.Update(1f / 60f, i / 60f); hero.Apply(); }
        void DestroyPlayers() { for (int i = 0; i < 2; i++) if (players[i]) { Destroy(players[i].gameObject); players[i] = null; } }

        void StartMatch()
        {
            if (hero) { Destroy(hero.gameObject); hero = null; } DestroyPlayers(); me = Chosen; var rivals = athletes.FindAll(a => a && a.rival && a.female == me.female); foe = settings.tournament ? rivals[Mathf.Min(roundIndex, rivals.Count - 1)] : rivals[Random.Range(0, rivals.Count)];
            sim = new MatchSim(new MatchConfig { Near = me.Stats, Far = foe.Stats, Level = AiLevel.All[settings.level], Target = settings.points, Seed = System.Environment.TickCount, Round = settings.tournament ? roundIndex : 0, FirstServer = Random.Range(0, 2), RunAssist = settings.runAssist });
            players[0] = Spawn(me, 0f); players[1] = Spawn(foe, Mathf.PI); for (int i = 0; i < 2; i++) players[i].Pose.Teleport(sim.Players[i].Position);
            sim.SwingStarted += (i, m, t, c) => players[i].Pose.Swing(m, t, c); sim.Hit += OnHit; sim.PointEnded += OnPoint; sim.NetTouched += () => { arena.TouchNet(); sound.Net(); }; sim.ServeReady += OnServeReady;
            fastest = longest = smashPoints = 0; sinceReplay = 9; gameOver = replayWanted = false; filmCount = 0; string title = settings.tournament ? Rounds[roundIndex] : "Tanding cepat"; hud.ShowMatch(me, foe, $"{title}, sampai {settings.points}"); state = State.Playing; OnServeReady(); hud.Call(settings.tournament ? title : "Mulai!", $"{me.displayName} lawan {foe.displayName}", 1.8f); shuttle.gameObject.SetActive(true); trail.Clear(); view.Cut();
        }
        void OnServeReady()
        {
            var r = sim.Rules; bool mine = r.Server == 0; hud.SetScore(r.Score[0], r.Score[1], r.Server); hud.SetServeControls(mine); foreach (var p in players) p.Pose.Stop();
            hud.Tip(mine ? "Giliranmu servis. Arahkan dengan stik, lalu pilih pendek atau panjang." : r.Score[0] + r.Score[1] < 3 ? "Saat kok datang, tekan tombol pukulan lebih awal dan tahan stik ke arah sasaran." : "");
        }
        static string Name(ShotKind k) { switch (k) { case ShotKind.Smash: return "Smes"; case ShotKind.Drive: return "Drive"; case ShotKind.Clear: return "Lob"; case ShotKind.Lift: return "Lob bawah"; case ShotKind.Drop: return "Dropshot"; case ShotKind.Net: return "Netting"; default: return null; } }
        void OnHit(HitInfo h)
        {
            sound.Hit(h.Speed * (h.Kind == ShotKind.ShortServe || h.Kind == ShotKind.HighServe ? .5f : 1f)); trail.Clear(); hud.SetServeControls(false); if (h.RallyLength == 1) hud.Tip("");
            if (h.Kind == ShotKind.Smash) { int km = Mathf.RoundToInt(h.Speed * 3.6f); hud.ShotCall($"Smes {km} km/jam"); if (h.Player == 0) fastest = Mathf.Max(fastest, km); view.Shake(.05f + .05f * h.Speed / 85f); arena.Cheer(.18f); } else if (h.Player == 0 && Name(h.Kind) != null) hud.ShotCall(Name(h.Kind));
        }
        void OnPoint(PointInfo p)
        {
            lastPoint = p; sound.Floor(); longest = Mathf.Max(longest, p.RallyLength); gameOver = p.GameOver; bool good = p.Reason == PointReason.InCourt; if (p.Winner == 0 && good && p.LastShot == ShotKind.Smash) smashPoints++; var s = sim.Rules; hud.SetScore(s.Score[0], s.Score[1], s.Server);
            string why = p.Reason == PointReason.InCourt ? "Masuk" : p.Reason == PointReason.UnreturnedServe ? "Servis tak terjangkau" : p.Reason == PointReason.NetFault ? "Menyangkut di net" : p.Reason == PointReason.ServeFault ? "Servis salah" : "Keluar"; if (p.RallyLength > 7) why += $", reli {p.RallyLength} pukulan"; int gp = s.GamePoint; if (gp >= 0) why += ". Poin penentuan " + (gp == 0 ? me : foe).FirstName; hud.Call(p.GameOver ? "Selesai!" : $"{s.Score[0]} - {s.Score[1]}", why, 1.5f);
            float big = Mathf.Clamp01(.3f + p.RallyLength * .05f + (good && p.LastShot == ShotKind.Smash ? .25f : 0) + (p.GameOver ? .5f : 0)) * (p.Winner == 0 ? 1f : .55f); arena.Cheer(big * 1.5f); sound.Cheer(big); players[p.Winner].Pose.Play(Strokes.Win, sim.Time + .25f); players[1 - p.Winner].Pose.Play(Strokes.Lose, sim.Time + .25f); sinceReplay++; replayWanted = good && (p.LastShot == ShotKind.Smash || p.RallyLength > 9 || p.GameOver) && sinceReplay > 2;
        }
        void Finish()
        {
            state = State.Result; resultClock = sim.Time; var s = sim.Rules; bool win = s.Winner == 0, cup = settings.tournament, last = roundIndex >= Rounds.Length - 1, champion = win && cup && last; if (champion) { arena.Cheer(2); sound.Cheer(1); } string next = cup && win && !last ? "Lanjut ke " + Rounds[roundIndex + 1].ToLowerInvariant() : champion ? "Turnamen baru" : "Main lagi";
            hud.Dialog(champion ? "Juara!" : win ? "Menang!" : "Kalah", $"{s.Score[0]} - {s.Score[1]}", $"Smes tercepat {(fastest > 0 ? fastest + " km/jam" : "belum ada")}. Poin dari smes {smashPoints}. Reli terpanjang {longest} pukulan.", (next, () => { if (cup && win) roundIndex = last ? 0 : roundIndex + 1; StartMatch(); }), ("Menu utama", ToMenu));
        }
        void Pause()
        {
            if (state != State.Playing) return; state = State.Paused; void Show() => hud.Dialog("Jeda", null, "Smes menyerang kok tinggi, lob mendorong lawan ke belakang, drop menjatuhkan kok di depan net. Stamina yang habis membuat lari dan smes melemah.", ("Lanjut main", () => { hud.HideDialog(); state = State.Playing; }), (settings.muted ? "Nyalakan suara" : "Matikan suara", () => { settings.muted = !settings.muted; settings.Save(); sound.SetMuted(settings.muted); Show(); }), ("Keluar ke menu", ToMenu)); Show();
        }
        void OnApplicationPause(bool p) { if (p && hud && settings != null) Pause(); }

        // ------------------------------------------------------------ input
        System.Numerics.Vector2 Stick()
        {
            var v = hud.Stick.Value; var k = new Vector2((Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow) ? 1 : 0) - (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow) ? 1 : 0), (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow) ? 1 : 0) - (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow) ? 1 : 0)); if (k != Vector2.zero) v = k.normalized; return new System.Numerics.Vector2(v.x, v.y);
        }
        void Keys() { if (Input.GetKeyDown(KeyCode.J)) sim.Press(ShotButton.Smash); if (Input.GetKeyDown(KeyCode.K)) sim.Press(ShotButton.Lob); if (Input.GetKeyDown(KeyCode.L)) sim.Press(ShotButton.Drop); if (Input.GetKeyDown(KeyCode.Escape)) Pause(); }

        // ------------------------------------------------------------ frame
        void Update()
        {
            float dt = Mathf.Min(Time.deltaTime, .05f); clock += dt; if (state == State.Menu) { if (hero) { hero.Pose.Update(dt, clock + 1f); hero.Apply(); } view.Menu(clock); return; }
            if (state == State.Playing)
            {
                sim.Stick = Stick(); Keys(); if (state != State.Playing) return; float left = dt * AiLevel.All[settings.level].TimeScale; while (left > 1e-5f) { float s = Mathf.Min(left, 1f / 60f); sim.Step(s); Animate(s); left -= s; } Shuttle(dt); Record(); for (int i = 0; i < 2; i++) { players[i].Apply(); hud.SetEnergy(i, sim.Players[i].Energy); } Markers();
                if (sim.Phase == Phase.PointOver && sim.Time - sim.PhaseStart > serveAgainDelay) { if (replayWanted && filmCount > 40) BeginReplay(); else if (gameOver) Finish(); else sim.BeginServe(); }
            }
            else if (state == State.Replay) { RunReplay(dt); return; } if (state == State.Result) { resultClock += dt; for (int i = 0; i < 2; i++) { players[i].Pose.Update(dt, resultClock); players[i].Apply(); } }
            view.Play(sim.Players[0].Position.X, shuttle.position.x, dt);
        }
        void Animate(float dt)
        {
            for (int i = 0; i < 2; i++) { var p = sim.Players[i]; var a = players[i].Pose; a.Root = p.Position; a.Velocity = p.Velocity; a.JumpHeight = p.JumpHeight; a.Lunge = p.Lunge; a.LungeDirection = p.LungeDirection; a.Crouch = p.Crouch; a.LookAt = shuttle.position.N(); a.Update(dt, sim.Time); }
        }
        void Shuttle(float dt)
        {
            int server = sim.Rules.Server; var h = players[server].Pose; var hand = h.Position[(int)Bone.LeftHand]; float f = sim.Players[server].Forward; hand += new System.Numerics.Vector3(-.01f * f, .02f, .09f * f); var p = sim.ShuttlePosition(hand).U(); var v = sim.Flight == null ? new Vector3(0, -1, .5f * f) : (sim.Flight.At(sim.Time + .012f) - sim.Flight.At(sim.Time)).U(); if (v.sqrMagnitude > 1e-9f) shuttleRot = Quaternion.Slerp(shuttleRot, Quaternion.FromToRotation(Vector3.up, v), 1f - Mathf.Exp(-28f * dt)); shuttle.SetPositionAndRotation(p, shuttleRot); shuttle.localScale = Vector3.one * shuttleScale; trail.emitting = sim.Phase == Phase.Rally; trail.widthMultiplier = Mathf.InverseLerp(6f, 40f, (p - lastShuttle).magnitude / Mathf.Max(dt, .001f)); lastShuttle = p;
        }
        void Markers()
        {
            var p = sim.Players[0]; bool incoming = sim.Phase == Phase.Rally && sim.Flight.HitBy == 1 && sim.Flight.Net != NetContact.Blocked; landMarker.gameObject.SetActive(incoming); aimMarker.gameObject.SetActive(incoming && p.Plan != null); if (!incoming) return; var c = p.Plan != null ? p.Plan.Contact : sim.Flight.Landing; float t = (p.Plan != null ? p.Plan.Time : sim.Flight.EndTime) - sim.Time; landMarker.position = new Vector3(c.X, .014f, c.Z); landMarker.localScale = Vector3.one * (1f + Mathf.Clamp(t, 0, 1.2f) * 1.4f); landMat.SetColor("_BaseColor", p.Plan != null ? Color.white : new Color(1f, .82f, .24f)); if (p.Plan == null) return; var a = sim.HumanTarget(p.Plan.Kind); aimMarker.position = new Vector3(a.X, .014f, a.Y); aimMat.SetColor("_BaseColor", p.Plan.Kind == ShotKind.Smash ? new Color(1f, .2f, .27f) : Color.white);
        }

        // ------------------------------------------------------------ replay
        void Record() { if (sim.Phase == Phase.Serve) { filmCount = 0; return; } FrameData f; if (filmCount < film.Length) f = Film(filmCount++); else { f = Film(0); filmStart = (filmStart + 1) % film.Length; } f.Time = sim.Time; for (int i = 0; i < 2; i++) players[i].Save(f.Poses, i * AthleteView.SnapshotSize); f.Poses[f.Poses.Length - 1] = new Pose(shuttle.position, shuttle.rotation); }
        void BeginReplay() { state = State.Replay; replayWanted = false; sinceReplay = 0; replayTime = Mathf.Max(Film(0).Time, sim.LastHitTime - .75f); replayEnd = sim.PhaseStart + .55f; hud.ShowReplay(true); aimMarker.gameObject.SetActive(false); landMarker.gameObject.SetActive(false); trail.Clear(); shuttle.localScale = Vector3.one * 1.2f; view.Cut(); }
        void RunReplay(float dt)
        {
            float d = replayTime - sim.LastHitTime; replayTime += dt * (d > -.25f && d < .12f ? .16f : .42f); int i = 1; while (i < filmCount && Film(i).Time <= replayTime) i++; if (i >= filmCount || replayTime > replayEnd) { EndReplay(); return; } FrameData a = Film(i - 1), b = Film(i); float t = Mathf.InverseLerp(a.Time, b.Time, replayTime); for (int n = 0; n < 2; n++) players[n].Load(a.Poses, b.Poses, t, n * AthleteView.SnapshotSize); int z = a.Poses.Length - 1; shuttle.SetPositionAndRotation(Vector3.Lerp(a.Poses[z].position, b.Poses[z].position, t), Quaternion.Slerp(a.Poses[z].rotation, b.Poses[z].rotation, t));
            view.Replay(sim.Flight.Points[0].U(), sim.Players[sim.LastHitter].Forward, shuttle.position, replayTime - sim.LastHitTime - .03f, dt);
        }
        void EndReplay() { if (state != State.Replay) return; hud.ShowReplay(false); trail.Clear(); view.Cut(); state = State.Playing; if (gameOver) Finish(); else sim.BeginServe(); }
    }
}
