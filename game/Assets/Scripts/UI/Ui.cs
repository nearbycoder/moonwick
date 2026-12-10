using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

namespace MW
{
    /// Every screen, built in code: loading, title, HUD, pause, settings, stats, credits, and the touch controls.
    [DefaultExecutionOrder(60)]
    public class Ui : MonoBehaviour
    {
        public static Ui I;
        public static readonly Color Cream = new Color(.96f, .92f, .82f), Ember = new Color(1f, .66f, .3f), Dim = new Color(.96f, .92f, .82f, .55f),
            Ink = new Color(.04f, .05f, .09f, .78f), Night = new Color(.03f, .035f, .06f);
        public Font serif, sans; Sprite round, dot, soft;
        Canvas canvas; RectTransform root, safe;
        readonly Dictionary<string, GameObject> pages = new Dictionary<string, GameObject>();
        string page = "", returnTo = "title"; int pageFrame;
        GameObject hud; Image fade; Text subtitle; Image subBack; Text toast; CanvasGroup toastGroup; Text hint; CanvasGroup hintGroup;
        CanvasGroup card; Text cardName, cardSub, cardAlt;
        Text alt, embers, timer, timerTag, splitText; CanvasGroup splitGroup; float splitUntil; RectTransform altMarker, altBest, heatRect; Image heatFill; CanvasGroup heatGroup;
        Text cardDelta;
        Text loadStatus; Image loadBar; GameObject touch;
        readonly Queue<string> toasts = new Queue<string>(); float toastUntil;
        GameObject lastSelected;

        public bool CanUnpause => page == "pause" && Time.frameCount != pageFrame;
        public string PageName => page;     // for tests

        void Awake()
        {
            I = this;
            serif = Resources.Load<Font>("Fonts/YoungSerif-Regular"); sans = Resources.Load<Font>("Fonts/Nunito");
            if (!sans) sans = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); if (!serif) serif = sans;
            round = MakeRound(64, 22, false); dot = MakeRound(64, 32, false); soft = MakeRound(128, 64, true);

            canvas = gameObject.AddComponent<Canvas>(); canvas.renderMode = RenderMode.ScreenSpaceOverlay; canvas.sortingOrder = 10;
            var scaler = gameObject.AddComponent<CanvasScaler>(); scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920, 1080); scaler.matchWidthOrHeight = .6f;
            gameObject.AddComponent<GraphicRaycaster>();
            root = (RectTransform)transform;
            if (!FindFirstObjectByType<EventSystem>())
            {
                var es = new GameObject("EventSystem"); es.transform.SetParent(transform);
                es.AddComponent<EventSystem>(); es.AddComponent<InputSystemUIInputModule>();
            }
            safe = Rect("Safe", root, Vector2.zero, Vector2.one); FitSafe();

