using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.UI;

namespace Aerofield
{
    /// <summary>
    /// Procedural uGUI workstation HUD for AEROFIELD Basic Level (AC 107-005D).
    /// </summary>
    public class AerofieldHUD : MonoBehaviour
    {
        public AerofieldApp App;
        public MinimapRenderer Minimap;
        public VirtualStickUI LeftStick;
        public VirtualStickUI RightStick;

        private Font _font;
        private GameObject _headerBar;
        private GameObject _sidebar;
        private GameObject _footer;
        private GameObject _pausedOverlay;
        private GameObject _modalBackdrop;
        private Text _modalTitle;
        private Text _modalBody;
        private Button _modalExportBtn;

        private Text _timeText;
        private Text _liveBadge;
        private Text _titleText;
        private Text _promptText;
        private Text _detailText;
        private Text _hintText;
        private Text _progressText;
        private Text _statusText;
        private Image _progressFill;
        private readonly List<Text> _statValues = new List<Text>();
        private readonly List<Button> _moduleButtons = new List<Button>();
        private readonly List<Button> _cameraButtons = new List<Button>();

        private Button _primaryBtn;
        private Text _primaryBtnText;
        private Button _pauseBtn;
        private Text _pauseBtnText;
        private Button _emergencyBtn;
        private Text _emergencyBtnText;
        private Button _repeatBtn;
        private Button _skipBtn;
        private Button _modeBtn;
        private Button _levelBtn;
        private Button _assistBtn;
        private Button _windBtn;
        private Toggle _routeToggle;
        private Toggle _mapToggle;
        private Toggle _sticksToggle;
        private GameObject _minimapBox;
        private GameObject _sticksRow;

        private static Color Hex(string h)
        {
            ColorUtility.TryParseHtmlString("#" + h, out Color c);
            return c;
        }

        public void Initialize(AerofieldApp app)
        {
            App = app;
            _font = Resources.Load<Font>("Fonts/NotoSansTC");
            if (_font == null) _font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            var canvasGo = new GameObject("WorkstationCanvas");
            canvasGo.transform.SetParent(transform, false);
            var canvas = canvasGo.AddComponent<Canvas>();
            canvas.renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.AddComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1440f, 900f);
            scaler.matchWidthOrHeight = 0.5f;
            canvasGo.AddComponent<GraphicRaycaster>();

            BuildHeader(canvasGo.transform);
            BuildSidebar(canvasGo.transform);
            BuildViewportOverlay(canvasGo.transform);
            BuildFooter(canvasGo.transform);
            BuildPauseOverlay(canvasGo.transform);
            BuildModal(canvasGo.transform);

            RefreshUI();
        }

        private RectTransform MakePanel(Transform parent, string name, Color bg, Vector2 anchorMin, Vector2 anchorMax, Vector2 offsetMin, Vector2 offsetMax)
        {
            var go = new GameObject(name);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchorMin;
            rt.anchorMax = anchorMax;
            rt.offsetMin = offsetMin;
            rt.offsetMax = offsetMax;
            var img = go.AddComponent<Image>();
            img.color = bg;
            return rt;
        }

        private Text MakeText(Transform parent, string content, int size, Color color, TextAnchor align = TextAnchor.MiddleLeft, float preferredHeight = -1f)
        {
            var go = new GameObject("Text");
            go.transform.SetParent(parent, false);
            var t = go.AddComponent<Text>();
            t.font = _font;
            t.text = content;
            t.fontSize = size;
            t.color = color;
            t.alignment = align;
            t.horizontalOverflow = HorizontalWrapMode.Wrap;
            t.verticalOverflow = VerticalWrapMode.Overflow;
            if (preferredHeight > 0f)
            {
                var le = go.AddComponent<LayoutElement>();
                le.minHeight = preferredHeight;
                le.preferredHeight = preferredHeight;
            }
            return t;
        }

