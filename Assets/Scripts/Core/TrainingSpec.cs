using System;
using System.Collections.Generic;
using UnityEngine;

namespace Aerofield
{
    [Serializable]
    public class TrainingConfig
    {
        public string mode = "guided";     // "guided" or "mock"
        public string level = "I";         // "I", "II", "III"
        public string assist = "position"; // "position" or "attitude"
        public int windFrom = 270;         // 270 (left) or 90 (right)

        public TrainingConfig Clone()
        {
            return new TrainingConfig
            {
                mode = mode,
                level = level,
                assist = assist,
                windFrom = windFrom,
            };
        }
    }

    public struct LevelDimensions
    {
        public float Scale;
        public float Length;
        public float Width;
        public float Backward;

        public LevelDimensions(float scale, float length, float width, float backward)
        {
            Scale = scale;
            Length = length;
            Width = width;
            Backward = backward;
        }
    }

    public struct ModuleInfo
    {
        public string Code;
        public string Title;
        public string English;
        public string Description;

        public ModuleInfo(string code, string title, string english, string description)
        {
            Code = code;
            Title = title;
            English = english;
            Description = description;
        }
    }

    public struct ChecklistItem
    {
        public string Title;
        public string Detail;

        public ChecklistItem(string title, string detail)
        {
            Title = title;
            Detail = detail;
        }
    }

    public struct ControlCheckItem
    {
        public string Title;
        public string Axis;
        public float Sign;

        public ControlCheckItem(string title, string axis, float sign)
        {
            Title = title;
            Axis = axis;
            Sign = sign;
        }
    }

    public class FieldGeometry
    {
        public float Radius;
        public float InnerRadius;
        public float OuterRadius;
        public float HomeRadius;
        public Vector3 LeftCenter;
        public Vector3 RightCenter;
        public float HalfLength;
        public float Depth;
        public Dictionary<string, Vector3> Points = new Dictionary<string, Vector3>();
    }

    public class FlightStep
    {
        public string Title;
        public Vector3 Target;
        public Vector3 From;
        public bool HasFrom;
        public string Kind = "reach"; // "hold", "rotate", "reach", "land", "emergency"
        public float? Yaw;
        public float Seconds;
        public float Radius = TrainingSpec.LimitHoverRadius;
        public bool Clockwise;
        public bool Backwards;
        public bool Continuous;
        public bool Approach;
        public int Leg;
        public string FlightPath = ""; // "", "climb", "descent"
        public string LandingZone = ""; // "", "H", "left", "right"
        public bool HasArc;
        public Vector3 ArcCenter;
        public float ArcRadius;
    }

    /// <summary>
    /// AC 107-005D (Issued 2025.2.15, Errata 2026.1.21) Basic Level Multi-Rotor specifications.
    /// Coordinate convention matches Unity natively: +X = pilot right, +Y = up, +Z = forward.
    /// </summary>
    public static class TrainingSpec
    {
        public const string Reference = "AC 107-005D 附錄4 無人多旋翼機基本級（發行 2025.2.15，勘誤 2026.1.21）";
        public static readonly Vector3 Home = new Vector3(0f, 0f, 4f);

        // Simulation tolerances
        public const float LimitHeading = 40f;
        public const float LimitTrackHeading = 45f;
        public const float LimitHoverSpeed = 1.2f;
        public const float LimitVerticalSpeed = 0.8f;
        public const float LimitRouteRadius = 2.0f;
        public const float LimitMinCruise = 0.15f;
        public const float LimitMaxCruise = 5.0f;
        public const float LimitCruiseVariation = 2.0f;
        public const float LimitAttitudeRate = 1.2f;
        public const float LimitHighAltitude = 4.0f;
        public const float LimitSlopeHeight = 1.5f;
        public const float LimitRecovery = 10.0f;
        public const float LimitEmergencyResponse = 30.0f;
        public const float LimitEmergencyHorizontal = 2.5f;
        public const float LimitEmergencyVertical = 1.5f;
        public const float LimitReverseCorrection = 8.0f;
        public const float LimitHoverRadius = 1.5f;
        public const float LimitCircleRadius = 1.2f;
        public const float LimitDescentHeight = 2.5f;
        public const float LimitDescentSpeed = 0.65f;
        public const float LimitHardLanding = 1.65f;
        public const float LimitSafeLanding = 1.0f;
        public const float LimitGlideSlope = 1.0f;
        public const float LimitAircraftRadius = 1.8f;
        public const float LimitGearWidth = 0.6f;
        public const float LimitGearLength = 0.525f;
        public const float LimitLineWidth = 0.1f;
        public const float LimitConeRadius = 0.22f;
        public const float LimitConeHeight = 0.55f;
        public const float LimitHoldCorrection = 4.0f;

