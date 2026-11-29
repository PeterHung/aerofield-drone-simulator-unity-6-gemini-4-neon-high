using System.Collections.Generic;
using UnityEngine;

namespace Aerofield
{
    /// <summary>
    /// Procedural 3D Unity training airfield, quadcopter, windsock, 3D route guides,
    /// and 4-mode camera controller (observer / follow / fpv / top).
    /// </summary>
    public class AirfieldScene : MonoBehaviour
    {
        public FlightEngine Engine;
        public Camera MainCam;
        public string CameraMode = "observer";
        public bool ShowRoute = true;

        private Transform _fieldRoot;
        private Transform _routeRoot;
        private Transform _targetRoot;
        private Transform _targetRing;
        private Transform _drone;
        private Transform _droneShadow;
        private Transform _windsock;
        private Transform _windsockCloth;
        private Renderer _strobeRenderer;
        private readonly List<Transform> _rotors = new List<Transform>();
        private readonly List<GameObject> _rotorDiscs = new List<GameObject>();
        private readonly Dictionary<string, Material> _matCache = new Dictionary<string, Material>();

        private Material _strobeOnMat;
        private Material _strobeOffMat;
        private Font _worldFont;
        private string _lastLevel = "";
        private string _lastSig = "";
        private float _animTime;

        public void Initialize(FlightEngine engine)
        {
            Engine = engine;
            _worldFont = Resources.Load<Font>("Fonts/NotoSansTC");
            SetupLightingAndCamera();
            BuildStaticEnvironment();

            _fieldRoot = new GameObject("FieldMarkings").transform;
            _fieldRoot.SetParent(transform, false);
            _routeRoot = new GameObject("RouteGuides").transform;
            _routeRoot.SetParent(transform, false);
            _targetRoot = new GameObject("TargetMarker").transform;
            _targetRoot.SetParent(transform, false);

            BuildDrone();
            RebuildField();
            UpdateView(1f);
        }

        private void SetupLightingAndCamera()
        {
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Trilight;
            RenderSettings.ambientSkyColor = new Color(0.55f, 0.68f, 0.74f);
            RenderSettings.ambientEquatorColor = new Color(0.48f, 0.58f, 0.52f);
            RenderSettings.ambientGroundColor = new Color(0.26f, 0.34f, 0.20f);
            RenderSettings.fog = false;

            var sunGo = new GameObject("SunLight");
            sunGo.transform.SetParent(transform, false);
            sunGo.transform.rotation = Quaternion.Euler(48f, 35f, 0f);
            var sun = sunGo.AddComponent<Light>();
            sun.type = LightType.Directional;
            sun.color = new Color(1f, 0.94f, 0.84f);
            sun.intensity = 0.78f;
            sun.shadows = LightShadows.Soft;

            var camGo = new GameObject("AirfieldCamera");
            camGo.transform.SetParent(transform, false);
            MainCam = camGo.AddComponent<Camera>();
            MainCam.clearFlags = CameraClearFlags.SolidColor;
            MainCam.backgroundColor = new Color(0.76f, 0.87f, 0.93f);
            MainCam.fieldOfView = 48f;
            MainCam.nearClipPlane = 0.08f;
            MainCam.farClipPlane = 500f;
            camGo.AddComponent<AudioListener>();
        }

