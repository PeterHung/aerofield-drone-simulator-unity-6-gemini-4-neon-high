using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

namespace Aerofield
{
    /// <summary>
    /// Tactical 2D top-down Texture2D radar for figure-8 rings, P1-P7 cones,
    /// safety line, route, flight trail, active target, and live drone heading.
    /// </summary>
    public class MinimapRenderer : MonoBehaviour
    {
        public FlightEngine Engine;
        public bool ShowRoute = true;

        private const int TexW = 224;
        private const int TexH = 174;
        private Texture2D _tex;
        private Color32[] _pixels;
        private RawImage _image;

        private static readonly Color32 BgCol = new Color32(19, 38, 46, 232);
        private static readonly Color32 RingCol = new Color32(170, 212, 180, 140);
        private static readonly Color32 HomeCol = new Color32(236, 244, 216, 255);
        private static readonly Color32 SafetyCol = new Color32(237, 121, 63, 255);
        private static readonly Color32 RouteCol = new Color32(250, 170, 92, 190);
        private static readonly Color32 TrailCol = new Color32(92, 222, 216, 220);
        private static readonly Color32 TargetCol = new Color32(255, 118, 56, 255);
        private static readonly Color32 ConeCol = new Color32(240, 138, 75, 255);
        private static readonly Color32 DroneCol = new Color32(255, 255, 255, 255);

        public void Initialize(RawImage targetImage, FlightEngine engine)
        {
            _image = targetImage;
            Engine = engine;
            _tex = new Texture2D(TexW, TexH, TextureFormat.RGBA32, false)
            {
                filterMode = FilterMode.Bilinear,
            };
            _pixels = new Color32[TexW * TexH];
            _image.texture = _tex;
            Redraw();
        }

        private Vector2 WorldToPx(Vector3 p, FieldGeometry g)
        {
            float pxPerM = Mathf.Min((TexW - 28f) / (g.HalfLength * 2f + 8f), (TexH - 36f) / (g.Depth + 12f));
            return new Vector2(TexW * 0.5f + p.x * pxPerM, 18f + p.z * pxPerM);
        }

        public void Redraw()
        {
            if (Engine == null || _tex == null) return;
            for (int i = 0; i < _pixels.Length; i++) _pixels[i] = BgCol;

            FieldGeometry g = TrainingSpec.GetGeometry(Engine.Config.level);
            float pxPerM = Mathf.Abs(WorldToPx(Vector3.right, g).x - WorldToPx(Vector3.zero, g).x);

            foreach (Vector3 c in new[] { g.LeftCenter, g.RightCenter })
            {
                DrawCircle(WorldToPx(c, g), g.InnerRadius * pxPerM, RingCol);
                DrawCircle(WorldToPx(c, g), g.Radius * pxPerM, RingCol);
                DrawCircle(WorldToPx(c, g), g.OuterRadius * pxPerM, RingCol);
            }
            DrawCircle(WorldToPx(TrainingSpec.Home, g), 1.5f * pxPerM, HomeCol);

            foreach (Vector3 pt in g.Points.Values)
                DrawDisc(WorldToPx(pt, g), 2, ConeCol);

            DrawLine(WorldToPx(new Vector3(-g.HalfLength, 0f, 0f), g), WorldToPx(new Vector3(g.HalfLength, 0f, 0f), g), SafetyCol);

            if (ShowRoute && Engine.Config.mode == "guided")
            {
                List<FlightStep> route = Engine.Steps;
                for (int i = 1; i < route.Count; i++)
                    DrawLine(WorldToPx(route[i - 1].Target, g), WorldToPx(route[i].Target, g), RouteCol);
                FlightStep cur = Engine.CurrentStep;
                if (cur != null)
                    DrawDisc(WorldToPx(cur.Target, g), 4, TargetCol);
            }

            for (int i = 1; i < Engine.Trail.Count; i++)
                DrawLine(WorldToPx(Engine.Trail[i - 1], g), WorldToPx(Engine.Trail[i], g), TrailCol);

            Vector2 dp = WorldToPx(Engine.Flight.Position, g);
            float rad = Engine.Flight.Yaw * Mathf.Deg2Rad;
            Vector2 fwd = new Vector2(Mathf.Sin(rad), Mathf.Cos(rad));
            DrawDisc(dp, 3, DroneCol);
            DrawLine(dp, dp + fwd * 8f, DroneCol);

            _tex.SetPixels32(_pixels);
            _tex.Apply(false);
        }

        private void SetPx(int x, int y, Color32 col)
        {
            if (x >= 0 && x < TexW && y >= 0 && y < TexH)
                _pixels[y * TexW + x] = col;
        }

        private void DrawDisc(Vector2 center, int r, Color32 col)
        {
            int cx = Mathf.RoundToInt(center.x);
            int cy = Mathf.RoundToInt(center.y);
            for (int dy = -r; dy <= r; dy++)
                for (int dx = -r; dx <= r; dx++)
                    if (dx * dx + dy * dy <= r * r)
                        SetPx(cx + dx, cy + dy, col);
        }

        private void DrawCircle(Vector2 center, float radius, Color32 col)
        {
            int steps = Mathf.Max(24, Mathf.CeilToInt(radius * 6f));
            for (int i = 0; i < steps; i++)
            {
                float a = i * Mathf.PI * 2f / steps;
                SetPx(Mathf.RoundToInt(center.x + Mathf.Cos(a) * radius), Mathf.RoundToInt(center.y + Mathf.Sin(a) * radius), col);
            }
        }

        private void DrawLine(Vector2 a, Vector2 b, Color32 col)
        {
            int steps = Mathf.Max(1, Mathf.CeilToInt(Vector2.Distance(a, b)));
            for (int i = 0; i <= steps; i++)
            {
                Vector2 p = Vector2.Lerp(a, b, (float)i / steps);
                SetPx(Mathf.RoundToInt(p.x), Mathf.RoundToInt(p.y), col);
            }
        }
    }
}
