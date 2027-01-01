using System;
using System.Collections.Generic;
using TepokBulu.Core;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace TepokBulu
{
    /// <summary>Stick and buttons report through these small handlers, so several fingers work at once.</summary>
    public sealed class TouchStick : MonoBehaviour, IPointerDownHandler, IDragHandler, IPointerUpHandler
    {
        public RectTransform ring, knob; public float radius = 110f; public Vector2 Value { get; private set; } Vector2 home, origin; int finger = int.MinValue;
        void Start() { home = ring.anchoredPosition; }
        Vector2 Local(PointerEventData e) { RectTransformUtility.ScreenPointToLocalPointInRectangle((RectTransform)transform, e.position, e.pressEventCamera, out var p); return p - ((RectTransform)transform).rect.min; }
        public void OnPointerDown(PointerEventData e) { if (finger != int.MinValue) return; finger = e.pointerId; origin = Local(e); ring.anchoredPosition = origin; OnDrag(e); }
        public void OnDrag(PointerEventData e) { if (e.pointerId != finger) return; Value = Vector2.ClampMagnitude((Local(e) - origin) / radius, 1f); knob.anchoredPosition = Value * radius * .75f; }
        public void OnPointerUp(PointerEventData e) { if (e.pointerId == finger) Release(); }
        public void Release() { finger = int.MinValue; Value = Vector2.zero; knob.anchoredPosition = Vector2.zero; ring.anchoredPosition = home; }
        void OnDisable() { if (finger != int.MinValue) Release(); }
    }
    public sealed class PressButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
    {
        public Action pressed; public void OnPointerDown(PointerEventData e) { transform.localScale = Vector3.one * .92f; pressed?.Invoke(); } public void OnPointerUp(PointerEventData e) => transform.localScale = Vector3.one; void OnDisable() => transform.localScale = Vector3.one;
    }

    /// <summary>Whole interface, laid out in code for a 1920 x 1080 landscape reference.</summary>
    public sealed class Hud : MonoBehaviour
    {
        public Font titleFont, bodyFont; public Sprite circle;
        static readonly Color Red = new Color32(200, 16, 31, 255), Ink = new Color32(23, 17, 15, 255), Paper = new Color32(251, 250, 247, 255), Soft = new Color32(236, 231, 223, 255), Muted = new Color32(102, 92, 87, 255);
        public TouchStick Stick { get; private set; } public event Action<ShotButton> Shot; public event Action PausePressed, SkipReplay;
        RectTransform root, play, tipPlate, menu, dialog, replay, controls; Text[] names = new Text[2], points = new Text[2]; Image[] serving = new Image[2], energy = new Image[2], stripe = new Image[2]; Text round, call, callSub, shot, tip, smashLabel, lobLabel; GameObject dropButton; CanvasGroup callGroup, shotGroup; float callUntil, shotUntil; bool servingLabels;

        // ------------------------------------------------------------ small builders
        RectTransform Box(string n, Transform p, Color? c, Vector2 min, Vector2 max, Vector2 offMin, Vector2 offMax, Sprite s = null)
        {
            var g = new GameObject(n, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(p, false); r.anchorMin = min; r.anchorMax = max; r.offsetMin = offMin; r.offsetMax = offMax; if (c.HasValue) { var i = g.AddComponent<Image>(); i.color = c.Value; i.sprite = s; i.raycastTarget = false; } return r;
        }
        RectTransform At(string n, Transform p, Color? c, Vector2 anchor, Vector2 pos, Vector2 size, Sprite s = null) { var r = Box(n, p, c, anchor, anchor, Vector2.zero, Vector2.zero, s); r.pivot = anchor; r.anchoredPosition = pos; r.sizeDelta = size; return r; }
        Text Label(Transform p, string t, int size, Color c, TextAnchor a, bool title = false) { var r = Box("Text", p, null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var x = r.gameObject.AddComponent<Text>(); x.font = title ? titleFont : bodyFont; x.fontSize = size; x.color = c; x.alignment = a; x.text = t; x.raycastTarget = false; x.horizontalOverflow = HorizontalWrapMode.Wrap; x.verticalOverflow = VerticalWrapMode.Overflow; return x; }
        static RectTransform Fixed(RectTransform r, float h) { var l = r.gameObject.AddComponent<LayoutElement>(); l.preferredHeight = l.minHeight = h; return r; }
        RectTransform Item(Transform p, float h, Color? c = null) => Fixed(Box("Item", p, c, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero), h);
        Button Click(RectTransform r, Action a) { var i = r.GetComponent<Image>(); i.raycastTarget = true; var b = r.gameObject.AddComponent<Button>(); b.targetGraphic = i; b.onClick.AddListener(() => a()); return b; }
        static void Clear(Transform t) { for (int i = t.childCount - 1; i >= 0; i--) { var c = t.GetChild(i).gameObject; c.SetActive(false); Destroy(c); } }
        static void Column(RectTransform r, int pad, float gap) { var v = r.gameObject.AddComponent<VerticalLayoutGroup>(); v.padding = new RectOffset(pad, pad, pad, pad); v.spacing = gap; v.childControlHeight = v.childControlWidth = v.childForceExpandWidth = true; v.childForceExpandHeight = false; }

        public void Build()
        {
            var c = gameObject.AddComponent<Canvas>(); c.renderMode = RenderMode.ScreenSpaceOverlay; var s = gameObject.AddComponent<CanvasScaler>(); s.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize; s.referenceResolution = new Vector2(1920, 1080); s.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight; s.matchWidthOrHeight = 1f; gameObject.AddComponent<GraphicRaycaster>();
            root = Box("Safe", transform, null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var sa = Screen.safeArea; if (Screen.width > 0 && Screen.height > 0) { root.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height); root.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height); }
            BuildPlay(); menu = Box("Menu", root, Paper, Vector2.zero, new Vector2(0, 1), Vector2.zero, new Vector2(760, 0)); menu.GetComponent<Image>().raycastTarget = true; Column(menu, 30, 11); dialog = Box("Dialog", root, new Color(.05f, .04f, .05f, .74f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); dialog.GetComponent<Image>().raycastTarget = true; dialog.gameObject.SetActive(false); play.gameObject.SetActive(false);
        }
        void BuildPlay()
        {
            play = Box("Play", root, null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var tl = new Vector2(0, 1); var bug = At("Score", play, Paper, tl, new Vector2(36, -30), new Vector2(470, 186));
            for (int i = 0; i < 2; i++)
            {
                var row = At("Row", bug, null, tl, new Vector2(0, -74 * i), new Vector2(470, 74)); stripe[i] = At("Stripe", row, Red, tl, Vector2.zero, new Vector2(12, 74)).GetComponent<Image>(); var n = At("Name", row, null, tl, new Vector2(30, -4), new Vector2(300, 52)); names[i] = Label(n, "", 31, Ink, TextAnchor.MiddleLeft);
                At("Track", row, Soft, tl, new Vector2(30, -58), new Vector2(320, 7)); var e = At("Energy", row, new Color32(26, 138, 92, 255), tl, new Vector2(30, -58), new Vector2(320, 7)); energy[i] = e.GetComponent<Image>(); serving[i] = At("Serve", row, Red, tl, new Vector2(332, -22), new Vector2(18, 18), circle).GetComponent<Image>(); var b = At("Points", row, Ink, tl, new Vector2(370, 0), new Vector2(100, 74)); points[i] = Label(b, "0", 62, Color.white, TextAnchor.MiddleCenter, true);
            }
            var rd = At("Round", bug, Red, tl, new Vector2(0, -148), new Vector2(470, 38)); round = Label(rd, "", 24, Color.white, TextAnchor.MiddleLeft); round.rectTransform.offsetMin = new Vector2(16, 0);
            var pz = At("Pause", play, Paper, Vector2.one, new Vector2(-36, -30), new Vector2(92, 92)); Click(pz, () => PausePressed?.Invoke()); foreach (int x in new[] { -12, 12 }) At("Bar", pz, Ink, new Vector2(.5f, .5f), new Vector2(x, 0), new Vector2(11, 34));
            var mid = new Vector2(.5f, 1); var sh = At("Shot", play, null, mid, new Vector2(0, -150), new Vector2(1000, 90)); shotGroup = sh.gameObject.AddComponent<CanvasGroup>(); shotGroup.alpha = 0; shot = Label(sh, "", 72, Color.white, TextAnchor.MiddleCenter, true); Shade(shot);
            var cl = At("Call", play, null, mid, new Vector2(0, -24), new Vector2(1300, 200)); callGroup = cl.gameObject.AddComponent<CanvasGroup>(); callGroup.alpha = 0; var plate = At("Plate", cl, Red, mid, Vector2.zero, new Vector2(560, 136)); call = Label(plate, "", 118, Color.white, TextAnchor.MiddleCenter, true); var su = At("Sub", cl, Ink, mid, new Vector2(0, -136), new Vector2(1300, 56)); callSub = Label(su, "", 30, Color.white, TextAnchor.MiddleCenter);
            tipPlate = At("Tip", play, new Color(.09f, .067f, .06f, .86f), new Vector2(.5f, 0), new Vector2(0, 26), new Vector2(900, 62)); tip = Label(tipPlate, "", 28, Color.white, TextAnchor.MiddleCenter); tipPlate.gameObject.SetActive(false);
            controls = Box("Controls", play, null, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero); var zone = Box("StickZone", controls, new Color(0, 0, 0, 0), Vector2.zero, new Vector2(.45f, .72f), Vector2.zero, Vector2.zero); zone.GetComponent<Image>().raycastTarget = true; Stick = zone.gameObject.AddComponent<TouchStick>();
            var ring = Box("Ring", zone, new Color(1, 1, 1, .28f), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero, circle); ring.sizeDelta = new Vector2(290, 290); ring.anchoredPosition = new Vector2(230, 220); var knob = At("Knob", ring, Paper, new Vector2(.5f, .5f), Vector2.zero, new Vector2(128, 128), circle); Stick.ring = ring; Stick.knob = knob;
            smashLabel = Round("Smes", Red, new Vector2(-50, 50), 228, 44, ShotButton.Smash, out _); lobLabel = Round("Lob", Ink, new Vector2(-96, 300), 172, 34, ShotButton.Lob, out _); Round("Drop", Ink, new Vector2(-302, 96), 172, 34, ShotButton.Drop, out dropButton);
            replay = Box("Replay", play, Paper, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 124)); var rl = Label(replay, "Tayangan ulang", 74, Red, TextAnchor.MiddleLeft, true); rl.rectTransform.offsetMin = new Vector2(48, 0); var sk = At("Skip", replay, Soft, new Vector2(1, .5f), new Vector2(-48, 0), new Vector2(220, 84)); Click(sk, () => SkipReplay?.Invoke()); Label(sk, "Lewati", 32, Ink, TextAnchor.MiddleCenter); replay.gameObject.SetActive(false);
        }
        static void Shade(Text t) { var s = t.gameObject.AddComponent<Shadow>(); s.effectColor = new Color(0, 0, 0, .8f); s.effectDistance = new Vector2(2, -3); }
        Text Round(string t, Color c, Vector2 pos, float size, int font, ShotButton b, out GameObject go) { var edge = At(t, controls, Color.white, new Vector2(1, 0), pos, new Vector2(size, size), circle); edge.pivot = new Vector2(1, 0); edge.GetComponent<Image>().raycastTarget = true; Box("Fill", edge, c, Vector2.zero, Vector2.one, new Vector2(6, 6), new Vector2(-6, -6), circle); edge.gameObject.AddComponent<PressButton>().pressed = () => Shot?.Invoke(b); go = edge.gameObject; return Label(edge, t, font, Color.white, TextAnchor.MiddleCenter); }

        // ------------------------------------------------------------ match display
        public void ShowMatch(AthleteDefinition a, AthleteDefinition b, string title) { menu.gameObject.SetActive(false); dialog.gameObject.SetActive(false); play.gameObject.SetActive(true); var d = new[] { a, b }; for (int i = 0; i < 2; i++) { names[i].text = d[i].FirstName + " " + d[i].country; stripe[i].color = d[i].accent; } round.text = title; callGroup.alpha = shotGroup.alpha = 0; }
        public void SetScore(int a, int b, int server) { points[0].text = a.ToString(); points[1].text = b.ToString(); serving[0].enabled = server == 0; serving[1].enabled = server == 1; }
        public void SetEnergy(int i, float v) => energy[i].rectTransform.sizeDelta = new Vector2(320f * v, 7);
        public void SetServeControls(bool serve) { if (serve == servingLabels) return; servingLabels = serve; smashLabel.text = serve ? "Pendek" : "Smes"; lobLabel.text = serve ? "Panjang" : "Lob"; dropButton.SetActive(!serve); }
        public void Tip(string t) { tip.text = t; tipPlate.sizeDelta = new Vector2(tip.preferredWidth + 56f, 62f); tipPlate.gameObject.SetActive(t.Length > 0); }
        public void Call(string big, string small, float seconds) { call.text = big; callSub.text = small; callGroup.alpha = 1; callUntil = Time.unscaledTime + seconds; shotGroup.alpha = 0; ((RectTransform)call.transform.parent).sizeDelta = new Vector2(call.preferredWidth + 96f, 136f); ((RectTransform)callSub.transform.parent).sizeDelta = new Vector2(callSub.preferredWidth + 60f, 56f); }
        public void ShotCall(string t) { if (Time.unscaledTime < callUntil) return; shot.text = t; shotGroup.alpha = 1; shotUntil = Time.unscaledTime + .85f; }
        public void ShowReplay(bool on) { replay.gameObject.SetActive(on); controls.gameObject.SetActive(!on); tipPlate.gameObject.SetActive(!on && tip.text.Length > 0); }
        void Update() { if (callGroup && Time.unscaledTime > callUntil) callGroup.alpha = Mathf.MoveTowards(callGroup.alpha, 0, Time.unscaledDeltaTime * 5); if (shotGroup && Time.unscaledTime > shotUntil) shotGroup.alpha = Mathf.MoveTowards(shotGroup.alpha, 0, Time.unscaledDeltaTime * 5); }

        // ------------------------------------------------------------ menu and dialogs
        void Segment(Transform p, string title, string[] options, int current, Action<int> pick)
        {
            if (title != null) Label(Item(p, 30), title, 24, Muted, TextAnchor.LowerLeft); var bar = Item(p, 66, Soft); float w = 1f / options.Length;
            for (int i = 0; i < options.Length; i++) { int n = i; var b = Box("Option", bar, i == current ? Ink : Soft, new Vector2(w * i, 0), new Vector2(w * (i + 1), 1), new Vector2(5, 5), new Vector2(-5, -5)); Click(b, () => pick(n)); Label(b, options[i], 30, i == current ? Color.white : Ink, TextAnchor.MiddleCenter); }
        }
        public void ShowMenu(List<AthleteDefinition> team, GameSettings g, Action changed, Action start)
        {
            play.gameObject.SetActive(false); dialog.gameObject.SetActive(false); menu.gameObject.SetActive(true); Clear(menu); void Redo() { g.Save(); changed(); ShowMenu(team, g, changed, start); }
            Label(Item(menu, 112), "Tepok Bulu", 130, Red, TextAnchor.MiddleLeft, true); Segment(menu, null, new[] { "Tunggal putra", "Tunggal putri" }, g.female ? 1 : 0, i => { g.female = i == 1; g.athlete = 0; Redo(); });
            var list = team.FindAll(t => t.female == g.female); g.athlete = Mathf.Clamp(g.athlete, 0, Mathf.Max(0, list.Count - 1)); var row = Item(menu, 108); float w = 1f / Mathf.Max(1, list.Count);
            for (int i = 0; i < list.Count; i++) { int n = i; bool on = i == g.athlete; var b = Box("Athlete", row, on ? Ink : Soft, new Vector2(w * i, 0), new Vector2(w * (i + 1), 1), new Vector2(i == 0 ? 0 : 5, 0), new Vector2(i == list.Count - 1 ? 0 : -5, 0)); Click(b, () => { g.athlete = n; Redo(); }); Box("Accent", b, list[i].accent, Vector2.zero, new Vector2(1, 0), Vector2.zero, new Vector2(0, 10)); var l = Label(b, list[i].displayName + "\n" + list[i].style, 27, on ? Color.white : Ink, TextAnchor.MiddleLeft); l.rectTransform.offsetMin = new Vector2(16, 10); }
            if (list.Count > 0) { var a = list[g.athlete]; var st = Item(menu, 76); var v = new[] { a.speed, a.power, a.control, a.stamina }; var nm = new[] { "Lari", "Tenaga", "Kontrol", "Stamina" }; for (int i = 0; i < 4; i++) { var cell = Box("Stat", st, null, new Vector2(i * .25f, 0), new Vector2(i * .25f + .25f, 1), new Vector2(i == 0 ? 0 : 8, 0), new Vector2(i == 3 ? 0 : -8, 0)); var t = Label(cell, nm[i] + "  " + v[i], 26, Ink, TextAnchor.UpperLeft); t.rectTransform.offsetMin = new Vector2(0, 24); Box("Track", cell, Soft, Vector2.zero, new Vector2(1, 0), new Vector2(0, 14), new Vector2(0, 24)); Box("Value", cell, Red, Vector2.zero, new Vector2(v[i] / 100f, 0), new Vector2(0, 14), new Vector2(0, 24)); } }
            Segment(menu, null, new[] { "Tanding cepat", "Turnamen" }, g.tournament ? 1 : 0, i => { g.tournament = i == 1; Redo(); }); Segment(menu, "Tingkat lawan", new[] { "Pemula", "Nasional", "Dunia" }, g.level, i => { g.level = i; Redo(); }); int[] pts = { 5, 11, 21 }; Segment(menu, "Main sampai", new[] { "5 poin", "11 poin", "21 poin" }, Array.IndexOf(pts, g.points), i => { g.points = pts[i]; Redo(); });
            Segment(menu, "Bantuan lari otomatis", new[] { "Nyala", "Mati" }, g.runAssist ? 0 : 1, i => { g.runAssist = i == 0; Redo(); }); var go = Item(menu, 96, Red); Click(go, start); Label(go, "Masuk lapangan", 40, Color.white, TextAnchor.MiddleCenter);
        }
        public void HideDialog() => dialog.gameObject.SetActive(false);
        public void Dialog(string title, string big, string body, params (string label, Action action)[] buttons)
        {
            Clear(dialog); dialog.gameObject.SetActive(true); float h = 300 + (big != null ? 190 : 0) + buttons.Length * 116; var p = At("Panel", dialog, Paper, new Vector2(.5f, .5f), Vector2.zero, new Vector2(820, h)); Column(p, 44, 16); Label(Item(p, 106), title, 120, Red, TextAnchor.MiddleLeft, true); if (big != null) Label(Item(p, 170), big, 190, Ink, TextAnchor.MiddleLeft, true); Label(Item(p, 96), body, 29, Muted, TextAnchor.UpperLeft);
            for (int i = 0; i < buttons.Length; i++) { var b = buttons[i]; var r = Item(p, 94, i == 0 ? Red : Soft); Click(r, b.action); Label(r, b.label, 34, i == 0 ? Color.white : Ink, TextAnchor.MiddleCenter); }
        }
    }

    [Serializable] public sealed class GameSettings
    {
        public bool female, tournament, runAssist = true, muted; public int athlete, level, points = 11; const string Key = "TepokBulu.Settings";
        public void Save() { PlayerPrefs.SetString(Key, JsonUtility.ToJson(this)); PlayerPrefs.Save(); }
        public static GameSettings Load() { var s = new GameSettings(); if (PlayerPrefs.HasKey(Key)) JsonUtility.FromJsonOverwrite(PlayerPrefs.GetString(Key), s); if (s.points != 5 && s.points != 11 && s.points != 21) s.points = 11; s.level = Mathf.Clamp(s.level, 0, 2); return s; }
    }
}