        private Button MakeButton(Transform parent, string label, Action onClick, Color bg, Color fg, float height = 36f)
        {
            var go = new GameObject("Btn_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = bg;
            var btn = go.AddComponent<Button>();
            btn.targetGraphic = img;
            btn.onClick.AddListener(() => onClick?.Invoke());
            var le = go.AddComponent<LayoutElement>();
            le.minHeight = height;
            le.preferredHeight = height;

            Text t = MakeText(go.transform, label, 13, fg, TextAnchor.MiddleCenter);
            RectTransform trt = t.GetComponent<RectTransform>();
            trt.anchorMin = Vector2.zero;
            trt.anchorMax = Vector2.one;
            trt.offsetMin = new Vector2(8f, 2f);
            trt.offsetMax = new Vector2(-8f, -2f);
            return btn;
        }

        private void BuildHeader(Transform root)
        {
            RectTransform bar = MakePanel(root, "HeaderBar", Hex("f3f5f0"), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -64f), Vector2.zero);
            _headerBar = bar.gameObject;
            var hl = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.padding = new RectOffset(18, 18, 10, 10);
            hl.spacing = 12;
            hl.childControlWidth = false;
            hl.childControlHeight = true;
            hl.childAlignment = TextAnchor.MiddleLeft;

            Text brand = MakeText(bar, "AEROFIELD  |  無人多旋翼機基本級術科模擬器 (Unity)", 18, Hex("23383e"));
            brand.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _timeText = MakeText(bar, "飛行時限 30:00", 13, Hex("6e817c"), TextAnchor.MiddleRight);
            _timeText.gameObject.AddComponent<LayoutElement>().minWidth = 130f;

            Button rec = MakeButton(bar, "訓練紀錄", ShowResultsModal, Color.white, Hex("23383e"), 34f);
            rec.gameObject.AddComponent<LayoutElement>().minWidth = 96f;

            Button aud = MakeButton(bar, "聲音開關", () => App.ToggleAudioQuick(), Color.white, Hex("23383e"), 34f);
            aud.gameObject.AddComponent<LayoutElement>().minWidth = 96f;

            Button help = MakeButton(bar, "操作說明", ShowHelpModal, Color.white, Hex("23383e"), 34f);
            help.gameObject.AddComponent<LayoutElement>().minWidth = 96f;
        }

        private void BuildSidebar(Transform root)
        {
            RectTransform panel = MakePanel(root, "Sidebar", Color.white, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(16f, 16f), new Vector2(292f, -74f));
            _sidebar = panel.gameObject;
            var vl = panel.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(14, 14, 12, 12);
            vl.spacing = 5;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandHeight = false;

            MakeText(panel, "訓練科目（A–G 基本級）", 15, Hex("23383e"), TextAnchor.MiddleLeft, 24f);

            _moduleButtons.Clear();
            for (int i = 0; i < 7; i++)
            {
                int idx = i;
                ModuleInfo m = TrainingSpec.Modules[i];
                Button b = MakeButton(panel, $"{m.Code}  {m.Title}", () => App.ChooseModule(idx), Color.white, Hex("23383e"), 36f);
                b.GetComponentInChildren<Text>().alignment = TextAnchor.MiddleLeft;
                _moduleButtons.Add(b);
            }

            MakeText(panel, "訓練設定（點擊切換）", 14, Hex("23383e"), TextAnchor.MiddleLeft, 24f);
            _modeBtn = MakeButton(panel, "練習方式：導引練習", () => App.CycleMode(), Hex("f5f7f3"), Hex("23383e"), 32f);
            _levelBtn = MakeButton(panel, "考場級別：I 級 (80×20m)", () => App.CycleLevel(), Hex("f5f7f3"), Hex("23383e"), 32f);
            _assistBtn = MakeButton(panel, "飛行模式：定位模式（註記）", () => App.CycleAssist(), Hex("f5f7f3"), Hex("23383e"), 32f);
            _windBtn = MakeButton(panel, "來風方向：左側 270°", () => App.CycleWind(), Hex("f5f7f3"), Hex("23383e"), 32f);

            MakeButton(panel, "開始新訓練", () => App.ResetSession(), Hex("eef2ec"), Hex("23383e"), 34f);
            MakeText(panel, "S：練習完成（不代表正式鑑評）。\n30 分鐘計時不含 A／G 檢查。", 11, Hex("6e817c"), TextAnchor.UpperLeft, 34f);
        }