        public static readonly Dictionary<string, LevelDimensions> Levels = new Dictionary<string, LevelDimensions>
        {
            { "I", new LevelDimensions(1.0f, 80f, 20f, 12f) },
            { "II", new LevelDimensions(1.5f, 120f, 30f, 18f) },
            { "III", new LevelDimensions(2.0f, 160f, 40f, 24f) },
        };

        public static readonly ModuleInfo[] Modules =
        {
            new ModuleInfo("A", "飛行前檢查", "PRE-FLIGHT INSPECTION",
                "確認九類系統知識、八方向搖桿與開關功能，依自備表逆時針繞機檢查。"),
            new ModuleInfo("B", "定點起降及四面停懸", "FOUR-DIRECTION HOVER",
                "H 點約 1–2 m，順時針轉向，完成五段各至少 5 秒停懸，再降落 H。"),
            new ModuleInfo("C", "8 字水平圓", "FIGURE-EIGHT FLIGHT",
                "先左逆時針、再右順時針，機頭沿航線，約 1–2 m 等高飛行，後退返回 H。"),
            new ModuleInfo("D", "側面懸停及前進、後退", "LATERAL MANEUVER",
                "機頭朝左及朝右，前進至角錐、後退至對側角錐並完成八段各 5 秒以上停懸。"),
            new ModuleInfo("E", "高度保持五邊飛行", "FIVE-LEG CIRCUIT",
                "H 點朝外 1–2 m 停懸 5 秒以上，轉向頂風爬升至約 20 m 繞飛五邊（通過 P3–P7 延伸線），下降回 H 懸停待命。"),
            new ModuleInfo("F", "緊急處置程序", "EMERGENCY RETURN",
                "執行五邊飛行待命，接獲緊急返航口令立即原處懸停並口誦確認，合理下滑角穩定進場，精準降落較近一側八字內圈。"),
            new ModuleInfo("G", "飛行後檢查", "POST-FLIGHT INSPECTION",
                "停機斷電，依自備表逆時針繞機 360°，完成飛行後檢查與紀錄。"),
        };

        public static readonly Dictionary<string, string> DeviationLabels = new Dictionary<string, string>
        {
            { "height", "高度" },
            { "heading", "機頭朝向" },
            { "position", "位置／航線" },
            { "speed", "水平速度" },
            { "descent", "升降速度" },
            { "direction", "移動方向" },
            { "attitude", "轉彎平順" },
            { "approach", "進場斜率" },
        };

        public static readonly ControlCheckItem[] ControlChecks =
        {
            new ControlCheckItem("前進 ↑", "forward", 1f),
            new ControlCheckItem("後退 ↓", "forward", -1f),
            new ControlCheckItem("右移 →", "right", 1f),
            new ControlCheckItem("左移 ←", "right", -1f),
            new ControlCheckItem("上升 W", "throttle", 1f),
            new ControlCheckItem("下降 S", "throttle", -1f),
            new ControlCheckItem("右轉 E", "yaw", 1f),
            new ControlCheckItem("左轉 Q", "yaw", -1f),
        };

        public static float PosMod(float value, float modulus)
        {
            float r = value % modulus;
            return r < 0f ? r + modulus : r;
        }

        public static float AngleDiff(float a, float b)
        {
            return PosMod(a - b + 180f, 360f) - 180f;
        }

        public static float HorizDistance(Vector3 a, Vector3 b)
        {
            float dx = a.x - b.x;
            float dz = a.z - b.z;
            return Mathf.Sqrt(dx * dx + dz * dz);
        }

        public static float BearingDeg(Vector3 a, Vector3 b)
        {
            return PosMod(Mathf.Atan2(b.x - a.x, b.z - a.z) * Mathf.Rad2Deg, 360f);
        }