        private Material GetMat(Color color, bool unshaded = false, bool transparent = false)
        {
            string key = $"{ColorUtility.ToHtmlStringRGBA(color)}_{unshaded}_{transparent}";
            if (_matCache.TryGetValue(key, out Material cached)) return cached;

            Material template = Resources.Load<Material>(unshaded ? "Materials/DefaultUnlit" : "Materials/DefaultLit");
            Material mat;
            if (template != null)
            {
                mat = new Material(template);
            }
            else
            {
                Shader shader = Shader.Find(unshaded ? "Unlit/Color" : "Standard");
                if (shader == null) shader = Shader.Find("Sprites/Default");
                mat = new Material(shader);
            }
            mat.color = color;
            if (!unshaded && mat.HasProperty("_Glossiness"))
                mat.SetFloat("_Glossiness", 0.15f);
            if (transparent)
            {
                mat.SetInt("_SrcBlend", (int)UnityEngine.Rendering.BlendMode.SrcAlpha);
                mat.SetInt("_DstBlend", (int)UnityEngine.Rendering.BlendMode.OneMinusSrcAlpha);
                mat.SetInt("_ZWrite", 0);
                mat.DisableKeyword("_ALPHATEST_ON");
                mat.EnableKeyword("_ALPHABLEND_ON");
                mat.renderQueue = 3000;
            }
            _matCache[key] = mat;
            return mat;
        }

        private GameObject AddPrimitive(PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Color color, bool unshaded = false, bool transparent = false)
        {
            GameObject go = GameObject.CreatePrimitive(type);
            Collider col = go.GetComponent<Collider>();
            if (col != null) Destroy(col);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            go.transform.localScale = scale;
            go.GetComponent<Renderer>().sharedMaterial = GetMat(color, unshaded, transparent);
            return go;
        }

        private GameObject AddLine(Transform parent, Vector3 a, Vector3 b, float width, Color color)
        {
            var go = new GameObject("Line");
            go.transform.SetParent(parent, false);
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.positionCount = 2;
            lr.SetPosition(0, a);
            lr.SetPosition(1, b);
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = GetMat(color, true);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private GameObject AddRing(Transform parent, Vector3 center, float radius, float width, Color color, int segments = 64)
        {
            var go = new GameObject("Ring");
            go.transform.SetParent(parent, false);
            go.transform.localPosition = center;
            var lr = go.AddComponent<LineRenderer>();
            lr.useWorldSpace = false;
            lr.loop = true;
            lr.positionCount = segments;
            for (int i = 0; i < segments; i++)
            {
                float t = i * Mathf.PI * 2f / segments;
                lr.SetPosition(i, new Vector3(Mathf.Cos(t) * radius, 0f, Mathf.Sin(t) * radius));
            }
            lr.startWidth = width;
            lr.endWidth = width;
            lr.sharedMaterial = GetMat(color, true);
            lr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go;
        }

        private void AddWorldLabel(Transform parent, string text, Vector3 pos, Color color, int fontSize = 36, bool flat = false)
        {
            var go = new GameObject("Label_" + text);
            go.transform.SetParent(parent, false);
            go.transform.localPosition = pos;
            if (flat)
                go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
            var tm = go.AddComponent<TextMesh>();
            if (_worldFont != null)
            {
                tm.font = _worldFont;
                var mr = go.GetComponent<MeshRenderer>();
                if (mr != null) mr.sharedMaterial = _worldFont.material;
            }
            tm.text = text;
            tm.fontSize = fontSize;
            tm.characterSize = 0.12f;
            tm.anchor = TextAnchor.MiddleCenter;
            tm.alignment = TextAlignment.Center;
            tm.color = color;
        }

        private static Color Hex(string hex)
        {
            ColorUtility.TryParseHtmlString("#" + hex, out Color c);
            return c;
        }

        private void BuildStaticEnvironment()
        {
            var env = new GameObject("Environment").transform;
            env.SetParent(transform, false);

            AddPrimitive(PrimitiveType.Cube, env, new Vector3(0f, -0.22f, 75f), new Vector3(440f, 0.4f, 380f), Hex("5d7540"));
            for (int i = 0; i < 26; i++)
                AddPrimitive(PrimitiveType.Cube, env, new Vector3(-112.5f + i * 9f, -0.01f, 40f), new Vector3(9f, 0.014f, 92f), Hex(i % 2 == 0 ? "73874c" : "697d45"));

            // Pilot concrete apron & curb
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(0f, 0f, -5.2f), new Vector3(230f, 0.08f, 6.5f), Hex("a7a28c"));
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(0f, 0.05f, -2f), new Vector3(230f, 0.1f, 0.18f), Hex("ded9c9"));