        private void BuildViewportOverlay(Transform root)
        {
            // Top-left live badge + top-right cameras
            RectTransform topBar = MakePanel(root, "FieldTopBar", new Color(0f, 0f, 0f, 0f), new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(308f, -118f), new Vector2(-18f, -74f));
            var hl = topBar.gameObject.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 8;
            hl.childControlWidth = false;
            hl.childControlHeight = true;

            RectTransform pill = MakePanel(topBar, "LivePill", Hex("1f373e"), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            pill.gameObject.AddComponent<LayoutElement>().minWidth = 220f;
            _liveBadge = MakeText(pill, "LIVE / I級 · 定位 · 風270°", 12, Color.white, TextAnchor.MiddleCenter);
            Stretch(_liveBadge.GetComponent<RectTransform>());

            var spacer = new GameObject("Spacer");
            spacer.transform.SetParent(topBar, false);
            spacer.AddComponent<LayoutElement>().flexibleWidth = 1f;

            string[][] cams = { new[] { "目視", "observer" }, new[] { "跟隨", "follow" }, new[] { "FPV", "fpv" }, new[] { "俯視", "top" } };
            _cameraButtons.Clear();
            foreach (string[] c in cams)
            {
                string mode = c[1];
                Button cb = MakeButton(topBar, c[0], () => App.SetCamera(mode), Color.white, Hex("23383e"), 32f);
                cb.gameObject.AddComponent<LayoutElement>().minWidth = 60f;
                _cameraButtons.Add(cb);
            }
            Button fs = MakeButton(topBar, "全螢幕", () => App.ToggleFullscreenField(), Color.white, Hex("23383e"), 32f);
            fs.gameObject.AddComponent<LayoutElement>().minWidth = 68f;

            // Minimap top-right
            RectTransform mapPanel = MakePanel(root, "MinimapBox", new Color(0.075f, 0.15f, 0.18f, 0.9f), new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-246f, -304f), new Vector2(-22f, -130f));
            _minimapBox = mapPanel.gameObject;
            var rawGo = new GameObject("MinimapRaw");
            rawGo.transform.SetParent(mapPanel, false);
            var raw = rawGo.AddComponent<RawImage>();
            Stretch(rawGo.GetComponent<RectTransform>());
            Minimap = rawGo.AddComponent<MinimapRenderer>();
            Minimap.Initialize(raw, App.Engine);

            // Virtual sticks (hidden by default)
            RectTransform sticks = MakePanel(root, "VirtualSticks", new Color(0f, 0f, 0f, 0f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(316f, 250f), new Vector2(-24f, 400f));
            _sticksRow = sticks.gameObject;
            LeftStick = CreateStick(sticks, "高度 / 轉向", new Vector2(0f, 0.5f), new Vector2(80f, 0f), v => App.Controls.LeftStick = v);
            RightStick = CreateStick(sticks, "前後 / 平移", new Vector2(1f, 0.5f), new Vector2(-80f, 0f), v => App.Controls.RightStick = v);
            _sticksRow.SetActive(false);

            // Telemetry Strip
            RectTransform telem = MakePanel(root, "TelemetryBar", new Color(0.09f, 0.18f, 0.20f, 0.94f), new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(308f, 184f), new Vector2(-18f, 244f));
            var thl = telem.gameObject.AddComponent<HorizontalLayoutGroup>();
            thl.padding = new RectOffset(14, 14, 8, 8);
            thl.spacing = 12;
            thl.childControlWidth = true;
            thl.childControlHeight = true;

            string[] captions = { "高度 m", "水平速度 m/s", "升降 m/s", "航向 °", "電量 %", "訓練時間" };
            _statValues.Clear();
            foreach (string cap in captions)
            {
                var cell = new GameObject("Stat_" + cap);
                cell.transform.SetParent(telem, false);
                var cvl = cell.AddComponent<VerticalLayoutGroup>();
                cvl.childControlWidth = true;
                cvl.childControlHeight = true;
                MakeText(cell.transform, cap, 10, Hex("a9c1b7"));
                _statValues.Add(MakeText(cell.transform, "0.0", 20, Hex("f3f6e8")));
            }
            _pauseBtn = MakeButton(telem, "暫停  P", () => App.TogglePause(), Color.white, Hex("23383e"), 36f);
            _pauseBtnText = _pauseBtn.GetComponentInChildren<Text>();
            _pauseBtn.gameObject.AddComponent<LayoutElement>().minWidth = 90f;
        }

        private VirtualStickUI CreateStick(Transform parent, string caption, Vector2 anchor, Vector2 pos, Action<Vector2> onMove)
        {
            var go = new GameObject("Stick_" + caption);
            go.transform.SetParent(parent, false);
            var rt = go.AddComponent<RectTransform>();
            rt.anchorMin = anchor;
            rt.anchorMax = anchor;
            rt.sizeDelta = new Vector2(124f, 124f);
            rt.anchoredPosition = pos;
            var bg = go.AddComponent<Image>();
            bg.color = new Color(0.08f, 0.16f, 0.19f, 0.72f);

            var knobGo = new GameObject("Knob");
            knobGo.transform.SetParent(go.transform, false);
            var krt = knobGo.AddComponent<RectTransform>();
            krt.anchorMin = new Vector2(0.5f, 0.5f);
            krt.anchorMax = new Vector2(0.5f, 0.5f);
            krt.sizeDelta = new Vector2(36f, 36f);
            knobGo.AddComponent<Image>().color = Hex("ea773d");

            Text cap = MakeText(go.transform, caption, 11, Hex("e7efeb"), TextAnchor.LowerCenter);
            Stretch(cap.GetComponent<RectTransform>());

            var stick = go.AddComponent<VirtualStickUI>();
            stick.Knob = krt;
            stick.Moved += onMove;
            return stick;
        }

        private void BuildFooter(Transform root)
        {
            RectTransform foot = MakePanel(root, "FooterPanel", Color.white, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(308f, 12f), new Vector2(-18f, 178f));
            _footer = foot.gameObject;
            var vl = foot.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(16, 16, 8, 8);
            vl.spacing = 4;
            vl.childControlWidth = true;
            vl.childControlHeight = true;
            vl.childForceExpandHeight = false;

            _titleText = MakeText(foot, "", 17, Hex("23383e"), TextAnchor.MiddleLeft, 24f);
            _promptText = MakeText(foot, "", 13, Hex("23383e"), TextAnchor.MiddleLeft, 22f);
            _detailText = MakeText(foot, "", 12, Hex("6e817c"), TextAnchor.MiddleLeft, 18f);
            _hintText = MakeText(foot, "", 12, Hex("be5e2e"), TextAnchor.MiddleLeft, 18f);

            var progRow = new GameObject("ProgressRow");
            progRow.transform.SetParent(foot, false);
            var phl = progRow.AddComponent<HorizontalLayoutGroup>();
            phl.spacing = 10;
            phl.childControlHeight = true;
            phl.childControlWidth = false;
            var progLe = progRow.AddComponent<LayoutElement>();
            progLe.minHeight = 14f;
            progLe.preferredHeight = 14f;

            _progressText = MakeText(progRow.transform, "準備就緒", 11, Hex("6e817c"));
            _progressText.gameObject.AddComponent<LayoutElement>().minWidth = 210f;

            RectTransform barBg = MakePanel(progRow.transform, "BarBg", Hex("eef2e9"), Vector2.zero, Vector2.zero, Vector2.zero, Vector2.zero);
            barBg.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1f;
            var fillGo = new GameObject("Fill");
            fillGo.transform.SetParent(barBg, false);
            var frt = fillGo.AddComponent<RectTransform>();
            frt.anchorMin = Vector2.zero;
            frt.anchorMax = Vector2.one;
            frt.offsetMin = Vector2.zero;
            frt.offsetMax = Vector2.zero;
            _progressFill = fillGo.AddComponent<Image>();
            _progressFill.color = Hex("ea773d");
            _progressFill.type = Image.Type.Filled;
            _progressFill.fillMethod = Image.FillMethod.Horizontal;

            var actRow = new GameObject("ActionsRow");
            actRow.transform.SetParent(foot, false);
            var ahl = actRow.AddComponent<HorizontalLayoutGroup>();
            ahl.spacing = 8;
            ahl.childControlWidth = false;
            ahl.childControlHeight = true;
            actRow.AddComponent<LayoutElement>().minHeight = 36f;

            _primaryBtn = MakeButton(actRow.transform, "開始科目  Enter", () => App.PrimaryAction(), Hex("ea773d"), Color.white, 34f);
            _primaryBtnText = _primaryBtn.GetComponentInChildren<Text>();
            _primaryBtn.gameObject.AddComponent<LayoutElement>().minWidth = 156f;

            _emergencyBtn = MakeButton(actRow.transform, "緊急返航  R", () => App.EmergencyAction(), Hex("f5f7f3"), Hex("23383e"), 34f);
            _emergencyBtnText = _emergencyBtn.GetComponentInChildren<Text>();
            _emergencyBtn.gameObject.AddComponent<LayoutElement>().minWidth = 112f;

            _repeatBtn = MakeButton(actRow.transform, "重練", () => App.RepeatModule(), Hex("f5f7f3"), Hex("23383e"), 34f);
            _repeatBtn.gameObject.AddComponent<LayoutElement>().minWidth = 72f;

            _skipBtn = MakeButton(actRow.transform, "略過", () => App.SkipModule(), Hex("f5f7f3"), Hex("23383e"), 34f);
            _skipBtn.gameObject.AddComponent<LayoutElement>().minWidth = 72f;

            var sp = new GameObject("Spacer");
            sp.transform.SetParent(actRow.transform, false);
            sp.AddComponent<LayoutElement>().flexibleWidth = 1f;

            _routeToggle = MakeToggle(actRow.transform, "航線", true, v => { App.Scene.ShowRoute = v; Minimap.ShowRoute = v; });
            _mapToggle = MakeToggle(actRow.transform, "俯視圖", true, v => _minimapBox.SetActive(v));
            _sticksToggle = MakeToggle(actRow.transform, "搖桿", false, v =>
            {
                _sticksRow.SetActive(v);
                LeftStick.Release();
                RightStick.Release();
                App.Controls.Reset();
            });

            _statusText = MakeText(foot, "", 11, Hex("6e817c"), TextAnchor.MiddleLeft, 16f);
        }

        private Toggle MakeToggle(Transform parent, string label, bool initial, Action<bool> onChanged)
        {
            var go = new GameObject("Toggle_" + label);
            go.transform.SetParent(parent, false);
            var img = go.AddComponent<Image>();
            img.color = initial ? Hex("fff0e5") : Hex("f2f4f0");
            var tgl = go.AddComponent<Toggle>();
            tgl.isOn = initial;
            tgl.targetGraphic = img;
            tgl.onValueChanged.AddListener(v =>
            {
                img.color = v ? Hex("fff0e5") : Hex("f2f4f0");
                onChanged?.Invoke(v);
            });
            go.AddComponent<LayoutElement>().minWidth = 68f;
            Text txt = MakeText(go.transform, label, 12, Hex("23383e"), TextAnchor.MiddleCenter);
            Stretch(txt.GetComponent<RectTransform>());
            return tgl;
        }

        private void BuildPauseOverlay(Transform root)
        {
            RectTransform box = MakePanel(root, "PausedOverlay", new Color(0.09f, 0.17f, 0.19f, 0.95f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-150f, -60f), new Vector2(150f, 60f));
            _pausedOverlay = box.gameObject;
            var vl = box.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(18, 18, 16, 16);
            vl.spacing = 8;
            vl.childControlWidth = true;
            vl.childControlHeight = false;
            MakeText(box, "訓練已暫停", 19, Color.white, TextAnchor.MiddleCenter);
            MakeText(box, "放開按鍵後，按 P 或點擊繼續", 11, Hex("bbcfc2"), TextAnchor.MiddleCenter);
            MakeButton(box, "繼續訓練", () => App.TogglePause(), Hex("ea773d"), Color.white, 34f);
            _pausedOverlay.SetActive(false);
        }

        private void BuildModal(Transform root)
        {
            RectTransform bg = MakePanel(root, "ModalBackdrop", new Color(0f, 0f, 0f, 0.55f), Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
            _modalBackdrop = bg.gameObject;

            RectTransform card = MakePanel(bg, "ModalCard", Hex("f6f7f3"), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-340f, -240f), new Vector2(340f, 240f));
            var vl = card.gameObject.AddComponent<VerticalLayoutGroup>();
            vl.padding = new RectOffset(20, 20, 18, 18);
            vl.spacing = 10;
            vl.childControlWidth = true;
            vl.childControlHeight = false;

            _modalTitle = MakeText(card, "", 18, Hex("23383e"));
            _modalBody = MakeText(card, "", 13, Hex("23383e"), TextAnchor.UpperLeft);
            _modalBody.gameObject.AddComponent<LayoutElement>().minHeight = 330f;

            var row = new GameObject("ModalActions");
            row.transform.SetParent(card, false);
            var hl = row.AddComponent<HorizontalLayoutGroup>();
            hl.spacing = 10;
            hl.childControlWidth = true;
            hl.childControlHeight = true;
            row.AddComponent<LayoutElement>().minHeight = 36f;

            _modalExportBtn = MakeButton(row.transform, "匯出 JSON 紀錄", () => App.ExportJsonToDisk(), Hex("ea773d"), Color.white, 34f);
            MakeButton(row.transform, "關閉", CloseModal, Color.white, Hex("23383e"), 34f);
            _modalBackdrop.SetActive(false);
        }

        public bool IsModalOpen => _modalBackdrop != null && _modalBackdrop.activeSelf;

        public void ShowResultsModal()
        {
            App.OnModalOpened();
            FlightEngine sim = App.Engine;
            string note = sim.Config.assist == "position" ? "定位模式" : "一般測驗";
            var sb = new StringBuilder();
            sb.AppendLine($"級別 {sim.Config.level} · 測驗註記：{note} · 飛行測驗累計 {FlightEngine.FormatTime(sim.TotalElapsed)}（不含前後檢查，上限 30:00）");
            sb.AppendLine("S 練習完成 / U 中止 / N 略過\n");
            foreach (ModuleInfo m in TrainingSpec.Modules)
            {
                if (sim.Results.TryGetValue(m.Code, out ModuleResult r))
                    sb.AppendLine($"{m.Code} {m.Title}：[{r.Grade}] {FlightEngine.FormatTime(r.Duration)}（需修正 {r.Faults:F1} 秒）— {r.Reason}");
                else
                    sb.AppendLine($"{m.Code} {m.Title}：尚未完成");
            }
            _modalTitle.text = "AEROFIELD · 無人多旋翼機基本級訓練紀錄";
            _modalBody.text = sb.ToString();
            _modalExportBtn.gameObject.SetActive(true);
            _modalBackdrop.SetActive(true);
        }

        public void ShowHelpModal()
        {
            App.OnModalOpened();
            _modalTitle.text = "AEROFIELD · 操作說明（AC 107-005D 基本級）";
            _modalBody.text =
                "Enter：開始／口令確認／檢查確認／下一科\n" +
                "Space：啟動馬達　　P：暫停／繼續　　F11／Esc：考場全螢幕\n" +
                "W／S：上升／下降　　Q／E（A／D）：機頭左轉／右轉\n" +
                "↑／↓：依機頭方向前進／後退　　←／→：左右平移\n" +
                "Shift（按住）：35% 慢速微調　　R：F 科緊急返航口令／確認\n\n" +
                "規範重點（AC 107-005D 勘誤 2026.1.21）：\n" +
                "• 30 分鐘飛行測驗時限不含 A 飛行前檢查與 G 飛行後檢查。\n" +
                "• E 科須先於 H 點朝外 1–2 m 停懸 5 秒以上，再轉向頂風繞飛五邊。\n" +
                "• F 科緊急返航降落較近一側八字內圈，不限機頭方向、免 5 秒懸停。\n" +
                "• S 表示練習完成，僅供學習參考，不代表正式鑑評成績。";
            _modalExportBtn.gameObject.SetActive(false);
            _modalBackdrop.SetActive(true);
        }

        public void CloseModal()
        {
            if (_modalBackdrop != null) _modalBackdrop.SetActive(false);
            App.OnModalClosed();
        }

        public void ApplyFullscreenLayout(bool fullscreen)
        {
            if (_headerBar != null) _headerBar.SetActive(!fullscreen);
            if (_sidebar != null) _sidebar.SetActive(!fullscreen);
            if (_footer != null) _footer.SetActive(!fullscreen);
        }

        private static void Stretch(RectTransform rt)
        {
            rt.anchorMin = Vector2.zero;
            rt.anchorMax = Vector2.one;
            rt.offsetMin = Vector2.zero;
            rt.offsetMax = Vector2.zero;
        }

        public void RefreshUI()
        {
            if (App == null || _titleText == null) return;
            FlightEngine sim = App.Engine;
            ModuleInfo mod = sim.CurrentModule;
            bool isMock = sim.Config.mode == "mock";
            bool locked = sim.Phase != "briefing" && sim.Phase != "result" && sim.Phase != "complete";

            for (int i = 0; i < 7; i++)
            {
                string code = TrainingSpec.Modules[i].Code;
                string grade = sim.Results.TryGetValue(code, out ModuleResult r) ? "   " + r.Grade : "";
                _moduleButtons[i].GetComponentInChildren<Text>().text = $"{code}  {TrainingSpec.Modules[i].Title}{grade}";
                _moduleButtons[i].interactable = !isMock && !locked;
                _moduleButtons[i].GetComponent<Image>().color = i == sim.ModuleIndex ? Hex("fff0e5") : Color.white;
            }

            bool canEditSettings = sim.Phase == "briefing" && sim.SessionElapsed <= 0f;
            _modeBtn.interactable = canEditSettings;
            _levelBtn.interactable = canEditSettings;
            _assistBtn.interactable = canEditSettings;
            _windBtn.interactable = canEditSettings;

            _modeBtn.GetComponentInChildren<Text>().text = "練習方式：" + (isMock ? "獨立練習（依序七科）" : "導引練習");
            LevelDimensions lv = TrainingSpec.Levels[sim.Config.level];
            _levelBtn.GetComponentInChildren<Text>().text = $"考場級別：{sim.Config.level} 級 ({lv.Length:F0}×{lv.Width:F0}m)";
            _assistBtn.GetComponentInChildren<Text>().text = "飛行模式：" + (sim.Config.assist == "position" ? "定位模式（註記）" : "姿態模式（一般測驗）");
            _windBtn.GetComponentInChildren<Text>().text = "來風方向：" + (sim.Config.windFrom == 270 ? "左側 270°" : "右側 90°");

            _titleText.text = $"{mod.Code}  /  {mod.Title}   ({mod.English})";
            _promptText.text = sim.Instruction();
            _detailText.text = "";

            if (sim.Phase == "checklist")
            {
                List<ChecklistItem> list = TrainingSpec.GetChecklist(mod.Code);
                if (sim.CheckedCount < list.Count)
                {
                    _promptText.text = list[sim.CheckedCount].Title;
                    _detailText.text = list[sim.CheckedCount].Detail;
                    if (mod.Code == "A" && sim.CheckedCount == 10)
                    {
                        var sb = new StringBuilder();
                        for (int i = 0; i < 8; i++)
                            sb.Append(((sim.ControlsMask & (1 << i)) != 0 ? "✓ " : "○ ") + TrainingSpec.ControlChecks[i].Title + "  ");
                        _detailText.text = sb.ToString();
                    }
                }
            }

            _hintText.text = (sim.Phase == "active" || sim.Phase == "awaitingEnd") ? sim.CorrectionHint() : sim.Notice;
            _detailText.gameObject.SetActive(!string.IsNullOrEmpty(_detailText.text));
            _hintText.gameObject.SetActive(!string.IsNullOrEmpty(_hintText.text));

            int total = (mod.Code == "A" || mod.Code == "G") ? TrainingSpec.GetChecklist(mod.Code).Count : sim.Steps.Count;
            int done = (mod.Code == "A" || mod.Code == "G") ? sim.CheckedCount : sim.StepIndex;
            _progressText.text = total > 0 ? $"步驟 {Mathf.Min(done + 1, total)} / {total}" : "準備就緒";
            if (sim.CurrentStep != null && sim.CurrentStep.Kind == "hold" && sim.CurrentStep.Seconds > 0f)
                _progressText.text += $" · 停懸 {sim.StableFor:F1}/{sim.CurrentStep.Seconds:F0} 秒";
            _progressFill.fillAmount = total > 0 ? (float)done / total : 0f;

            _statValues[0].text = $"{sim.Flight.Position.y:F1}";
            _statValues[1].text = $"{new Vector2(sim.Flight.Velocity.x, sim.Flight.Velocity.z).magnitude:F1}";
            _statValues[2].text = $"{sim.Flight.Velocity.y:+0.0;-0.0;0.0}";
            _statValues[3].text = $"{(int)sim.Flight.Yaw:D3}";
            _statValues[4].text = $"{(int)sim.Flight.Battery}";
            _statValues[5].text = FlightEngine.FormatTime(sim.Elapsed);

            _timeText.text = "飛行時限 " + FlightEngine.FormatTime(Mathf.Max(0f, 1800f - sim.TotalElapsed));
            _liveBadge.text = $"LIVE / {sim.Config.level}級 · {(sim.Config.assist == "position" ? "定位" : "姿態")} · 風{sim.Config.windFrom}°";

            string pLabel = "開始科目  Enter";
            switch (sim.Phase)
            {
                case "declaration": pLabel = "已口誦 · 確認  Enter"; break;
                case "checklist": pLabel = "完成檢查 · 確認  Enter"; break;
                case "active": pLabel = "啟動馬達  Space"; break;
                case "awaitingEnd": pLabel = "已口誦結束 · 確認"; break;
                case "result": pLabel = "下一科  Enter"; break;
                case "complete": pLabel = "訓練已結束"; break;
            }
            _primaryBtnText.text = pLabel;
            _primaryBtn.interactable = !sim.Paused && sim.Phase != "complete"
                && !(sim.Phase == "active" && sim.Flight.Armed)
                && !(sim.Phase == "awaitingEnd" && !sim.EndReady);

            _pauseBtnText.text = sim.Paused ? "繼續  P" : "暫停  P";
            _pauseBtn.interactable = sim.Phase == "active" || sim.Phase == "declaration" || sim.Phase == "checklist" || sim.Phase == "awaitingEnd";
            _pausedOverlay.SetActive(sim.Paused && !IsModalOpen);

            _emergencyBtn.gameObject.SetActive(mod.Code == "F" && (sim.Phase == "active" || sim.Phase == "declaration"));
            _emergencyBtnText.text = sim.EmergencyOrigin.HasValue ? "口誦確認  R" : "緊急返航  R";
            _emergencyBtn.interactable = !sim.Paused && (sim.EmergencyOrigin.HasValue || (sim.Flight.Armed && sim.Flight.Position.y >= 1f));

            _repeatBtn.gameObject.SetActive(!isMock && sim.Phase == "result");
            _skipBtn.gameObject.SetActive(!isMock && (sim.Phase == "briefing" || sim.Phase == "declaration" || sim.Phase == "active" || sim.Phase == "checklist" || sim.Phase == "awaitingEnd"));

            string[] camModes = { "observer", "follow", "fpv", "top" };
            for (int i = 0; i < _cameraButtons.Count; i++)
            {
                _cameraButtons[i].interactable = !isMock;
                _cameraButtons[i].GetComponent<Image>().color = App.Scene.CameraMode == camModes[i] ? Hex("fff0e5") : Color.white;
            }

            _routeToggle.interactable = !isMock;
            _mapToggle.interactable = !isMock;
            _minimapBox.SetActive(_mapToggle.isOn && !isMock);
            App.Scene.ShowRoute = _routeToggle.isOn && !isMock;
            Minimap.ShowRoute = App.Scene.ShowRoute;
            Minimap.Redraw();

            _statusText.text = App.Controls.StatusText;
        }
    }
}