        public static Dictionary<string, float> EmptyDeviations()
        {
            var dict = new Dictionary<string, float>();
            foreach (var key in DeviationLabels.Keys)
                dict[key] = 0f;
            return dict;
        }

        public static FieldGeometry GetGeometry(string level)
        {
            LevelDimensions lv = Levels[level];
            float r = lv.Backward * 0.5f;
            var g = new FieldGeometry
            {
                Radius = r,
                InnerRadius = r * 0.6f,
                OuterRadius = r * 1.4f,
                HomeRadius = 1.5f,
                LeftCenter = new Vector3(-r, 0f, Home.z + r),
                RightCenter = new Vector3(r, 0f, Home.z + r),
                HalfLength = lv.Length * 0.5f,
                Depth = lv.Width,
            };
            g.Points["P1"] = new Vector3(-r, 0f, Home.z + 2f * r);
            g.Points["P2"] = new Vector3(-2f * r, 0f, Home.z + r);
            g.Points["P3"] = new Vector3(-r, 0f, Home.z);
            g.Points["P4"] = new Vector3(0f, 0f, Home.z + r);
            g.Points["P5"] = new Vector3(r, 0f, Home.z + 2f * r);
            g.Points["P6"] = new Vector3(2f * r, 0f, Home.z + r);
            g.Points["P7"] = new Vector3(r, 0f, Home.z);
            return g;
        }

        public static List<ChecklistItem> GetChecklist(string code)
        {
            var list = new List<ChecklistItem>();
            if (code == "A")
            {
                string[] topics =
                {
                    "載具類型／型式", "最大起飛總重", "酬載重量", "重心位置",
                    "螺旋槳或旋翼規格", "動力規格（馬達或引擎規格）",
                    "電池或燃料規格", "遙控設備與頻率", "滯空時間"
                };
                foreach (string t in topics)
                    list.Add(new ChecklistItem("系統知識 · " + t, "口述實際使用設備的" + t + "與限制，完成後確認。"));
                list.Add(new ChecklistItem("自備檢查表與場地", "依自備表確認環境、機體、電池及通訊；設備規格以實際機種為準。"));
                list.Add(new ChecklistItem("搖桿功能實測", "依序操作八個方向，馬達保持停止。所有方向都完成後才能確認。"));
                list.Add(new ChecklistItem("開關功能檢查", "操作並確認遙控器所有開關，包含飛行模式與馬達開關。"));
            }
            else
            {
                list.Add(new ChecklistItem("落地停機與斷電", "確認槳葉停止，依機種程序關閉機體及遙控器並取出電池。"));
            }

            string[] sides = { "機頭", "左側", "機尾", "右側", "回到機頭" };
            for (int i = 0; i < 5; i++)
            {
                list.Add(new ChecklistItem(
                    $"逆時針繞機 {i * 90}° · {sides[i]}",
                    "依自備檢查表檢查此側機臂、槳葉、動力、起落架與接頭，再確認。"
                ));
            }

            if (code == "G")
            {
                list.Add(new ChecklistItem("飛行後紀錄", "記錄機體、槳葉、馬達及電池狀況，完成後口誦結束。"));
            }
            return list;
        }

        public static FlightStep MakeStep(string title, Vector3 p, string kind = "reach", float? yaw = null, float seconds = 0f)
        {
            return new FlightStep
            {
                Title = title,
                Target = p,
                Kind = kind,
                Yaw = yaw,
                Seconds = seconds,
                Radius = LimitHoverRadius,
            };
        }

        public static FlightStep MakeHold(string title, Vector3 p, float? yaw = 0f, float seconds = 5f)
        {
            return MakeStep(title, p, "hold", yaw, seconds);
        }

        public static List<FlightStep> LinkSteps(List<FlightStep> steps)
        {
            for (int i = 0; i < steps.Count; i++)
            {
                if (!steps[i].HasFrom)
                {
                    steps[i].From = i == 0 ? Home : steps[i - 1].Target;
                    steps[i].HasFrom = true;
                }
            }
            return steps;
        }

