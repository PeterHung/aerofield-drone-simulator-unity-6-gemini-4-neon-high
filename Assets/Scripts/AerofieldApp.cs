using System;
using System.IO;
using UnityEngine;

namespace Aerofield
{
    /// <summary>
    /// Root MonoBehaviour bootstrapper for AEROFIELD Unity Edition.
    /// Runs 120 Hz fixed-step simulation, orchestrates 3D scene, HUD, audio, and local JSON persistence.
    /// </summary>
    public class AerofieldApp : MonoBehaviour
    {
        public FlightEngine Engine { get; private set; }
        public FlightInput Controls { get; private set; }
        public AirfieldScene Scene { get; private set; }
        public FlightAudio Audio { get; private set; }
        public AerofieldHUD Hud { get; private set; }

        private bool _focused = true;
        private bool _fullscreenField;
        private float _uiTimer;
        private int _lastResultCount;

        private void Awake()
        {
            Time.fixedDeltaTime = 1f / 120f;
            Engine = new FlightEngine();
            Controls = new FlightInput();

            var sceneGo = new GameObject("AirfieldScene");
            sceneGo.transform.SetParent(transform, false);
            Scene = sceneGo.AddComponent<AirfieldScene>();
            Scene.Initialize(Engine);

            var audioGo = new GameObject("FlightAudio");
            audioGo.transform.SetParent(transform, false);
            Audio = audioGo.AddComponent<FlightAudio>();

            var hudGo = new GameObject("AerofieldHUD");
            hudGo.transform.SetParent(transform, false);
            Hud = hudGo.AddComponent<AerofieldHUD>();
            Hud.Initialize(this);
        }

        private void FixedUpdate()
        {
            bool blocked = !_focused || (Hud != null && Hud.IsModalOpen);
            PolledInput polled = Controls.Poll(blocked);
            Engine.Tick(polled.Axes, Time.fixedDeltaTime);
        }

        private void Update()
        {
            HandleKeyboardShortcuts();
            Scene.UpdateView(Time.deltaTime);
            Audio.UpdateFlight(Engine);

            _uiTimer += Time.deltaTime;
            if (_uiTimer >= 0.08f)
            {
                _uiTimer = 0f;
                Hud.RefreshUI();
                AutoSaveIfChanged();
            }
        }