            // Hangar
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(-48f, 2.8f, 65f), new Vector3(16f, 5.6f, 10.5f), Hex("d7dbd3"));
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(-48f, 5.75f, 65f), new Vector3(17f, 0.48f, 11.4f), Hex("364f52"));
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(-48f, 2.2f, 59.7f), new Vector3(9.4f, 4.3f, 0.12f), Hex("4a6264"));
            AddPrimitive(PrimitiveType.Cube, env, new Vector3(-48f, 5.2f, 59.7f), new Vector3(16.05f, 0.22f, 0.16f), Hex("ea773d"));
            AddWorldLabel(env, "AEROFIELD", new Vector3(-48f, 4.7f, 59.2f), Hex("f4f1e4"), 32);

            // Spectator shelters
            for (int i = 0; i < 4; i++)
            {
                AddPrimitive(PrimitiveType.Cube, env, new Vector3(38f + i * 5.2f, 0.95f, 62f), new Vector3(4f, 1.9f, 2f), Hex("e6e0cf"));
                AddPrimitive(PrimitiveType.Cube, env, new Vector3(38f + i * 5.2f, 1.96f, 62f), new Vector3(4.4f, 0.16f, 2.35f), Hex("384f53"));
            }

            // Perimeter trees
            var rng = new System.Random(48261);
            for (int i = 0; i < 64; i++)
            {
                float tx = -140f + i * 4.4f;
                float tz = 74f + (float)rng.NextDouble() * 16f;
                BuildTree(env, new Vector3(tx, 0f, tz), 0.85f + (float)rng.NextDouble() * 0.65f, rng);
            }

            // Windsock
            _windsock = new GameObject("Windsock").transform;
            _windsock.SetParent(env, false);
            _windsock.localPosition = new Vector3(26f, 0f, 36f);
            AddPrimitive(PrimitiveType.Cylinder, _windsock, new Vector3(0f, 3.1f, 0f), new Vector3(0.14f, 3.1f, 0.14f), Hex("d4dbd8"));
            _windsockCloth = new GameObject("Cloth").transform;
            _windsockCloth.SetParent(_windsock, false);
            _windsockCloth.localPosition = new Vector3(0f, 5.85f, 0f);
            for (int i = 0; i < 5; i++)
            {
                float r = 0.55f - i * 0.07f;
                GameObject seg = AddPrimitive(PrimitiveType.Cylinder, _windsockCloth, new Vector3(0.22f + i * 0.36f, 0f, 0f), new Vector3(r, 0.19f, r), Hex(i % 2 == 0 ? "ea783d" : "f6ebd2"));
                seg.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            }
        }

        private void BuildTree(Transform parent, Vector3 pos, float scale, System.Random rng)
        {
            var t = new GameObject("Tree").transform;
            t.SetParent(parent, false);
            t.localPosition = pos;
            t.localScale = Vector3.one * scale;
            AddPrimitive(PrimitiveType.Cylinder, t, new Vector3(0f, 1.4f, 0f), new Vector3(0.32f, 1.4f, 0.32f), Hex("66513a"));
            for (int i = 0; i < 3; i++)
            {
                float r = 2.6f - i * 0.25f;
                Vector3 offset = new Vector3(((float)rng.NextDouble() - 0.5f) * 1.1f, 2.5f + i * 0.6f, ((float)rng.NextDouble() - 0.5f) * 0.8f);
                AddPrimitive(PrimitiveType.Sphere, t, offset, new Vector3(r, 2.2f, r), Hex(i % 2 == 0 ? "466940" : "567a48"));
            }
        }

        private void BuildDrone()
        {
            _drone = new GameObject("Quadcopter").transform;
            _drone.SetParent(transform, false);

            AddPrimitive(PrimitiveType.Cube, _drone, new Vector3(0f, 0.40f, 0f), new Vector3(0.82f, 0.24f, 0.94f), Hex("eceae0"));
            AddPrimitive(PrimitiveType.Cube, _drone, new Vector3(0f, 0.58f, -0.06f), new Vector3(0.52f, 0.13f, 0.58f), Hex("22383e"));
            AddPrimitive(PrimitiveType.Cube, _drone, new Vector3(0f, 0.43f, 0.48f), new Vector3(0.62f, 0.20f, 0.16f), Hex("ea773d"));
            GameObject lens = AddPrimitive(PrimitiveType.Cylinder, _drone, new Vector3(0f, 0.25f, 0.48f), new Vector3(0.21f, 0.08f, 0.21f), Hex("162930"));
            lens.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);

            _strobeOnMat = GetMat(Hex("52f2a2"), true);
            _strobeOffMat = GetMat(Hex("344d52"), false);
            GameObject strobe = AddPrimitive(PrimitiveType.Sphere, _drone, new Vector3(0f, 0.68f, -0.06f), Vector3.one * 0.13f, Hex("344d52"));
            _strobeRenderer = strobe.GetComponent<Renderer>();

            float[] signs = { -1f, 1f };
            foreach (float sx in signs)
            {
                foreach (float sz in signs)
                {
                    AddLine(_drone, new Vector3(sx * 0.24f, 0.43f, sz * 0.26f), new Vector3(sx * 1.06f, 0.43f, sz * 0.94f), 0.12f, Hex("243a40"));
                    AddPrimitive(PrimitiveType.Cylinder, _drone, new Vector3(sx * 1.06f, 0.50f, sz * 0.94f), new Vector3(0.32f, 0.11f, 0.32f), Hex(sz > 0f ? "ea773d" : "2f4a50"));
                    AddPrimitive(PrimitiveType.Sphere, _drone, new Vector3(sx * 1.06f, 0.37f, sz * 0.94f), Vector3.one * 0.11f, Hex(sz > 0f ? "62f5a6" : "ff5c5c"), true);

                    var rotor = new GameObject("Rotor").transform;
                    rotor.SetParent(_drone, false);
                    rotor.localPosition = new Vector3(sx * 1.06f, 0.65f, sz * 0.94f);
                    AddPrimitive(PrimitiveType.Cube, rotor, Vector3.zero, new Vector3(0.98f, 0.024f, 0.08f), Hex("22363c"));
                    AddPrimitive(PrimitiveType.Cube, rotor, Vector3.zero, new Vector3(0.08f, 0.024f, 0.98f), Hex("324a4f"));
                    _rotors.Add(rotor);

                    GameObject disc = AddPrimitive(PrimitiveType.Cylinder, _drone, new Vector3(sx * 1.06f, 0.655f, sz * 0.94f), new Vector3(1.04f, 0.006f, 1.04f), new Color(0.92f, 0.96f, 0.98f, 0.18f), true, true);
                    disc.SetActive(false);
                    _rotorDiscs.Add(disc);
                }
            }

            // Skid landing gear
            foreach (float gx in new[] { -0.6f, 0.6f })
            {
                AddLine(_drone, new Vector3(gx, 0.10f, -0.525f), new Vector3(gx, 0.10f, 0.525f), 0.07f, Hex("243a40"));
                foreach (float gz in new[] { -0.35f, 0.35f })
                    AddLine(_drone, new Vector3(gx, 0.10f, gz), new Vector3(gx * 0.65f, 0.40f, gz), 0.05f, Hex("243a40"));
            }

            GameObject shadow = AddPrimitive(PrimitiveType.Cylinder, transform, TrainingSpec.Home + Vector3.up * 0.015f, new Vector3(2.4f, 0.005f, 2.4f), new Color(0.14f, 0.2f, 0.12f, 0.36f), true, true);
            _droneShadow = shadow.transform;
        }

        private void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
                Destroy(parent.GetChild(i).gameObject);
        }

        public void RebuildField()
        {
            ClearChildren(_fieldRoot);
            FieldGeometry g = TrainingSpec.GetGeometry(Engine.Config.level);

            foreach (Vector3 center in new[] { g.LeftCenter, g.RightCenter })
            {
                AddRing(_fieldRoot, center + Vector3.up * 0.04f, g.InnerRadius, 0.10f, Hex("e6eed5"));
                AddRing(_fieldRoot, center + Vector3.up * 0.04f, g.Radius, 0.10f, Hex("e6eed5"));
                AddRing(_fieldRoot, center + Vector3.up * 0.04f, g.OuterRadius, 0.10f, Hex("e6eed5"));
            }

            AddRing(_fieldRoot, TrainingSpec.Home + Vector3.up * 0.036f, 1.5f, 0.10f, Hex("f6f0dc"));
            AddWorldLabel(_fieldRoot, "H", TrainingSpec.Home + Vector3.up * 0.07f, Color.white, 64, true);

            foreach (var kv in g.Points)
            {
                Vector3 p = kv.Value;
                AddPrimitive(PrimitiveType.Cylinder, _fieldRoot, p + Vector3.up * 0.275f, new Vector3(0.36f, 0.275f, 0.36f), Hex("ea7b3b"));
                AddPrimitive(PrimitiveType.Cylinder, _fieldRoot, p + Vector3.up * 0.34f, new Vector3(0.28f, 0.06f, 0.28f), Hex("fbf0dc"));
                AddWorldLabel(_fieldRoot, kv.Key, p + Vector3.up * 0.96f, Hex("f7f2dc"), 28);
            }

            Vector3[] corners =
            {
                new Vector3(-g.HalfLength, 0.035f, TrainingSpec.Home.z),
                new Vector3(-g.HalfLength, 0.035f, TrainingSpec.Home.z + g.Depth),
                new Vector3(g.HalfLength, 0.035f, TrainingSpec.Home.z + g.Depth),
                new Vector3(g.HalfLength, 0.035f, TrainingSpec.Home.z),
            };
            for (int i = 0; i < 4; i++)
                AddLine(_fieldRoot, corners[i], corners[(i + 1) % 4], 0.08f, Hex("ccd8be"));

            AddLine(_fieldRoot, new Vector3(-g.HalfLength, 0.04f, 0f), new Vector3(g.HalfLength, 0.04f, 0f), 0.15f, Hex("ee7336"));
            AddWorldLabel(_fieldRoot, "飛手安全線", new Vector3(0f, 0.65f, -1f), Hex("faebd5"), 32);

            _lastLevel = Engine.Config.level;
            _lastSig = "";
        }

        private void RebuildRoute()
        {
            ClearChildren(_routeRoot);
            ClearChildren(_targetRoot);
            _targetRing = null;

            if (!ShowRoute || Engine.Config.mode != "guided") return;
            List<FlightStep> routeSteps = Engine.Steps;
            if (routeSteps.Count == 0 && Engine.CurrentModule.Code != "A" && Engine.CurrentModule.Code != "G")
                routeSteps = TrainingSpec.BuildSteps(Engine.CurrentModule.Code, Engine.Config.level, Engine.Config.windFrom);

            int first = Mathf.Max(0, Engine.StepIndex - 1);
            for (int i = first; i < routeSteps.Count; i++)
            {
                FlightStep st = routeSteps[i];
                Vector3 a = (st.HasFrom ? st.From : TrainingSpec.Home) + Vector3.up * 0.12f;
                Vector3 b = st.Target + Vector3.up * 0.12f;
                AddLine(_routeRoot, a, b, 0.045f, Hex("f0a85b"));
            }

            FlightStep cur = Engine.CurrentStep;
            if (cur != null)
            {
                GameObject ring = AddRing(_targetRoot, cur.Target + Vector3.up * 0.06f, cur.Radius, 0.075f, Hex("ff7638"));
                _targetRing = ring.transform;
                AddLine(_targetRoot, new Vector3(cur.Target.x, 0.08f, cur.Target.z), cur.Target + Vector3.up * 0.1f, 0.03f, Hex("f8bb74"));
                AddWorldLabel(_targetRoot, $"目標 {cur.Target.y:F1} m", cur.Target + Vector3.up * 1.35f, Hex("fff6dd"), 28);
            }
        }

        public void UpdateView(float dt)
        {
            if (Engine == null || _drone == null) return;
            _animTime += dt;

            if (_lastLevel != Engine.Config.level)
                RebuildField();

            string sig = $"{Engine.CurrentModule.Code}:{Engine.StepIndex}:{Engine.Steps.Count}:{Engine.Phase}:{ShowRoute}:{Engine.Config.mode}";
            if (sig != _lastSig)
            {
                _lastSig = sig;
                RebuildRoute();
            }

            FlightState f = Engine.Flight;
            _drone.localPosition = f.Position;
            _drone.localRotation = Quaternion.Euler(f.Pitch * Mathf.Rad2Deg, f.Yaw, f.Roll * Mathf.Rad2Deg);
            _drone.gameObject.SetActive(CameraMode != "fpv");

            bool spinning = f.Armed && !Engine.Paused && (Engine.Phase == "active" || Engine.Phase == "declaration" || Engine.Phase == "awaitingEnd");
            for (int i = 0; i < _rotors.Count; i++)
            {
                if (spinning)
                    _rotors[i].Rotate(0f, dt * 1600f * (i % 2 == 0 ? 1f : -1f), 0f, Space.Self);
                if (i < _rotorDiscs.Count)
                    _rotorDiscs[i].SetActive(spinning);
            }

            if (_strobeRenderer != null)
                _strobeRenderer.sharedMaterial = (spinning && (_animTime % 0.8f) < 0.18f) ? _strobeOnMat : _strobeOffMat;

            if (_targetRing != null)
            {
                float s = 1f + Mathf.Sin(_animTime * 4.2f) * 0.03f;
                _targetRing.localScale = new Vector3(s, 1f, s);
            }

            if (_droneShadow != null)
            {
                _droneShadow.position = new Vector3(f.Position.x, 0.015f, f.Position.z);
                float scale = Mathf.Max(0.28f, 1f - f.Position.y / 35f);
                _droneShadow.localScale = new Vector3(2.4f * scale, 0.005f, 2.4f * scale);
            }

            if (_windsock != null && _windsockCloth != null)
            {
                _windsock.localRotation = Quaternion.Euler(0f, Engine.Config.windFrom == 90 ? 180f : 0f, 0f);
                _windsockCloth.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(_animTime * 2.4f) * 4f);
            }

            float rad = f.Yaw * Mathf.Deg2Rad;
            Vector3 fwd = new Vector3(Mathf.Sin(rad), 0f, Mathf.Cos(rad));
            Vector3 camPos;
            Vector3 focus;
            switch (CameraMode)
            {
                case "follow":
                    camPos = f.Position - fwd * 9f + Vector3.up * 4f;
                    focus = f.Position + Vector3.up * 0.4f;
                    break;
                case "fpv":
                    camPos = f.Position + fwd * 0.65f + Vector3.up * 0.42f;
                    focus = camPos + fwd * 10f + new Vector3(0f, -Mathf.Sin(f.Pitch) * 10f, 0f);
                    break;
                case "top":
                    camPos = new Vector3(0f, TrainingSpec.Levels[Engine.Config.level].Length * 0.78f, 15f);
                    focus = new Vector3(0f, 0f, 15.1f);
                    break;
                default:
                    camPos = new Vector3(0f, 9.5f, -23f);
                    focus = new Vector3(f.Position.x * 0.32f, Mathf.Max(2.2f, f.Position.y * 0.65f), 14f + f.Position.z * 0.18f);
                    break;
            }

            float blend = (CameraMode == "fpv" || CameraMode == "top") ? 1f : Mathf.Min(1f, dt * 4.5f);
            MainCam.transform.position = Vector3.Lerp(MainCam.transform.position, camPos, blend);
            MainCam.transform.LookAt(focus, Vector3.up);
        }
    }
}