        public static List<FlightStep> BuildCircuit(string level, int windFrom, bool descend)
        {
            FieldGeometry g = GetGeometry(level);
            float scale = Levels[level].Scale;
            float signX = windFrom == 270 ? -1f : 1f;
            Vector3[] vertices =
            {
                new Vector3(0f, 20f, Home.z),
                new Vector3(signX * g.HalfLength, 20f, Home.z),
                new Vector3(signX * g.HalfLength, 20f, Home.z + g.Depth),
                new Vector3(-signX * g.HalfLength, 20f, Home.z + g.Depth),
                new Vector3(-signX * g.HalfLength, 20f, Home.z),
                new Vector3(0f, 20f, Home.z),
            };

            var route = new List<FlightStep>();
            Vector3 cursor = vertices[0];

            for (int i = 1; i < vertices.Length; i++)
            {
                Vector3 vertex = vertices[i];
                Vector3 prev = vertices[i - 1];
                float trim = 3f * scale;
                Vector3 before = vertex;
                if (i + 1 < vertices.Length)
                    before = Vector3.Lerp(vertex, prev, Mathf.Min(0.2f, trim / HorizDistance(prev, vertex)));

                Vector3 start = cursor;
                int n = Mathf.Max(1, Mathf.CeilToInt(HorizDistance(start, before) / 2f));
                for (int k = 1; k <= n; k++)
                {
                    Vector3 p = Vector3.Lerp(start, before, (float)k / n);
                    FlightStep item = MakeStep($"五邊第 {i} 邊 · 約 20 m", p, "reach", BearingDeg(cursor, p));
                    item.Continuous = true;
                    item.Leg = i;
                    item.Radius = 0.7f;
                    route.Add(item);
                    cursor = p;
                }

                if (i + 1 < vertices.Length)
                {
                    Vector3 next = vertices[i + 1];
                    Vector3 after = Vector3.Lerp(vertex, next, Mathf.Min(0.2f, trim / HorizDistance(vertex, next)));
                    for (int k = 1; k <= 12; k++)
                    {
                        float t = k / 12f;
                        Vector3 p = before * (1f - t) * (1f - t) + vertex * 2f * (1f - t) * t + after * t * t;
                        FlightStep item = MakeStep($"五邊第 {i} 邊 · 約 20 m", p, "reach", BearingDeg(cursor, p));
                        item.Continuous = true;
                        item.Leg = i;
                        item.Radius = 0.7f;
                        route.Add(item);
                        cursor = p;
                    }
                }
            }

            float slopeLen = g.HalfLength - 3f * scale;
            for (int i = 0; i < route.Count; i++)
            {
                FlightStep item = route[i];
                bool climb = item.Leg == 1 && Mathf.Abs(item.Target.x) <= slopeLen && Mathf.Approximately(item.Target.z, Home.z);
                bool descent = descend && item.Leg == 5;
                if (climb || descent)
                {
                    item.Target.y = 1.5f + 18.5f * Mathf.Min(1f, Mathf.Abs(item.Target.x) / slopeLen);
                    item.FlightPath = climb ? "climb" : "descent";
                    item.Title = $"五邊第 {item.Leg} 邊 · {(climb ? "迎風前進爬升" : "前進下降進場")}至 {item.Target.y:F1} m";
                    if (i == 0)
                    {
                        item.From = new Vector3(0f, 1.5f, Home.z);
                        item.HasFrom = true;
                    }
                }
            }
            return route;
        }