            BuildHud(); BuildCard();
            subBack = Img("Subtitle back", safe, Ink); Anchor(subBack.rectTransform, new Vector2(.5f, 0), new Vector2(0, 96), new Vector2(900, 70));
            subtitle = Label(subBack.transform, "", sans, 34, Cream, TextAnchor.MiddleCenter); Fill(subtitle.rectTransform, 24, 10);
            subBack.gameObject.SetActive(false);
            BuildToast();
            BuildLoading(); BuildTitle(); BuildConfirm(); BuildPause(); BuildSettings(); BuildStats(); BuildCredits();
            fade = Img("Fade", root, Color.black); Fill(fade.rectTransform); fade.raycastTarget = false; fade.color = new Color(0, 0, 0, 0);
            if (Application.isMobilePlatform || Args.Has("-mw-touch")) BuildTouch();
            Show("");
        }

        // ---------------------------------------------------------------- public, called by Game

        public void Loading(bool on) { Show(on ? "loading" : ""); if (on) fade.color = new Color(0, 0, 0, 0); }

        public void Title()
        {
            Show("title");
            var cont = pages["title"].transform.Find("Menu/Continue"); cont.gameObject.SetActive(Save.Data.started);
            var best = pages["title"].transform.Find("Best").GetComponent<Text>();
            var r = Save.Records;
            string pb = r.bestTime > 0 ? $"Best climb {Precise(r.bestTime)}" : r.bestAssisted > 0 ? $"Best assisted climb {Precise(r.bestAssisted)}" : "";
            best.text = Save.Data.finished ? "The moon is lit.   " + (pb != "" ? pb : $"Climbed in {Precise(Save.Data.finishTime)}")
                : Save.Data.started ? $"Highest so far: {Save.Data.best:0} m  ·  {Zones.At(Save.Data.best).name}" + (pb != "" ? "     " + pb : "") : pb;
            Select(Save.Data.started ? cont.gameObject : pages["title"].transform.Find("Menu/New").gameObject);
        }
        public void Hud() { Show("hud"); }
        public void Pause()
        {
            Show("pause");
            var recall = pages["pause"].transform.Find("Menu/Recall");
            var rt = recall.GetComponentInChildren<Text>();
            rt.text = Assist.FreeRecall ? "Recall to beacon   <color=#FFB45A>(free)</color>" : $"Recall to beacon   <color=#FFB45A>(1 ember · you have {Save.Data.embers})</color>";
            recall.GetComponent<LayoutElement>().preferredWidth = Mathf.Max(620, rt.preferredWidth * 1.08f + 70);   // text width shifts a little with the screen scale
            Select(pages["pause"].transform.Find("Menu/Resume").gameObject);
        }
        public void Clear() { Show(""); }
        public void Credits()
        {
            Show("credits");
            var d = Save.Data;
            pages["credits"].transform.Find("Stats").GetComponent<Text>().text =
                $"Climbed in {Precise(d.finishTime)}{(d.assisted ? "  <color=#FFB45A>(assisted)</color>" : Save.Records.bestTime > 0 && Math.Abs(Save.Records.bestTime - d.finishTime) < .01 ? "  <color=#FFD25A>your best</color>" : "")}\nFalls {d.falls}   ·   fallen {d.fallen:0} m   ·   longest {d.biggest:0} m\nSea swims {d.seaFalls}   ·   recalls {d.recalls}   ·   embers left {d.embers}";
            StartCoroutine(Roll(pages["credits"].transform.Find("Mask/Roll") as RectTransform));
            Select(pages["credits"].transform.Find("Menu/Wander").gameObject);
        }
        /// When the world can't be built: say so plainly, show where the log is, and offer a way out instead of a loading
        /// bar that never fills. The page is only made if it's needed.
        public void Error(string message, string logPath)
        {
            if (!pages.ContainsKey("error")) BuildError();
            var p = pages["error"].transform;
            p.Find("Message").GetComponent<Text>().text = message;
            p.Find("Log").GetComponent<Text>().text = string.IsNullOrEmpty(logPath) ? "" : "The log says why:\n" + logPath;
            Show("error"); fade.color = new Color(0, 0, 0, 0);
            var quit = p.Find("Menu/Quit"); if (quit) Select(quit.gameObject);
        }
        public void ZoneCard(Zone z) { StopCoroutine(nameof(CardRoutine)); StartCoroutine(CardRoutine(z)); }
        public void Toast(string s) { toasts.Enqueue(s); }

        /// A split was just recorded (zone i reached): show its delta under the timer for a while.
        public void Split(int i)
        {
            var (has, delta, gold) = Splits.Compare(Save.Data.splits, i);
            if (Save.Data.settings.showTimer != 2) return;
            splitText.text = $"{Roman(i + 1)}  {Precise(Save.Data.splits[i])}" + (has || gold ? $"   <color={DeltaColour(delta, has, gold)}>{(has ? Delta(delta) : "")}{(gold ? "  gold" : "")}</color>" : "");
            splitUntil = Time.unscaledTime + 8;
        }
        public static string DeltaColour(double delta, bool has, bool gold) => gold ? "#FFD25A" : !has ? "#F5EBD1" : delta <= 0 ? "#7FE39A" : "#FF8270";

        public IEnumerator Fade(float target, float secs)
        {
            float from = fade.color.a;
            for (float t = 0; t < secs; t += Time.unscaledDeltaTime) { fade.color = new Color(0, 0, 0, Mathf.Lerp(from, target, t / secs)); yield return null; }
            fade.color = new Color(0, 0, 0, target);
        }

        // ---------------------------------------------------------------- frame

        void Update()
        {
            In.Poll();
            var g = Game.I; var d = Save.Data;
            if (page == "loading" && Course.I)
            {
                loadBar.fillAmount = Mathf.MoveTowards(loadBar.fillAmount, Course.I.progress, Time.unscaledDeltaTime * 2);
                loadStatus.text = Course.I.status;
            }
            if (In.Back && Time.frameCount != pageFrame)
            {
                if (page == "settings" || page == "stats") { Sfx.Ui("ui_back"); Show(returnTo); if (returnTo == "pause") Pause(); else Title(); }
                else if (page == "confirm") { Sfx.Ui("ui_back"); Title(); }
            }
            if (page == "settings")
            {
                if (In.TabPrev) SetTab(tab - 1, true); else if (In.TabNext) SetTab(tab + 1, true);
                if (In.Last != footFor) { footFor = In.Last; settingsFoot.text = Foot(); }
            }
            // keep something selected for pads and keys
            var es = EventSystem.current;
            if (es && page != "" && page != "hud" && page != "loading")
            {
                var sel = es.currentSelectedGameObject;
                if ((!sel || !sel.activeInHierarchy) && In.Last != Device.Touch && (In.Move.sqrMagnitude > .2f || In.Confirm)) Select(FirstSelectable(pages[page]));
                if (sel != lastSelected && sel && lastSelected) Sfx.Ui("ui_move", .35f);
                lastSelected = sel;
            }

            // subtitles
            var k = Keeper.I;
            bool sub = k && d.settings.subtitles == 1 && Time.unscaledTime < k.subtitleUntil && page != "loading";
            int subPx = Mathf.RoundToInt(34 * SubScale);
            if (sub && (subtitle.text != k.subtitle || subtitle.fontSize != subPx))
            {
                subtitle.fontSize = subPx; subtitle.text = k.subtitle;
                float maxW = Mathf.Min(1500, ((RectTransform)safe).rect.width - 120);
                float w = Mathf.Min(maxW, subtitle.preferredWidth + 70); subBack.rectTransform.sizeDelta = new Vector2(w, 0); Canvas.ForceUpdateCanvases();
                subBack.rectTransform.sizeDelta = new Vector2(w, subtitle.preferredHeight + 28);
            }
            subBack.gameObject.SetActive(sub);

            // toasts
            if (Time.unscaledTime > toastUntil && toasts.Count > 0) { toast.text = toasts.Dequeue(); toastUntil = Time.unscaledTime + 2.2f; }
            toastGroup.alpha = Mathf.MoveTowards(toastGroup.alpha, Time.unscaledTime < toastUntil - .3f && (page == "hud" || page == "title") ? 1 : 0, Time.unscaledDeltaTime * 4);

            if (page == "hud" && g && g.wick) Hud(g.wick, d);
            if (touch) touch.SetActive(page == "hud");
            if (touch && page == "hud") Touch();
            else { In.TouchMove = Vector2.zero; In.TouchJump = false; }
        }

        void Hud(Wick w, SaveData d)
        {
            float y = w.transform.position.y, top = Zones.All[^1].y1;
            var z = Zones.At(y);
            alt.text = $"{Mathf.Max(0, y):0} m";
            altMarker.anchoredPosition = new Vector2(0, Mathf.Clamp01(y / top) * 460);
            altBest.anchoredPosition = new Vector2(0, Mathf.Clamp01(d.best / top) * 460);
            embers.text = "× " + d.embers;
            float h = Mathf.Clamp01(w.heat / Wick.HeatMax); heatFill.fillAmount = h; heatRect.sizeDelta = new Vector2(160 * Wick.HeatMul, 6);
            heatGroup.alpha = Mathf.MoveTowards(heatGroup.alpha, h < .995f || w.floating ? 1 : 0, Time.unscaledDeltaTime * (h < .995f ? 6 : 1.2f));
            heatFill.color = Color.Lerp(new Color(1, .35f, .2f), Ember, h);
            bool clock = d.settings.showTimer > 0;
            timer.gameObject.SetActive(clock); if (clock) timer.text = Precise(d.time);
            timerTag.gameObject.SetActive(d.assisted);
            splitGroup.alpha = Mathf.MoveTowards(splitGroup.alpha, clock && d.settings.showTimer == 2 && Time.unscaledTime < splitUntil ? 1 : 0, Time.unscaledDeltaTime * 2);
            // the first minute teaches the moves, quietly
            string tip = null; float t = (float)d.time;
            bool pad = In.Last == Device.Pad, tch = In.Last == Device.Touch;
            string jump = pad ? "A" : tch ? "the lantern button" : "Space";
            if (t < 14) tip = pad ? "Left stick to walk  ·  right stick to look  ·  A to jump" : tch ? "Left thumb to walk  ·  right thumb to look  ·  the lantern button to jump" : "WASD to walk  ·  mouse to look  ·  Space to jump";
            else if (t < 30 && !w.puffedThisJump && d.falls < 3) tip = $"Press {jump} again in the air for an ember puff";
            else if (t < 48) tip = $"Hold {jump} while falling to float on your lantern";
            if (Time.time - w.hotAirAt < .2f && !In.Jump && d.seaFalls + d.falls < 400) tip = $"Hold {jump} in the hot air to rise on it";
            hintGroup.alpha = Mathf.MoveTowards(hintGroup.alpha, tip != null && w.idle < 60 ? 1 : 0, Time.unscaledDeltaTime * 1.5f);
            if (tip != null) hint.text = tip;
        }

        IEnumerator CardRoutine(Zone z)
        {
            cardName.text = z.name; cardSub.text = z.subtitle; cardAlt.text = $"{Roman(z.index + 1)}   ·   {z.y0:0} m";
            cardDelta.text = "";
            if (Save.Data.settings.showTimer == 2 && z.index > 0 && z.index < Splits.Count - 1)
            {
                var (has, delta, gold) = Splits.Compare(Save.Data.splits, z.index);
                string body = has ? $"{Delta(delta)} against your best" : "First split here";
                if (gold) body += "   ·   your fastest " + Zones.All[z.index - 1].name;
                cardDelta.text = $"{Precise(Save.Data.splits[z.index])}    <color={DeltaColour(delta, has, gold)}>{body}</color>";
            }
            yield return new WaitForSecondsRealtime(.4f);
            for (float t = 0; t < 1; t += Time.unscaledDeltaTime) { card.alpha = t; yield return null; }
            card.alpha = 1; yield return new WaitForSecondsRealtime(3.2f);
            for (float t = 1; t > 0; t -= Time.unscaledDeltaTime * .7f) { card.alpha = t; yield return null; }
            card.alpha = 0;
        }

        IEnumerator Roll(RectTransform r)
        {
            float h = ((Text)r.GetComponent<Text>()).preferredHeight;
            for (float y = -40; y < h + 1200 && page == "credits"; y += Time.unscaledDeltaTime * 55) { r.anchoredPosition = new Vector2(0, y); yield return null; }
        }

        // ---------------------------------------------------------------- pages

        void Show(string p)
        {
            page = p; pageFrame = Time.frameCount;
            foreach (var kv in pages) kv.Value.SetActive(kv.Key == p);
            hud.SetActive(p == "hud");
            if (p == "" || p == "hud") EventSystem.current?.SetSelectedGameObject(null);
        }
        GameObject Page(string name, bool dark)
        {
            var g = Rect(name, safe, Vector2.zero, Vector2.one).gameObject;
            if (dark) { var bg = Img("Back", g.transform, new Color(.02f, .025f, .05f, .7f)); Fill(bg.rectTransform); bg.transform.SetParent(root, false); bg.transform.SetParent(g.transform, true); Fill(bg.rectTransform, -200, -200); }
            pages[name] = g; return g;
        }

        void BuildLoading()
        {
            var p = Page("loading", false);
            var bg = Img("Back", p.transform, Night); Fill(bg.rectTransform, -200, -200);
            var t = Label(p.transform, "Moonwick", serif, 120, Cream, TextAnchor.MiddleCenter); Anchor(t.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 70), new Vector2(1200, 170));
            var barBack = Img("Bar", p.transform, new Color(1, 1, 1, .1f)); Anchor(barBack.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(520, 6));
            loadBar = Img("Fill", barBack.transform, Ember); Fill(loadBar.rectTransform); loadBar.type = Image.Type.Filled; loadBar.fillMethod = Image.FillMethod.Horizontal; loadBar.fillAmount = 0; loadBar.sprite = null;
            loadStatus = Label(p.transform, "Stacking the world…", sans, 26, Dim, TextAnchor.MiddleCenter); Anchor(loadStatus.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -105), new Vector2(1000, 40));
        }

        void BuildTitle()
        {
            var p = Page("title", false);
            var shade = Img("Shade", p.transform, new Color(.01f, .02f, .05f, .75f)); shade.sprite = soft; Anchor(shade.rectTransform, new Vector2(0, .5f), new Vector2(420, 20), new Vector2(1900, 1500));
            var t = Label(p.transform, "Moonwick", serif, 150, Cream, TextAnchor.LowerLeft); Anchor(t.rectTransform, new Vector2(0, .5f), new Vector2(520, 230), new Vector2(1000, 200), new Vector2(0, .5f));
            t.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -4);
            var s = Label(p.transform, "Climb the junk of the world. Light the moon.", sans, 32, Dim, TextAnchor.UpperLeft); Anchor(s.rectTransform, new Vector2(0, .5f), new Vector2(526, 120), new Vector2(1000, 50), new Vector2(0, .5f));
            var m = Menu(p.transform, new Vector2(0, .5f), new Vector2(526, -90), new Vector2(0, .5f));
            Btn(m, "Continue", "Continue the climb", () => Game.I.Begin(false));
            Btn(m, "New", "New climb", () => { if (Save.Data.started) ShowConfirm(); else Game.I.Begin(true); });
            Btn(m, "Settings", "Settings", () => OpenSettings("title"));
            if (!Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer) Btn(m, "Quit", "Quit", Application.Quit);
            var best = Label(p.transform, "", sans, 24, Dim, TextAnchor.LowerLeft); best.name = "Best"; Anchor(best.rectTransform, new Vector2(0, 0), new Vector2(526, 70), new Vector2(1200, 40), new Vector2(0, 0));
            var v = Label(p.transform, "v" + Application.version, sans, 20, new Color(1, 1, 1, .3f), TextAnchor.LowerRight); Anchor(v.rectTransform, new Vector2(1, 0), new Vector2(-40, 30), new Vector2(300, 30), new Vector2(1, 0));
        }

        void BuildConfirm()
        {
            var p = Page("confirm", true);
            var t = Label(p.transform, "Start again from the harbour?", serif, 56, Cream, TextAnchor.MiddleCenter); Anchor(t.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 120), new Vector2(1400, 90));
            var s = Label(p.transform, "Your beacons will go out and your embers will be lost.", sans, 28, Dim, TextAnchor.MiddleCenter); Anchor(s.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 55), new Vector2(1400, 50));
            var m = Menu(p.transform, new Vector2(.5f, .5f), new Vector2(0, -60), new Vector2(.5f, .5f), TextAnchor.UpperCenter);
            Btn(m, "No", "Keep my climb", () => { Sfx.Ui("ui_back"); Title(); });
            Btn(m, "Yes", "Start over", () => Game.I.Begin(true));
        }

        void BuildPause()
        {
            var p = Page("pause", true);
            var t = Label(p.transform, "Paused", serif, 90, Cream, TextAnchor.LowerLeft); Anchor(t.rectTransform, new Vector2(0, .5f), new Vector2(200, 230), new Vector2(900, 130), new Vector2(0, .5f));
            var m = Menu(p.transform, new Vector2(0, .5f), new Vector2(206, -40), new Vector2(0, .5f));
            Btn(m, "Resume", "Keep climbing", () => Game.I.Pause(false));
            Btn(m, "Recall", "Recall to beacon", () => { Game.I.Pause(false); Game.I.Recall(); });
            Btn(m, "Settings", "Settings", () => OpenSettings("pause"));
            Btn(m, "Stats", "Your climb", () => ShowStats("pause"));
            Btn(m, "Title", "Save and go to title", () => Game.I.SaveAndQuit(false));
            if (!Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer) Btn(m, "Quit", "Save and quit", () => Game.I.SaveAndQuit(true));
        }

        public void OpenSettings(string from)
        {
            returnTo = from; Show("settings");
            footFor = (Device)(-1);
            SetTab(tab, false);
        }

        // ---------------------------------------------------------------- settings, in tabs
        static readonly string[] TabNames = { "Sound", "Controls", "Display", "Assist" };
        readonly List<GameObject> tabMenus = new List<GameObject>(); readonly List<Text> tabLabels = new List<Text>();
        RectTransform tabLine; int tab; Text settingsFoot, assistedNote; Device footFor = (Device)(-1);
        float SubScale => Save.Data.settings.subSize switch { 1 => 1.25f, 2 => 1.5f, _ => 1f };
        static bool Desktop => !Application.isMobilePlatform && Application.platform != RuntimePlatform.WebGLPlayer;

        public int Tab => tab;
        public void SetTab(int i, bool sound)
        {
            tab = (i + TabNames.Length) % TabNames.Length;
            for (int k = 0; k < tabMenus.Count; k++) { tabMenus[k].SetActive(k == tab); tabLabels[k].color = k == tab ? Cream : Dim; }
            var lr = tabLabels[tab].rectTransform; Canvas.ForceUpdateCanvases();
            tabLine.SetParent(lr, false); tabLine.anchorMin = new Vector2(0, 0); tabLine.anchorMax = new Vector2(1, 0); tabLine.pivot = new Vector2(.5f, 1);
            tabLine.offsetMin = new Vector2(-4, -10); tabLine.offsetMax = new Vector2(4, -6);
            RefreshSettings();
            if (sound) Sfx.Ui("ui_move", .5f);
            if (In.Last != Device.Touch || !sound) Select(FirstSelectable(tabMenus[tab]));
        }
        void RefreshSettings()
        {
            foreach (var r in pages["settings"].GetComponentsInChildren<Row>(true)) r.Refresh();
            if (assistedNote) assistedNote.text = Save.Data.assisted ? "<color=#FFB45A>This climb is marked assisted.</color> A new climb starts clean if every assist is off." : "Any assist marks this climb as assisted, and its time is kept apart from your best.";
        }
        string Foot() => In.Last == Device.Pad ? "LB  RB   switch tabs        B   back" : In.Last == Device.Touch ? "Tap a heading to switch tabs" : "Q  E   switch tabs        Esc   back";

        void BuildSettings()
        {
            var p = Page("settings", true);
            var t = Label(p.transform, "Settings", serif, 80, Cream, TextAnchor.LowerLeft); Anchor(t.rectTransform, new Vector2(0, .5f), new Vector2(200, 390), new Vector2(900, 120), new Vector2(0, .5f));
            // the tab headings, each one a tap target
            var head = Rect("Tabs", p.transform, new Vector2(0, .5f), new Vector2(0, .5f)); head.pivot = new Vector2(0, .5f); head.anchoredPosition = new Vector2(206, 300); head.sizeDelta = new Vector2(1000, 60);
            var hl = head.gameObject.AddComponent<HorizontalLayoutGroup>(); hl.spacing = 48; hl.childAlignment = TextAnchor.MiddleLeft; hl.childControlWidth = hl.childControlHeight = true; hl.childForceExpandWidth = hl.childForceExpandHeight = false;
            for (int i = 0; i < TabNames.Length; i++)
            {
                int k = i;
                var l = Label(head, TabNames[i], sans, 36, Dim, TextAnchor.MiddleCenter); l.name = "Tab " + TabNames[i]; l.raycastTarget = true;
                var le = l.gameObject.AddComponent<LayoutElement>(); le.preferredWidth = l.preferredWidth + 8; le.preferredHeight = 56;
                var b = l.gameObject.AddComponent<Button>(); b.transition = Selectable.Transition.None; b.navigation = new Navigation { mode = Navigation.Mode.None };
                b.onClick.AddListener(() => SetTab(k, true));
                tabLabels.Add(l);
            }
            tabLine = Img("Underline", head, Ember).rectTransform; tabLine.gameObject.AddComponent<LayoutElement>().ignoreLayout = true;
            settingsFoot = Label(p.transform, "", sans, 24, Dim, TextAnchor.LowerLeft); settingsFoot.name = "Foot"; Anchor(settingsFoot.rectTransform, new Vector2(0, 0), new Vector2(206, 48), new Vector2(1200, 36), new Vector2(0, 0));

            Func<float, string> pct = v => Mathf.RoundToInt(v * 100) + "%";
            Func<int, string> onOff = v => v == 1 ? "On" : "Off";
            static int Cycle(int v, int i, int n) => ((v + i) % n + n) % n;
            Settings S() => Save.Data.settings;
            Action back = () => { Sfx.Ui("ui_back"); if (returnTo == "pause") Pause(); else Title(); };

            // Sound
            var m = TabMenu(p.transform, "Sound");
            Opt(m, "Music", () => pct(S().music), i => S().music = Step(S().music, i));
            Opt(m, "Sound", () => pct(S().sfx), i => S().sfx = Step(S().sfx, i));
            Opt(m, "Keeper's voice", () => pct(S().voice), i => S().voice = Step(S().voice, i));
            Opt(m, "The Keeper speaks", () => S().keeper == 1 ? "Yes" : "Never", i => { S().keeper ^= 1; if (S().keeper == 0) Keeper.I?.Hush(); });
            Opt(m, "Subtitles", () => onOff(S().subtitles), i => S().subtitles ^= 1);
            Opt(m, "Subtitle size", () => new[] { "100%", "125%", "150%" }[Mathf.Clamp(S().subSize, 0, 2)], i => S().subSize = Cycle(S().subSize, i, 3));
            Btn(m, "Back", "Back", back);

            // Controls
            m = TabMenu(p.transform, "Controls");
            Opt(m, "Look speed", () => S().sensitivity.ToString("0.0") + "×", i => S().sensitivity = Mathf.Clamp(Mathf.Round((S().sensitivity + i * .1f) * 10) / 10, .2f, 3));
            Opt(m, "Invert look", () => onOff(S().invertY), i => S().invertY ^= 1);
            Opt(m, "Rumble", () => onOff(S().rumble), i => S().rumble ^= 1);
            Opt(m, "Toggle float", () => S().toggleFloat == 1 ? "On" : "Off (hold)", i => S().toggleFloat ^= 1);
            Opt(m, "Landing marker", () => onOff(S().marker), i => S().marker ^= 1);
            if (TouchUi)
            {
                Opt(m, "Button size", () => new[] { "Small", "Medium", "Large" }[Mathf.Clamp(S().touchSize, 0, 2)], i => S().touchSize = Cycle(S().touchSize, i, 3));
                Opt(m, "Button opacity", () => new[] { "Faint", "Normal", "Strong" }[Mathf.Clamp(S().touchOpacity, 0, 2)], i => S().touchOpacity = Cycle(S().touchOpacity, i, 3));
            }
            Btn(m, "Back", "Back", back);

            // Display
            m = TabMenu(p.transform, "Display");
            if (Desktop)
            {
                Opt(m, "Window", () => Gfx.ModeName(Gfx.Mode(S())), i =>
                {
                    int at = Array.IndexOf(Gfx.Modes, Gfx.Mode(S())); if (at < 0) at = 0;
                    S().windowMode = (int)Gfx.Modes[Cycle(at, i, Gfx.Modes.Length)]; Gfx.ApplyDisplay(S());
                });
                Opt(m, "Resolution", () => { var r = CurrentRes(); return r.x > 0 ? $"{r.x} × {r.y}" : "Native"; }, i =>
                {
                    var list = Gfx.Resolutions(); if (list.Count == 0) return;
                    int at = list.IndexOf(CurrentRes()); at = at < 0 ? list.Count - 1 : Cycle(at, i, list.Count);
                    S().resW = list[at].x; S().resH = list[at].y; Gfx.ApplyDisplay(S());
                });
                Opt(m, "Frame limit", () => Gfx.Caps[Mathf.Clamp(S().frameCap, 0, Gfx.Caps.Length - 1)], i => S().frameCap = Cycle(S().frameCap, i, Gfx.Caps.Length));
                Opt(m, "Graphics", () => Gfx.Names[Mathf.Clamp(S().quality, 0, 3)], i => S().quality = Cycle(Mathf.Clamp(S().quality, 0, 3), i, 4));
            }
            if (Application.isMobilePlatform || Args.Has("-mw-touch")) Opt(m, "Battery saver", () => S().battery == 1 ? "On (30 fps)" : "Off (60 fps)", i => S().battery ^= 1);
            Opt(m, "Field of view", () => Mathf.RoundToInt(S().fov) + "°", i => S().fov = Fov(S().fov, i));
            Opt(m, "Camera shake", () => onOff(S().shake), i => S().shake ^= 1);
            Opt(m, "Fall zoom", () => onOff(S().fallZoom), i => S().fallZoom ^= 1);
            Opt(m, "Timer", () => new[] { "Off", "Climb", "Climb + splits" }[Mathf.Clamp(S().showTimer, 0, 2)], i => S().showTimer = Cycle(S().showTimer, i, 3));
            Btn(m, "Back", "Back", back);

            // Assist
            m = TabMenu(p.transform, "Assist");
            var note = Label(m, "The climb is meant to hurt. These make it hurt less.", serif, 34, Ember, TextAnchor.MiddleLeft); note.name = "Note";
            var nle = note.gameObject.AddComponent<LayoutElement>(); nle.preferredWidth = 900; nle.preferredHeight = 56;
            assistedNote = Label(m, "", sans, 24, Dim, TextAnchor.UpperLeft); assistedNote.name = "Assisted";
            var ale = assistedNote.gameObject.AddComponent<LayoutElement>(); ale.preferredWidth = 900; ale.preferredHeight = 56;
            Opt(m, "Game speed", () => Mathf.RoundToInt(Assist.Speeds[Mathf.Clamp(S().speed, 0, 3)] * 100) + "%", i => S().speed = Cycle(S().speed, i, Assist.Speeds.Length));
            Opt(m, "Lantern heat", () => "×" + Assist.Heats[Mathf.Clamp(S().heat, 0, 2)].ToString("0.#"), i => S().heat = Cycle(S().heat, i, Assist.Heats.Length));
            Opt(m, "Free recalls", () => onOff(S().freeRecall), i => S().freeRecall ^= 1);
            Opt(m, "Show the next stop", () => onOff(S().nextStop), i => S().nextStop ^= 1);
            Btn(m, "Back", "Back", back);
        }
        RectTransform TabMenu(Transform page, string name)
        {
            var m = Menu(page, new Vector2(0, .5f), new Vector2(206, 230), new Vector2(0, 1), TextAnchor.UpperLeft, 4);
            m.name = "Tab " + name; tabMenus.Add(m.gameObject); return m;
        }
        static Vector2Int CurrentRes()
        {
            var s = Save.Data.settings; if (s.resW > 0) return new Vector2Int(s.resW, s.resH);
            return Application.isEditor ? Vector2Int.zero : new Vector2Int(Screen.width, Screen.height);
        }
        static readonly float[] Fovs = { 55, 60, 62, 65, 70, 75, 80, 85, 90 };
        static float Fov(float v, int i)
        {
            int at = 0; for (int k = 0; k < Fovs.Length; k++) if (Mathf.Abs(Fovs[k] - v) < Mathf.Abs(Fovs[at] - v)) at = k;
            return Fovs[Mathf.Clamp(at + i, 0, Fovs.Length - 1)];
        }
        static float Step(float v, int i) => Mathf.Clamp01(Mathf.Round(v * 10 + i) / 10);

        public void ShowStats(string from) { returnTo = from; Show("stats"); FillStats(); Select(FirstSelectable(pages["stats"])); }
        public void ShowConfirm() { Show("confirm"); Select(FirstSelectable(pages["confirm"])); }

        Text[] splitCols;
        void BuildStats()
        {
            var p = Page("stats", true);
            var t = Label(p.transform, "Your climb", serif, 80, Cream, TextAnchor.LowerLeft); Anchor(t.rectTransform, new Vector2(0, .5f), new Vector2(200, 330), new Vector2(900, 120), new Vector2(0, .5f));
            var names = Label(p.transform, "", sans, 30, Dim, TextAnchor.UpperLeft); names.name = "Names"; names.lineSpacing = 1.3f;
            Anchor(names.rectTransform, new Vector2(0, .5f), new Vector2(206, 240), new Vector2(300, 540), new Vector2(0, 1));
            var body = Label(p.transform, "", sans, 30, Cream, TextAnchor.UpperLeft); body.name = "Body"; body.lineSpacing = 1.3f;
            Anchor(body.rectTransform, new Vector2(0, .5f), new Vector2(506, 240), new Vector2(330, 540), new Vector2(0, 1));
            // splits: one column of text each, so the rows line up
            var head = Label(p.transform, "Splits", serif, 40, Cream, TextAnchor.LowerLeft); head.name = "Splits head"; Anchor(head.rectTransform, new Vector2(0, .5f), new Vector2(900, 248), new Vector2(700, 60), new Vector2(0, 0));
            splitCols = new Text[4];
            float[] x = { 900, 1196, 1340, 1484 }, w = { 290, 140, 140, 120 };
            for (int i = 0; i < 4; i++)
            {
                var c = Label(p.transform, "", sans, 25, i == 0 ? Dim : Cream, i == 0 ? TextAnchor.UpperLeft : TextAnchor.UpperRight); c.name = "Splits " + i; c.lineSpacing = 1.18f;
                Anchor(c.rectTransform, new Vector2(0, .5f), new Vector2(x[i], 240), new Vector2(w[i], 660), new Vector2(0, 1));
                splitCols[i] = c;
            }
            var m = Menu(p.transform, new Vector2(0, .5f), new Vector2(206, -330), new Vector2(0, .5f));
            Btn(m, "Back", "Back", () => { Sfx.Ui("ui_back"); if (returnTo == "pause") Pause(); else Title(); });
        }
        void FillStats()
        {
            var d = Save.Data; int lit = Mathf.Max(0, d.beacon + 1), all = Game.I && Game.I.course ? Game.I.course.beacons.Count : 0;
            var tr = pages["stats"].transform;
            tr.Find("Names").GetComponent<Text>().text = "Time climbing\nHighest\nBeacons lit\nEmbers\nFalls\nDistance fallen\nLongest fall\nSwims in the sea\nRecalls" + (d.assisted ? "\n " : "");
            tr.Find("Body").GetComponent<Text>().text =
                $"{Precise(d.time)}\n{d.best:0} m\n{lit} of {all}\n{d.embers}\n{d.falls}\n{d.fallen:0} m\n{d.biggest:0} m\n{d.seaFalls}\n{d.recalls}" + (d.assisted ? "\n<color=#FFB45A>assisted climb</color>" : "");
            // zone, time in the zone, the split when you left it, and how it compares with your best climb
            var r = Save.Records; var sb = new System.Text.StringBuilder[4]; for (int i = 0; i < 4; i++) sb[i] = new System.Text.StringBuilder();
            sb[0].Append("Zone\n"); sb[1].Append("Zone time\n"); sb[2].Append("Split\n"); sb[3].Append("Best\n");
            double sumGold = 0; bool allGold = true;
            for (int i = 1; i < Splits.Count; i++)
            {
                var z = Zones.All[i - 1]; double seg = Splits.Segment(d.splits, i), now = d.splits[i];
                var (has, delta, gold) = Splits.Compare(d.splits, i);
                sb[0].Append(Roman(i)).Append("  ").Append(z.name).Append('\n');
                sb[1].Append(seg > 0 ? (gold ? $"<color=#FFD25A>{Precise(seg)}</color>" : Precise(seg)) : "–").Append('\n');
                sb[2].Append(now > 0 ? Precise(now) : "–").Append('\n');
                sb[3].Append(now > 0 && has ? $"<color={DeltaColour(delta, true, false)}>{Delta(delta)}</color>" : r.bestSplits[i] > 0 ? $"<color=#F5EBD180>{Precise(r.bestSplits[i])}</color>" : "–").Append('\n');
                if (r.goldSplits[i] > 0) sumGold += r.goldSplits[i]; else allGold = false;
            }
            sb[0].Append("\n<color=#F5EBD1>Best climb</color>\n<color=#F5EBD1>Sum of best zones</color>" + (r.bestAssisted > 0 ? "\nBest assisted" : ""));
            sb[2].Append($"\n{(r.bestTime > 0 ? Precise(r.bestTime) : "–")}\n{(allGold ? Precise(sumGold) : "–")}" + (r.bestAssisted > 0 ? $"\n{Precise(r.bestAssisted)}" : ""));
            for (int i = 0; i < 4; i++) splitCols[i].text = sb[i].ToString();
        }

        void BuildError()
        {
            var p = Page("error", false);
            var bg = Img("Back", p.transform, Night); Fill(bg.rectTransform, -200, -200);
            var t = Label(p.transform, "Moonwick", serif, 90, Dim, TextAnchor.MiddleCenter); Anchor(t.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 200), new Vector2(1200, 130));
            var m = Label(p.transform, "", serif, 56, Cream, TextAnchor.MiddleCenter); m.name = "Message"; Anchor(m.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 70), new Vector2(1400, 90));
            var log = Label(p.transform, "", sans, 24, Dim, TextAnchor.UpperCenter); log.name = "Log"; Anchor(log.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -10), new Vector2(1400, 80), new Vector2(.5f, 1));
            var menu = Menu(p.transform, new Vector2(.5f, .5f), new Vector2(0, -130), new Vector2(.5f, .5f), TextAnchor.UpperCenter);
            Btn(menu, "Quit", "Quit", Application.Quit);
        }

        void BuildCredits()
        {
            var p = Page("credits", false);
            var bg = Img("Back", p.transform, new Color(0, 0, 0, .55f)); Fill(bg.rectTransform, -200, -200);
            var mask = Rect("Mask", p.transform, new Vector2(.75f, 0), new Vector2(.75f, 1)); mask.sizeDelta = new Vector2(820, 0); mask.gameObject.AddComponent<RectMask2D>();
            var roll = Label(mask, CreditsText, sans, 30, Cream, TextAnchor.UpperCenter); roll.name = "Roll"; roll.lineSpacing = 1.2f; roll.supportRichText = true;
            var rr = roll.rectTransform; rr.anchorMin = rr.anchorMax = new Vector2(.5f, 0); rr.pivot = new Vector2(.5f, 1); rr.sizeDelta = new Vector2(820, 3000);
            var stats = Label(p.transform, "", sans, 26, Dim, TextAnchor.LowerLeft); stats.name = "Stats"; Anchor(stats.rectTransform, new Vector2(0, 0), new Vector2(80, 210), new Vector2(900, 120), new Vector2(0, 0));
            var m = Menu(p.transform, new Vector2(0, 0), new Vector2(80, 170), new Vector2(0, 1));
            Btn(m, "Wander", "Keep wandering", () => Game.I.ContinueAfterEnding());
            Btn(m, "Title", "Title", () => Game.I.SaveAndQuit(false));
        }

        const string CreditsText =
            "<size=90>Moonwick</size>\n\n\n" +
            "A climb by\n<b>nearbycoder</b>\n\n\n" +
            "Built in Unity 6 and Blender\nSounds, music and the Keeper's voice made with ElevenLabs\n\n\n" +
            "Young Serif by Noël Leu\nNunito by Vernon Adams, Cyreal and Jacques Le Bailly\n(SIL Open Font License)\n\n\n" +
            "With thanks to every rowboat, teacup, kite, bell,\nbook, drum, toadstool, anvil, icicle and moth\nthat agreed to be stood on.\n\n\n" +
            "<i>The lighthouse keeps.</i>";

        void BuildHud()
        {
            hud = Rect("HUD", safe, Vector2.zero, Vector2.one).gameObject;
            // altitude rail, left
            var rail = Img("Rail", hud.transform, new Color(1, 1, 1, .18f)); Anchor(rail.rectTransform, new Vector2(0, .5f), new Vector2(64, 0), new Vector2(3, 460));
            float top = Zones.All[^1].y1;
            foreach (var z in Zones.All)
            {
                var tick = Img("Tick", rail.transform, new Color(1, 1, 1, .35f)); var tr = tick.rectTransform; tr.anchorMin = tr.anchorMax = new Vector2(.5f, 0); tr.sizeDelta = new Vector2(12, 2); tr.anchoredPosition = new Vector2(0, z.y0 / top * 460);
            }
            var moon = Img("Moon", rail.transform, new Color(1, .93f, .78f, .8f)); moon.sprite = dot; var mr = moon.rectTransform; mr.anchorMin = mr.anchorMax = new Vector2(.5f, 1); mr.sizeDelta = new Vector2(16, 16); mr.anchoredPosition = new Vector2(0, 14);
            var best = Img("Best", rail.transform, Dim); altBest = best.rectTransform; altBest.anchorMin = altBest.anchorMax = new Vector2(.5f, 0); altBest.sizeDelta = new Vector2(18, 2);
            var mark = Rect("Marker", rail.transform, new Vector2(.5f, 0), new Vector2(.5f, 0)); altMarker = mark; mark.sizeDelta = new Vector2(14, 14);
            var md = Img("Dot", mark, Ember); md.sprite = dot; Fill(md.rectTransform);
            var glow = Img("Glow", mark, new Color(1, .6f, .25f, .35f)); glow.sprite = soft; Anchor(glow.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(50, 50));
            alt = Label(mark, "0 m", sans, 26, Cream, TextAnchor.MiddleLeft); Anchor(alt.rectTransform, new Vector2(.5f, .5f), new Vector2(22, 0), new Vector2(200, 36), new Vector2(0, .5f));
            alt.gameObject.AddComponent<Shadow>();
            // embers and heat, top left
            var e = Img("Ember", hud.transform, Ember); e.sprite = dot; Anchor(e.rectTransform, new Vector2(0, 1), new Vector2(60, -60), new Vector2(22, 22));
            var eg = Img("Glow", e.transform, new Color(1, .55f, .2f, .5f)); eg.sprite = soft; Anchor(eg.rectTransform, new Vector2(.5f, .5f), Vector2.zero, new Vector2(70, 70)); eg.transform.SetAsFirstSibling();
            embers = Label(hud.transform, "× 3", sans, 34, Cream, TextAnchor.MiddleLeft); Anchor(embers.rectTransform, new Vector2(0, 1), new Vector2(84, -60), new Vector2(200, 44), new Vector2(0, .5f));
            embers.gameObject.AddComponent<Shadow>();
            var heat = Rect("Heat", hud.transform, new Vector2(.5f, 0), new Vector2(.5f, 0)); heat.anchoredPosition = new Vector2(0, 190); heat.sizeDelta = new Vector2(160, 6); heatRect = heat;
            heatGroup = heat.gameObject.AddComponent<CanvasGroup>(); heatGroup.alpha = 0;
            var hb = Img("Back", heat, new Color(0, 0, 0, .4f)); Fill(hb.rectTransform, -2, -2);
            heatFill = Img("Fill", heat, Ember); Fill(heatFill.rectTransform); heatFill.sprite = null; heatFill.type = Image.Type.Filled; heatFill.fillMethod = Image.FillMethod.Horizontal; heatFill.fillOrigin = 0;
            timer = Label(hud.transform, "", sans, 30, Cream, TextAnchor.MiddleRight); timer.name = "Timer"; Anchor(timer.rectTransform, new Vector2(1, 1), new Vector2(-50, -56), new Vector2(340, 44), new Vector2(1, .5f));
            timer.gameObject.AddComponent<Shadow>();
            timerTag = Label(hud.transform, "ASSISTED", sans, 19, Ember, TextAnchor.MiddleRight); timerTag.name = "Assisted"; Anchor(timerTag.rectTransform, new Vector2(1, 1), new Vector2(-50, -88), new Vector2(340, 26), new Vector2(1, .5f));
            splitText = Label(hud.transform, "", sans, 24, Dim, TextAnchor.MiddleRight); splitText.name = "Split"; Anchor(splitText.rectTransform, new Vector2(1, 1), new Vector2(-50, -118), new Vector2(560, 32), new Vector2(1, .5f));
            splitGroup = splitText.gameObject.AddComponent<CanvasGroup>(); splitGroup.alpha = 0;
            hint = Label(hud.transform, "", sans, 28, Cream, TextAnchor.MiddleCenter); Anchor(hint.rectTransform, new Vector2(.5f, 0), new Vector2(0, 230), new Vector2(1600, 44));
            hint.gameObject.AddComponent<Shadow>(); hintGroup = hint.gameObject.AddComponent<CanvasGroup>(); hintGroup.alpha = 0;
        }

        void BuildCard()
        {
            var c = Rect("Zone card", safe, new Vector2(.5f, .5f), new Vector2(.5f, .5f)); c.anchoredPosition = new Vector2(0, 250); c.sizeDelta = new Vector2(1400, 260);
            card = c.gameObject.AddComponent<CanvasGroup>(); card.alpha = 0; card.blocksRaycasts = false;
            var sh = Img("Shade", c, new Color(0, 0, 0, .35f)); sh.sprite = soft; Fill(sh.rectTransform, -60, -10);
            cardAlt = Label(c, "", sans, 26, Ember, TextAnchor.MiddleCenter); Anchor(cardAlt.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 80), new Vector2(1200, 40));
            cardName = Label(c, "", serif, 96, Cream, TextAnchor.MiddleCenter); Anchor(cardName.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 6), new Vector2(1400, 130));
            cardName.gameObject.AddComponent<Shadow>().effectDistance = new Vector2(0, -3);
            cardSub = Label(c, "", sans, 32, Dim, TextAnchor.MiddleCenter); Anchor(cardSub.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -74), new Vector2(1400, 50));
            cardDelta = Label(c, "", sans, 26, Cream, TextAnchor.MiddleCenter); Anchor(cardDelta.rectTransform, new Vector2(.5f, .5f), new Vector2(0, -122), new Vector2(1400, 40));
        }

        void BuildToast()
        {
            var b = Img("Toast", safe, Ink); b.sprite = round; b.type = Image.Type.Sliced; Anchor(b.rectTransform, new Vector2(.5f, 1), new Vector2(0, -80), new Vector2(420, 60));
            toastGroup = b.gameObject.AddComponent<CanvasGroup>(); toastGroup.alpha = 0; toastGroup.blocksRaycasts = false;
            toast = Label(b.transform, "", sans, 30, Cream, TextAnchor.MiddleCenter); Fill(toast.rectTransform);
        }

        // ---------------------------------------------------------------- touch

        RectTransform stickBase, stickKnob, jumpButton; Image jumpImage, jumpGlyph, knobImage, stickImage;
        int moveId = -1, lookId = -1, jumpId = -1; Vector2 moveOrigin;
        static readonly HashSet<int> seen = new HashSet<int>();
        public static bool TouchUi => Application.isMobilePlatform || Args.Has("-mw-touch");
        static readonly float[] TouchSizes = { .85f, 1, 1.2f }, TouchAlphas = { .6f, 1, 1.5f };
        float touchK = 1, touchA = 1;
        Vector2 StickHome => new Vector2(260, 250) * touchK;
        void BuildTouch()
        {
            touch = Rect("Touch", safe, Vector2.zero, Vector2.one).gameObject;
            stickImage = Img("Stick", touch.transform, new Color(1, 1, 1, .12f)); stickImage.sprite = dot; stickBase = stickImage.rectTransform; stickBase.anchorMin = stickBase.anchorMax = Vector2.zero;
            knobImage = Img("Knob", stickBase, new Color(1, 1, 1, .4f)); knobImage.sprite = dot; stickKnob = knobImage.rectTransform; Anchor(stickKnob, new Vector2(.5f, .5f), Vector2.zero, new Vector2(100, 100));
            jumpImage = Img("Jump", touch.transform, new Color(1, .66f, .3f, .35f)); jumpImage.sprite = dot; jumpButton = jumpImage.rectTransform;
            jumpButton.anchorMin = jumpButton.anchorMax = new Vector2(1, 0);
            jumpGlyph = Img("Lantern", jumpButton, Cream); jumpGlyph.sprite = Lantern(); jumpGlyph.preserveAspect = true; Anchor(jumpGlyph.rectTransform, new Vector2(.5f, .5f), new Vector2(0, 4), new Vector2(104, 104));
            ApplyTouch();
            var pb = Img("Pause", touch.transform, new Color(0, 0, 0, .3f)); pb.sprite = dot; Anchor(pb.rectTransform, new Vector2(1, 1), new Vector2(-80, -80), new Vector2(90, 90));
            var pl = Label(pb.transform, "II", sans, 34, Cream, TextAnchor.MiddleCenter); Fill(pl.rectTransform); pl.raycastTarget = false;
            var btn = pb.gameObject.AddComponent<Button>(); btn.onClick.AddListener(() => In.TouchPause = true); btn.navigation = new Navigation { mode = Navigation.Mode.None };
        }

        /// For tests: build the touch controls on a computer, and run one frame of them.
        public void EnsureTouch() { if (!touch) BuildTouch(); }
        public void TouchTick() => Touch();
        public Vector2 JumpCentre => RectTransformUtility.WorldToScreenPoint(null, jumpButton.position);

        /// Size and strength of the touch buttons, from the Controls tab.
        public void ApplyTouch()
        {
            if (!touch) return;
            var s = Save.Data.settings;
            touchK = TouchSizes[Mathf.Clamp(s.touchSize, 0, 2)]; touchA = TouchAlphas[Mathf.Clamp(s.touchOpacity, 0, 2)];
            stickBase.sizeDelta = Vector2.one * 230 * touchK; stickKnob.sizeDelta = Vector2.one * 100 * touchK;
            if (moveId < 0) stickBase.anchoredPosition = StickHome;
            jumpButton.sizeDelta = Vector2.one * 190 * touchK; jumpButton.anchoredPosition = new Vector2(-230, 230) * touchK;
            stickImage.color = new Color(1, 1, 1, .12f * touchA); knobImage.color = new Color(1, 1, 1, Mathf.Min(1, .4f * touchA));
            jumpGlyph.rectTransform.sizeDelta = Vector2.one * 104 * touchK; jumpGlyph.color = new Color(Cream.r, Cream.g, Cream.b, Mathf.Min(1, .85f * touchA));
            JumpTint(false);
        }
        void JumpTint(bool held) => jumpImage.color = new Color(1, .66f, .3f, Mathf.Min(1, (held ? .6f : .35f) * touchA));
        bool jumpWasHeld;

        void Touch()
        {
            var ts = UnityEngine.InputSystem.Touchscreen.current; if (ts == null) return;
            float scale = canvas.scaleFactor; bool jumpHeld = false; Vector2 move = Vector2.zero;
            seen.Clear();
            foreach (var t in ts.touches)
            {
                if (!t.isInProgress) continue;
                int id = t.touchId.ReadValue(); seen.Add(id);
                Vector2 pos = t.position.ReadValue();
                var phase = t.phase.ReadValue();
                if (phase == UnityEngine.InputSystem.TouchPhase.Began)
                {
                    Vector2 jp = RectTransformUtility.WorldToScreenPoint(null, jumpButton.position);
                    if ((pos - jp).magnitude < 120 * touchK * scale) { jumpId = id; In.TouchJumpDown = true; }
                    else if (pos.y > Screen.height * .82f && pos.x > Screen.width * .85f) { }
                    else if (pos.x < Screen.width * .42f) { moveId = id; moveOrigin = pos; }
                    else lookId = id;
                }
                if (id == jumpId) jumpHeld = true;
                if (id == moveId)
                {
                    Vector2 d = (pos - moveOrigin) / (95 * scale);
                    if (d.magnitude > 1.4f) { moveOrigin = pos - d.normalized * 1.4f * 95 * scale; d = d.normalized * 1.4f; }
                    move = In.Dead(Vector2.ClampMagnitude(d, 1), In.StickDead);
                    stickBase.position = moveOrigin; stickKnob.anchoredPosition = Vector2.ClampMagnitude(d, 1) * 80 * touchK;
                }
                if (id == lookId) In.TouchLook += In.TouchLookDelta(t.delta.ReadValue(), scale);
            }
            if (moveId >= 0 && !seen.Contains(moveId)) { moveId = -1; stickKnob.anchoredPosition = Vector2.zero; stickBase.anchoredPosition = StickHome; }
            if (!seen.Contains(lookId)) lookId = -1;
            if (!seen.Contains(jumpId)) jumpId = -1;
            In.TouchMove = move; In.TouchJump = jumpHeld;
            if (jumpHeld != jumpWasHeld) { jumpWasHeld = jumpHeld; JumpTint(jumpHeld); }
        }

        // ---------------------------------------------------------------- building blocks

        /// Screenshots lay the UI out for their own size; 0 x 0 goes back to the real screen. SafeInsets (left, right,
        /// bottom, top, in pixels) pretend to be a phone's notch and home bar while a shot is laid out.
        public static Vector4 SafeInsets;
        Vector2Int fitSize;
        public int W => fitSize.x > 0 ? fitSize.x : Screen.width;
        public int H => fitSize.x > 0 ? fitSize.y : Screen.height;
        public void Fit(int w, int h) { fitSize = new Vector2Int(w, h); FitSafe(); }
        void FitSafe()
        {
            if (W <= 0 || H <= 0) return;
            var s = fitSize.x > 0 ? new UnityEngine.Rect(SafeInsets.x, SafeInsets.z, W - SafeInsets.x - SafeInsets.y, H - SafeInsets.z - SafeInsets.w) : Screen.safeArea;
            safe.anchorMin = new Vector2(s.xMin / W, s.yMin / H);
            safe.anchorMax = new Vector2(s.xMax / W, s.yMax / H);
        }
        Rect lastSafe;
        void LateUpdate() { if (fitSize.x == 0 && Screen.safeArea != lastSafe) { lastSafe = Screen.safeArea; FitSafe(); } }

        static RectTransform Rect(string name, Transform parent, Vector2 min, Vector2 max)
        {
            var g = new GameObject(name, typeof(RectTransform)); var r = (RectTransform)g.transform; r.SetParent(parent, false);
            r.anchorMin = min; r.anchorMax = max; r.offsetMin = r.offsetMax = Vector2.zero; return r;
        }
        static void Fill(RectTransform r, float x = 0, float y = 0) { r.anchorMin = Vector2.zero; r.anchorMax = Vector2.one; r.offsetMin = new Vector2(x, y); r.offsetMax = new Vector2(-x, -y); }
        static void Anchor(RectTransform r, Vector2 anchor, Vector2 pos, Vector2 size, Vector2? pivot = null)
        {
            r.anchorMin = r.anchorMax = anchor; r.pivot = pivot ?? new Vector2(.5f, .5f); r.anchoredPosition = pos; r.sizeDelta = size;
        }
        static Image Img(string name, Transform parent, Color c)
        {
            var r = Rect(name, parent, Vector2.zero, Vector2.one); var i = r.gameObject.AddComponent<Image>(); i.color = c; i.raycastTarget = false; return i;
        }
        static Text Label(Transform parent, string s, Font f, int size, Color c, TextAnchor a)
        {
            var r = Rect("Text", parent, Vector2.zero, Vector2.one); var t = r.gameObject.AddComponent<Text>();
            t.font = f; t.fontSize = size; t.color = c; t.alignment = a; t.text = s; t.raycastTarget = false; t.supportRichText = true;
            t.horizontalOverflow = HorizontalWrapMode.Wrap; t.verticalOverflow = VerticalWrapMode.Overflow;
            return t;
        }
        static RectTransform Menu(Transform parent, Vector2 anchor, Vector2 pos, Vector2 pivot, TextAnchor align = TextAnchor.UpperLeft, float spacing = 8)
        {
            var r = Rect("Menu", parent, anchor, anchor); r.pivot = pivot; r.anchoredPosition = pos; r.sizeDelta = new Vector2(900, 600);
            var v = r.gameObject.AddComponent<VerticalLayoutGroup>(); v.childAlignment = align; v.spacing = spacing; v.childForceExpandHeight = false; v.childForceExpandWidth = false; v.childControlHeight = v.childControlWidth = true;
            if (pivot.y < .99f) { r.pivot = new Vector2(pivot.x, 1); }
            return r;
        }
        Button Btn(Transform menu, string name, string label, Action click)
        {
            var bg = Img(name, menu, Color.white); bg.sprite = round; bg.type = Image.Type.Sliced; bg.raycastTarget = true;
            var le = bg.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 64; le.preferredWidth = 620;
            var t = Label(bg.transform, label, sans, 36, Cream, TextAnchor.MiddleLeft); Fill(t.rectTransform, 26, 0);
            var b = bg.gameObject.AddComponent<Button>(); Tint(b, bg);
            b.onClick.AddListener(() => { Sfx.Ui("ui_select"); click(); });
            return b;
        }
        Row Opt(Transform menu, string label, Func<string> get, Action<int> step)
        {
            var bg = Img(label, menu, Color.white); bg.sprite = round; bg.type = Image.Type.Sliced; bg.raycastTarget = true;
            var le = bg.gameObject.AddComponent<LayoutElement>(); le.preferredHeight = 56; le.preferredWidth = 760;
            var t = Label(bg.transform, label, sans, 32, Cream, TextAnchor.MiddleLeft); Fill(t.rectTransform, 26, 0);
            var v = Label(bg.transform, "", sans, 32, Ember, TextAnchor.MiddleRight); Fill(v.rectTransform, 26, 0);
            var r = bg.gameObject.AddComponent<Row>(); r.get = get; r.step = i => { step(i); Game.I?.ApplySettings(); Save.Write(); RefreshSettings(); }; r.value = v; Tint(r, bg);
            return r;
        }
        static void Tint(Selectable s, Image bg)
        {
            s.targetGraphic = bg; s.transition = Selectable.Transition.ColorTint;
            var c = s.colors; c.normalColor = new Color(1, 1, 1, 0); c.highlightedColor = new Color(1, .7f, .35f, .22f); c.selectedColor = new Color(1, .7f, .35f, .3f);
            c.pressedColor = new Color(1, .7f, .35f, .5f); c.colorMultiplier = 1; c.fadeDuration = .08f; s.colors = c;
        }
        static GameObject FirstSelectable(GameObject p) { foreach (var s in p.GetComponentsInChildren<Selectable>()) if (s.gameObject.activeInHierarchy && s.navigation.mode != Navigation.Mode.None) return s.gameObject; return null; }
        void Select(GameObject g) { if (EventSystem.current) { EventSystem.current.SetSelectedGameObject(null); EventSystem.current.SetSelectedGameObject(g); } lastSelected = g; }

        /// The jump button's lantern: a ring to hang it by, a cap, a glass body with a flame inside, and a foot.
        static Sprite lantern;
        public static Sprite Lantern()
        {
            if (lantern) return lantern;
            const int n = 128;
            var tex = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[n * n]; float aa = 1.2f / n;
            float Box(Vector2 p, Vector2 c, Vector2 h, float r) { Vector2 q = new Vector2(Mathf.Abs(p.x - c.x), Mathf.Abs(p.y - c.y)) - h + Vector2.one * r; return new Vector2(Mathf.Max(q.x, 0), Mathf.Max(q.y, 0)).magnitude + Mathf.Min(Mathf.Max(q.x, q.y), 0) - r; }
            float Fill(float d) => Mathf.Clamp01(.5f - d / aa);
            for (int y = 0; y < n; y++) for (int x = 0; x < n; x++)
                {
                    var p = new Vector2((x + .5f) / n, (y + .5f) / n);
                    float ring = Mathf.Abs((p - new Vector2(.5f, .835f)).magnitude - .065f) - .022f; if (p.y < .80f) ring = 1;
                    float t = Mathf.InverseLerp(.72f, .79f, p.y);
                    float cap = Box(p, new Vector2(.5f, .755f), new Vector2(Mathf.Lerp(.23f, .13f, t), .035f), .015f);
                    float body = Box(p, new Vector2(.5f, .47f), new Vector2(.17f, .24f), .05f);
                    float glass = Box(p, new Vector2(.5f, .47f), new Vector2(.12f, .19f), .03f);
                    float foot = Box(p, new Vector2(.5f, .195f), new Vector2(.22f, .035f), .015f);
                    // flame: a round bottom drawn up to a point
                    Vector2 f = p - new Vector2(.5f, .42f); float up = Mathf.Clamp01(f.y / .17f);
                    float flame = f.y < 0 ? f.magnitude - .065f : Mathf.Abs(f.x) - .065f * (1 - up) * (1 - up * .2f); if (f.y > .17f) flame = Mathf.Max(flame, f.y - .17f);
                    float frame = Mathf.Max(body, -glass);
                    float a = Mathf.Max(Mathf.Max(Fill(ring), Fill(cap)), Mathf.Max(Fill(frame), Fill(foot)));
                    a = Mathf.Max(a, Fill(flame), Fill(glass) * .28f);
                    px[y * n + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            return lantern = Sprite.Create(tex, new UnityEngine.Rect(0, 0, n, n), new Vector2(.5f, .5f), 100);
        }

        static Sprite MakeRound(int size, int radius, bool feather)
        {
            var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
            var px = new Color32[size * size]; float h = size / 2f;
            for (int y = 0; y < size; y++) for (int x = 0; x < size; x++)
                {
                    float a;
                    if (feather) { float d = new Vector2(x + .5f - h, y + .5f - h).magnitude / h; a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a); }
                    else
                    {
                        float dx = Mathf.Max(0, Mathf.Abs(x + .5f - h) - (h - radius)), dy = Mathf.Max(0, Mathf.Abs(y + .5f - h) - (h - radius));
                        a = Mathf.Clamp01(radius - new Vector2(dx, dy).magnitude + .5f);
                    }
                    px[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
                }
            tex.SetPixels32(px); tex.Apply();
            float b = feather ? 0 : radius;
            return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(.5f, .5f), 100, 0, SpriteMeshType.FullRect, new Vector4(b, b, b, b));
        }

        // ---------------------------------------------------------------- layout check
        /// Checks every visible label on the current page and the HUD: text that doesn't fit its box, a settings row whose
        /// name runs into its value, and anything outside the screen. Logs 'MW LAYOUT ok' or one line per problem.
        public string Validate(string tag = "")
        {
            Canvas.ForceUpdateCanvases();
            var problems = new List<string>();
            var screen = root.rect; var rootT = (RectTransform)root;
            var corners = new Vector3[4];
            void Check(GameObject g)
            {
                foreach (var t in g.GetComponentsInChildren<Text>(false))
                {
                    if (string.IsNullOrEmpty(t.text) || !t.isActiveAndEnabled || t.GetComponentInParent<RectMask2D>()) continue;
                    var r = t.rectTransform.rect; string path = Path(t.transform);
                    bool oneLine = t.text.IndexOf('\n') < 0;
                    if (oneLine && t.preferredWidth > r.width + 2) problems.Add($"overflow {path} '{Short(t.text)}' {t.preferredWidth:0}>{r.width:0}");
                    else if (!oneLine && t.preferredHeight > r.height + 4 && t.verticalOverflow == VerticalWrapMode.Overflow && r.height > 0) problems.Add($"overflow {path} '{Short(t.text)}' h {t.preferredHeight:0}>{r.height:0}");
                    // on screen: the text's own glyph extent, not its box
                    t.rectTransform.GetWorldCorners(corners);
                    Vector2 a = rootT.InverseTransformPoint(corners[0]), b = rootT.InverseTransformPoint(corners[2]);
                    float pw = Mathf.Min(t.preferredWidth, r.width), cx = t.alignment is TextAnchor.UpperLeft or TextAnchor.MiddleLeft or TextAnchor.LowerLeft ? a.x + pw / 2 : t.alignment is TextAnchor.UpperRight or TextAnchor.MiddleRight or TextAnchor.LowerRight ? b.x - pw / 2 : (a.x + b.x) / 2;
                    if (cx - pw / 2 < screen.xMin - 1 || cx + pw / 2 > screen.xMax + 1 || b.y > screen.yMax + 1 || a.y < screen.yMin - 1) problems.Add($"offscreen {path} '{Short(t.text)}'");
                }
                foreach (var row in g.GetComponentsInChildren<Row>(false))
                {
                    var texts = row.GetComponentsInChildren<Text>(); if (texts.Length < 2) continue;
                    float need = texts[0].preferredWidth + texts[1].preferredWidth + 52 + 24;
                    if (need > ((RectTransform)row.transform).rect.width) problems.Add($"overlap {Path(row.transform)} {need:0}>{((RectTransform)row.transform).rect.width:0}");
                }
            }
            if (pages.TryGetValue(page, out var pg)) Check(pg);
            if (page == "hud") Check(hud);
            string res = problems.Count == 0 ? $"MW LAYOUT ok {tag} {page}" : string.Join("\n", problems.ConvertAll(x => $"MW LAYOUT {tag} {page} {x}"));
            Debug.Log(res);
            return res;
        }
        static string Short(string s) { s = s.Replace("\n", " / "); return s.Length > 40 ? s.Substring(0, 40) + "…" : s; }
        string Path(Transform t) { var s = t.name; while (t.parent && t.parent != root) { t = t.parent; s = t.name + "/" + s; } return s; }

        /// For screenshots at other sizes: what the page would look like on a screen this shape.
        public string CurrentPage => page;
        public void ShowPage(string p)
        {
            switch (p)
            {
                case "title": Title(); break;
                case "hud": Hud(); break;
                case "pause": Pause(); break;
                case "stats": ShowStats("pause"); break;
                case "confirm": ShowConfirm(); break;
                case "credits": Credits(); break;
                case "loading": Loading(true); break;
                default:
                    if (p.StartsWith("settings")) { OpenSettings("pause"); SetTab(p.Length > 8 ? int.Parse(p.Substring(8)) : 0, false); }
                    break;
            }
        }

        public static string Clock(double secs)
        {
            var t = TimeSpan.FromSeconds(secs);
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}" : $"{t.Minutes}:{t.Seconds:00}";
        }
        /// The speedrun clock: m:ss.ff, or h:mm:ss.f past an hour.
        public static string Precise(double secs)
        {
            if (secs < 0) secs = 0;
            var t = TimeSpan.FromSeconds(secs);
            return t.TotalHours >= 1 ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}.{t.Milliseconds / 100}" : $"{(int)t.TotalMinutes}:{t.Seconds:00}.{t.Milliseconds / 10:00}";
        }
        /// A split delta: −12.34 or +1:02.50.
        public static string Delta(double d)
        {
            string sign = d <= 0 ? "−" : "+"; d = Math.Abs(d); var t = TimeSpan.FromSeconds(d);
            return d < 60 ? $"{sign}{(int)d}.{t.Milliseconds / 10:00}" : sign + Precise(d);
        }
        static string Roman(int n) => n switch { 1 => "I", 2 => "II", 3 => "III", 4 => "IV", 5 => "V", 6 => "VI", 7 => "VII", 8 => "VIII", 9 => "IX", 10 => "X", 11 => "XI", 12 => "XII", _ => n.ToString() };
    }

    /// A settings line: left and right change it, select or click steps it on.
    public class Row : Selectable, ISubmitHandler, IPointerClickHandler
    {
        public Func<string> get; public Action<int> step; public Text value;
        public void Refresh() { if (value != null && get != null) value.text = "‹  " + get() + "  ›"; }
        void Change(int i) { step?.Invoke(i); Refresh(); Sfx.Ui("ui_move", .5f); }
        public override void OnMove(AxisEventData e)
        {
            if (e.moveDir == MoveDirection.Left) { Change(-1); e.Use(); return; }
            if (e.moveDir == MoveDirection.Right) { Change(1); e.Use(); return; }
            base.OnMove(e);
        }
        public void OnSubmit(BaseEventData e) => Change(1);
        public void OnPointerClick(PointerEventData e)
        {
            var r = (RectTransform)transform;
            RectTransformUtility.ScreenPointToLocalPointInRectangle(r, e.position, e.pressEventCamera, out var lp);
            float x = (lp.x - r.rect.xMin) / r.rect.width;
            Change(x > .62f && x < .82f ? -1 : 1);
        }
    }
}