        private void HandleKeyboardShortcuts()
        {
            if (!_focused || (Hud != null && Hud.IsModalOpen)) return;
            if (Input.GetKeyDown(KeyCode.F11))
                ToggleFullscreenField();
            else if (Input.GetKeyDown(KeyCode.Escape) && _fullscreenField)
                ToggleFullscreenField();
            else if (Input.GetKeyDown(KeyCode.P))
                TogglePause();

            if (Controls.NeedsNeutral) return;

            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter))
                PrimaryAction();
            else if (Input.GetKeyDown(KeyCode.Space))
            {
                Engine.Arm();
                Hud.RefreshUI();
            }
            else if (Input.GetKeyDown(KeyCode.R))
                EmergencyAction();
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            _focused = hasFocus;
            Controls.Reset();
            if (!hasFocus && (Engine.Phase == "active" || Engine.Phase == "declaration" || Engine.Phase == "checklist" || Engine.Phase == "awaitingEnd"))
                Engine.Paused = true;
            if (Audio != null) Audio.SetFocused(hasFocus);
            if (Hud != null)
            {
                Hud.LeftStick?.Release();
                Hud.RightStick?.Release();
                Hud.RefreshUI();
            }
        }

        public void OnModalOpened()
        {
            Controls.Reset();
            if (Engine.Phase == "active" || Engine.Phase == "declaration" || Engine.Phase == "checklist" || Engine.Phase == "awaitingEnd")
                Engine.Paused = true;
        }

        public void OnModalClosed()
        {
            Controls.Reset();
            Hud.RefreshUI();
        }

        public void PrimaryAction()
        {
            if (!_focused || Hud.IsModalOpen) return;
            Engine.Primary();
            Audio.Beep();
            Hud.RefreshUI();
        }

        public void TogglePause()
        {
            if (Hud.IsModalOpen) return;
            if (Engine.Phase != "active" && Engine.Phase != "declaration" && Engine.Phase != "checklist" && Engine.Phase != "awaitingEnd")
                return;
            Engine.Paused = !Engine.Paused;
            Controls.Reset();
            Hud.LeftStick?.Release();
            Hud.RightStick?.Release();
            Hud.RefreshUI();
        }

        public void EmergencyAction()
        {
            if (Engine.EmergencyOrigin.HasValue && Engine.Phase == "declaration")
                Engine.ConfirmStart();
            else
                Engine.TriggerEmergency();
            Audio.Beep(440f);
            Hud.RefreshUI();
        }

        public void ChooseModule(int index)
        {
            Engine.Choose(index);
            Controls.Reset();
            Hud.RefreshUI();
        }

        public void SkipModule() { Engine.Skip(); Hud.RefreshUI(); }
        public void RepeatModule() { Engine.Repeat(); Controls.Reset(); Hud.RefreshUI(); }

        public void SetCamera(string mode)
        {
            if (Engine.Config.mode == "guided")
                Scene.CameraMode = mode;
            Hud.RefreshUI();
        }

        public void ToggleFullscreenField()
        {
            _fullscreenField = !_fullscreenField;
            Hud.ApplyFullscreenLayout(_fullscreenField);
            Screen.fullScreen = _fullscreenField;
        }

        public void ToggleAudioQuick()
        {
            bool next = !Audio.EffectsEnabled;
            Audio.EffectsEnabled = next;
            if (next) Audio.Beep(720f);
            Engine.Notice = next ? "已開啟飛行與操作音效。" : "已關閉音效。";
            Hud.RefreshUI();
        }

        public void CycleMode()
        {
            if (Engine.Phase != "briefing" || Engine.SessionElapsed > 0f) return;
            Engine.Config.mode = Engine.Config.mode == "guided" ? "mock" : "guided";
            if (Engine.Config.mode == "mock")
            {
                Engine.ModuleIndex = 0;
                Scene.CameraMode = "observer";
            }
            Hud.RefreshUI();
        }

        public void CycleLevel()
        {
            if (Engine.Phase != "briefing" || Engine.SessionElapsed > 0f) return;
            Engine.Config.level = Engine.Config.level == "I" ? "II" : (Engine.Config.level == "II" ? "III" : "I");
            Hud.RefreshUI();
        }

        public void CycleAssist()
        {
            if (Engine.Phase != "briefing" || Engine.SessionElapsed > 0f) return;
            Engine.Config.assist = Engine.Config.assist == "position" ? "attitude" : "position";
            Hud.RefreshUI();
        }

        public void CycleWind()
        {
            if (Engine.Phase != "briefing" || Engine.SessionElapsed > 0f) return;
            Engine.Config.windFrom = Engine.Config.windFrom == 270 ? 90 : 270;
            Hud.RefreshUI();
        }

        public void ResetSession()
        {
            if (Engine.Results.Count > 0)
                SaveJson(Path.Combine(Application.persistentDataPath, $"training-{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}.json"));
            Engine = new FlightEngine(Engine.Config);
            Scene.Engine = Engine;
            Hud.Minimap.Engine = Engine;
            Controls.Reset();
            _lastResultCount = 0;
            Hud.RefreshUI();
        }

        public void ExportJsonToDisk()
        {
            string path = Path.Combine(Application.persistentDataPath, $"AEROFIELD-Unity-{DateTime.Now:yyyyMMdd-HHmmss}.json");
            SaveJson(path);
            Engine.Notice = "紀錄已匯出：" + path;
            Hud.CloseModal();
        }

        private void AutoSaveIfChanged()
        {
            if (Engine.Results.Count > 0 && Engine.Results.Count != _lastResultCount)
            {
                _lastResultCount = Engine.Results.Count;
                SaveJson(Path.Combine(Application.persistentDataPath, "last_training.json"));
            }
        }

        private void SaveJson(string path)
        {
            try
            {
                File.WriteAllText(path, Engine.ExportJson());
            }
            catch (Exception ex)
            {
                Debug.LogWarning("Failed to save AEROFIELD training record: " + ex.Message);
            }
        }
    }
}