        public static List<FlightStep> BuildSteps(string code, string level, int windFrom = 270)
        {
            FieldGeometry g = GetGeometry(level);
            Vector3 h = new Vector3(0f, 1.5f, Home.z);
            var steps = new List<FlightStep>();

            if (code == "B")
            {
                steps.Add(MakeHold("H 朝外 · 停懸至少 5 秒", h));
                int[] yaws = { 90, 180, 270, 0 };
                foreach (int yaw in yaws)
                {
                    FlightStep rot = MakeStep($"順時針旋轉 90° → {yaw}°", h, "rotate", yaw);
                    rot.Clockwise = true;
                    steps.Add(rot);
                    steps.Add(MakeHold($"H 航向 {yaw}° · 停懸至少 5 秒", h, yaw));
                }
                FlightStep land = MakeStep("朝外降落 H · 起落架不得超線", Home, "land", 0f);
                land.LandingZone = "H";
                steps.Add(land);
            }
            else if (code == "C")
            {
                steps.Add(MakeHold("H 朝外 · 停懸至少 5 秒", h));
                steps.Add(MakeStep("朝外前進 P4，進入左圓", g.Points["P4"] + Vector3.up * 1.5f, "reach", 0f));
                string[] sides = { "left", "right" };
                foreach (string side in sides)
                {
                    bool isLeft = side == "left";
                    Vector3 center = isLeft ? g.LeftCenter : g.RightCenter;
                    for (int i = 1; i <= 64; i++)
                    {
                        float t = i * Mathf.PI * 2f / 64f;
                        Vector3 p = center + new Vector3((isLeft ? 1f : -1f) * g.Radius * Mathf.Cos(t), 1.5f, g.Radius * Mathf.Sin(t));
                        string title = isLeft ? "左圓逆時針 P4→P1→P2→P3→P4" : "右圓順時針 P4→P5→P6→P7→P4";
                        float yaw = PosMod((isLeft ? -1f : 1f) * t * Mathf.Rad2Deg, 360f);
                        FlightStep item = MakeStep($"{title} · {i}/64", p, "reach", yaw);
                        item.Continuous = true;
                        item.HasArc = true;
                        item.ArcCenter = center;
                        item.ArcRadius = g.Radius;
                        item.Radius = LimitCircleRadius;
                        steps.Add(item);
                    }
                }
                FlightStep back = MakeStep("機頭朝外，後退返回 H", h, "reach", 0f);
                back.Backwards = true;
                steps.Add(back);
                steps.Add(MakeHold("H 朝外等高懸停 · 口誦結束", h, 0f, 0f));
            }
            else if (code == "D")
            {
                steps.Add(MakeHold("H 朝外穩定高度約 1–2 m", h, 0f, 0f));
                steps.Add(MakeStep("原地轉機頭朝左", h, "rotate", 270f));
                steps.Add(MakeHold("H 朝左 · 停懸至少 5 秒", h, 270f));
                int[] yaws = { 270, 90 };
                foreach (int yaw in yaws)
                {
                    if (yaw == 90)
                    {
                        steps.Add(MakeStep("原地轉機頭朝右", h, "rotate", 90f));
                        steps.Add(MakeHold("H 朝右 · 停懸至少 5 秒", h, 90f));
                    }
                    string[] names = yaw == 270 ? new[] { "P3", "P7", "H" } : new[] { "P7", "P3", "H" };
                    for (int i = 0; i < 3; i++)
                    {
                        Vector3 p = names[i] == "H" ? h : g.Points[names[i]] + Vector3.up * 1.5f;
                        FlightStep move = MakeStep($"{(i == 1 ? "後退" : "前進")}至 {names[i]}", p, "reach", yaw);
                        move.Backwards = i == 1;
                        steps.Add(move);
                        steps.Add(MakeHold($"{names[i]} · 停懸至少 5 秒", p, yaw));
                    }
                }
                steps.Add(MakeStep("原地轉機頭朝外", h, "rotate", 0f));
                steps.Add(MakeHold("H 朝外等高懸停 · 口誦結束", h, 0f, 0f));
            }
            else if (code == "E" || code == "F")
            {
                List<FlightStep> circuit = BuildCircuit(level, windFrom, code == "E");
                if (code == "E")
                {
                    steps.Add(MakeHold("H 朝外 · 約 1–2 m 定點懸停 5 秒以上", h, 0f, 5f));
                    steps.Add(MakeStep($"旋轉機頭朝頂風方向（{windFrom}°）", h, "rotate", windFrom));
                    steps.AddRange(circuit);
                    steps.Add(MakeStep("H 低空轉機頭朝外，準備科目銜接", h, "rotate", 0f));
                    steps.Add(MakeHold("H 約 1–2 m 朝外懸停 · 口誦結束並待命 F", h, 0f, 0f));
                }
                else
                {
                    steps.Add(MakeStep($"H 上方約 1–2 m 轉機頭朝頂風方向（{windFrom}°）", h, "rotate", windFrom));
                    steps.AddRange(circuit);
                    steps.Add(MakeHold("等候監評緊急返航指令", new Vector3(0f, 20f, Home.z), windFrom, 0f));
                }
            }

            return LinkSteps(steps);
        }
    }
}
