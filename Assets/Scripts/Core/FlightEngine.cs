using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;

namespace Aerofield
{
    public struct ControlAxes
    {
        public float Forward;
        public float Right;
        public float Throttle;
        public float Yaw;

        public static ControlAxes Zero => new ControlAxes();

        public float GetAxis(string axis)
        {
            switch (axis)
            {
                case "forward": return Forward;
                case "right": return Right;
                case "throttle": return Throttle;
                case "yaw": return Yaw;
                default: return 0f;
            }
        }
    }

    public class FlightState
    {
        public Vector3 Position = TrainingSpec.Home;
        public Vector3 Velocity = Vector3.zero;
        public float Yaw;
        public float Pitch;
        public float Roll;
        public float Battery = 100f;
        public bool Armed;
        public bool Impact;

        public FlightState Clone()
        {
            return new FlightState
            {
                Position = Position,
                Velocity = Velocity,
                Yaw = Yaw,
                Pitch = Pitch,
                Roll = Roll,
                Battery = Battery,
                Armed = Armed,
                Impact = Impact,
            };
        }
    }

    public class ModuleResult
    {
        public string Code;
        public string Grade; // "S", "U", "N"
        public string Reason;
        public float Duration;
        public float Faults;
        public float HeightError;
        public Dictionary<string, float> DeviationSeconds = new Dictionary<string, float>();
        public string Assist;
    }

    public struct StepEvaluation
    {
        public float Distance;
        public bool Stable;
        public bool Complete;
        public float HeightError;
        public bool HeightOk;
        public bool HeadingOk;
        public bool DirectionOk;
        public bool SlopeOk;
    }

    /// <summary>
    /// Pure C# 120 Hz fixed-step flight simulator and AC 107-005D Basic Level evaluator.
    /// Zero scene or UI dependencies for deterministic EditMode unit testing.
    /// </summary>
    public class FlightEngine
    {
        private const int MaxTrailPoints = 320;

        public TrainingConfig Config;
        public FlightState Flight = new FlightState();
        public int ModuleIndex;
        public string Phase = "briefing";
        public List<FlightStep> Steps = new List<FlightStep>();
        public int StepIndex;
        public int CheckedCount;
        public int ControlsMask;
        public float Elapsed;
        public float TotalElapsed;   // Flight exam clock (B-F only, excludes A & G per AC 107-005D)
        public float SessionElapsed; // Total session elapsed including A & G
        public float StableFor;
        public float StepAge;
        public float Faults;
        public float MaxHeightError;
        public Dictionary<string, float> DeviationSeconds = TrainingSpec.EmptyDeviations();
        public List<string> CurrentDeviations = new List<string>();
        public float UnstableFor;
        public Dictionary<string, ModuleResult> Results = new Dictionary<string, ModuleResult>();
        public bool Paused;
        public string Notice = "";
        public float RotationAccum;
        public float ReverseRotation;
        public float CruiseSpeed = -1f;
        public float CruiseFor;
        public Vector3? EmergencyOrigin;
        public float EmergencyAt = 35f;
        public string EmergencySide = "";
        public bool Started;
        public bool EndReady;
        public bool Landed;
        public List<Vector3> Trail = new List<Vector3>();

        private readonly System.Random _rng;

        public FlightEngine(TrainingConfig options = null, int? seed = null)
        {
            Config = options != null ? options.Clone() : new TrainingConfig();
            _rng = seed.HasValue ? new System.Random(seed.Value) : new System.Random();
        }

        public ModuleInfo CurrentModule => TrainingSpec.Modules[ModuleIndex];
        public FlightStep CurrentStep => StepIndex < Steps.Count ? Steps[StepIndex] : null;

        public void Primary()
        {
            if (Paused) return;
            switch (Phase)
            {
                case "briefing": StartModule(); break;
                case "declaration": ConfirmStart(); break;
                case "checklist": CheckNext(CheckedCount); break;
                case "active": Arm(); break;
                case "awaitingEnd": ConfirmEnd(); break;
                case "result": NextModule(); break;
            }
        }

        public void StartModule()
        {
            if (Phase != "briefing") return;
            CheckedCount = 0;
            ControlsMask = 0;
            Elapsed = 0f;
            StableFor = 0f;
            StepIndex = 0;
            Faults = 0f;
            MaxHeightError = 0f;
            DeviationSeconds = TrainingSpec.EmptyDeviations();
            CurrentDeviations.Clear();
            UnstableFor = 0f;
            StepAge = 0f;
            Notice = "";
            Paused = false;
            RotationAccum = 0f;
            ReverseRotation = 0f;
            CruiseSpeed = -1f;
            CruiseFor = 0f;
            EmergencyOrigin = null;
            EmergencySide = "";
            Started = false;
            EndReady = false;
            Landed = false;
            Trail.Clear();
            Trail.Add(Flight.Position);

            string code = CurrentModule.Code;
            Steps = TrainingSpec.BuildSteps(code, Config.level, Config.windFrom);
            Phase = (code == "A" || code == "G") ? "checklist" : "declaration";
            EmergencyAt = 18f + (float)_rng.NextDouble() * 35f;
        }

        public void ConfirmStart()
        {
            if (Phase != "declaration" || Paused) return;
            Started = true;
            if (!EmergencyOrigin.HasValue)
                EmergencyAt += Elapsed;
            Phase = "active";
            StepAge = 0f;
            Notice = EmergencyOrigin.HasValue
                ? "已口誦 3、2、1、Go。立即原處懸停，再自行判斷進場。"
                : "已接獲監評指令並口誦 3、2、1、Go。";
        }

        public void Finish(string grade, string reason)
        {
            string code = CurrentModule.Code;
            Results[code] = new ModuleResult
            {
                Code = code,
                Grade = grade,
                Reason = reason,
                Duration = Elapsed,
                Faults = Faults,
                HeightError = MaxHeightError,
                DeviationSeconds = new Dictionary<string, float>(DeviationSeconds),
                Assist = Config.assist,
            };
            Phase = "result";
            Paused = false;
            if (grade != "S" || (code != "C" && code != "D" && code != "E"))
                Flight.Armed = false;
        }

        public void CheckNext(int index)
        {
            string code = CurrentModule.Code;
            if (Phase != "checklist" || Paused || index != CheckedCount || (code != "A" && code != "G"))
                return;
            if (code == "A" && index == 10 && ControlsMask != 255)
            {
                Notice = "請先完成八方向搖桿功能實測。";
                return;
            }
            CheckedCount++;
            Notice = "";
            if (CheckedCount == TrainingSpec.GetChecklist(code).Count)
            {
                Phase = "awaitingEnd";
                EndReady = true;
            }
        }

        public void ConfirmEnd()
        {
            if (Phase != "awaitingEnd" || Paused || !EndReady) return;
            string code = CurrentModule.Code;
            if ((code == "C" || code == "D" || code == "E") && !Evaluate(Flight, Steps[Steps.Count - 1]).Stable)
            {
                Notice = "請在 H 約 1–2 m 朝外穩定懸停，再口誦結束。";
                return;
            }
            Finish("S", "已完成練習步驟及口誦確認；一般偏差列為改善建議，S 表示練習完成。");
        }

        public void Choose(int index)
        {
            if (Config.mode != "guided" || index < 0 || index >= 7) return;
            if (Phase != "briefing" && Phase != "result" && Phase != "complete") return;
            ModuleIndex = index;
            Phase = "briefing";
            Steps.Clear();
            StepIndex = 0;
            CheckedCount = 0;
            Flight = new FlightState();
            Trail.Clear();
            Elapsed = 0f;
            Paused = false;
            Notice = "";
        }

        public void NextModule()
        {
            if (Phase != "result") return;
            if (ModuleIndex == 6)
            {
                Phase = "complete";
                return;
            }
            if (Results[CurrentModule.Code].Grade != "S")
                Flight = new FlightState();
            ModuleIndex++;
            Phase = "briefing";
            Steps.Clear();
            StepIndex = 0;
            CheckedCount = 0;
            Elapsed = 0f;
            Notice = "";
        }

        public void Skip()
        {
            if (Config.mode != "guided") return;
            if (Phase == "briefing" || Phase == "declaration" || Phase == "checklist" || Phase == "active" || Phase == "awaitingEnd")
                Finish("N", "本次科目略過。");
        }

        public void Repeat()
        {
            if (Config.mode != "guided" || Phase != "result") return;
            Results.Remove(CurrentModule.Code);
            Flight = new FlightState();
            Phase = "briefing";
            StartModule();
        }

        public void Arm()
        {
            if (Phase != "active" || Paused || Flight.Armed || !Started || Landed) return;
            Flight.Armed = true;
            Flight.Position.y = 0.12f;
            Flight.Velocity.y = 1.0f;
        }

        public static (string side, Vector3 center, float radius) NearestCircle(Vector3 p, string level)
        {
            FieldGeometry g = TrainingSpec.GetGeometry(level);
            bool left = TrainingSpec.HorizDistance(p, g.LeftCenter) <= TrainingSpec.HorizDistance(p, g.RightCenter);
            return (left ? "left" : "right", left ? g.LeftCenter : g.RightCenter, g.InnerRadius);
        }

        public void TriggerEmergency()
        {
            if (Paused || CurrentModule.Code != "F" || EmergencyOrigin.HasValue || Phase != "active" || !Flight.Armed || Flight.Position.y < 1f)
                return;
            EmergencyOrigin = Flight.Position;
            var near = NearestCircle(Flight.Position, Config.level);
            EmergencySide = near.side;

            FlightStep holdHere = TrainingSpec.MakeStep("緊急返航：立即原處懸停", Flight.Position, "emergency", Flight.Yaw);
            FlightStep approach = TrainingSpec.MakeStep(
                $"手動穩定進場至{(near.side == "left" ? "左" : "右")}側內圈約 1–2 m",
                near.center + Vector3.up * 1.5f
            );
            approach.Approach = true;
            approach.Radius = 0.8f;

            FlightStep stabilize = TrainingSpec.MakeHold("內圈上方穩定下降率", near.center + Vector3.up * 1.5f, null, 0f);
            FlightStep landing = TrainingSpec.MakeStep("精準降落近側內圈，不得壓線或撞角錐", near.center, "land");
            landing.Radius = near.radius;
            landing.LandingZone = near.side;

            Steps = TrainingSpec.LinkSteps(new List<FlightStep> { holdHere, approach, stabilize, landing });
            StepIndex = 0;
            StepAge = 0f;
            StableFor = 0f;
            Phase = "declaration";
            Started = false;
            Notice = "監評：緊急返航！立即原處懸停，口誦「3、2、1、Go」後確認。";
        }

        public static void Advance(FlightState f, ControlAxes input, TrainingConfig options, float dt, float timeSec)
        {
            if (!f.Armed || dt <= 0f) return;
            f.Impact = false;
            bool posMode = options.assist == "position";
            float wind = posMode ? 0f : (options.mode == "guided" ? 0.35f : 0.9f);
            float rad = f.Yaw * Mathf.Deg2Rad;
            float ax = (input.Right * Mathf.Cos(rad) + input.Forward * Mathf.Sin(rad)) * 5.0f;
            float az = (input.Forward * Mathf.Cos(rad) - input.Right * Mathf.Sin(rad)) * 5.0f;
            bool neutral = Mathf.Abs(input.Forward) < 0.01f && Mathf.Abs(input.Right) < 0.01f;
            float damping = posMode ? (neutral ? 4.5f : 2.2f) : 0.7f;
            float windDir = options.windFrom == 270 ? 1f : -1f;

            f.Velocity.x += (ax + (Mathf.Sin(timeSec * 0.43f) * 0.15f + windDir) * wind - f.Velocity.x * damping) * dt;
            f.Velocity.z += (az + Mathf.Cos(timeSec * 0.31f) * wind * 0.15f - f.Velocity.z * damping) * dt;

            float vertical = input.Throttle * 2.0f;
            if (input.Throttle < 0f && f.Position.y < TrainingSpec.LimitDescentHeight)
                vertical = Mathf.Max(vertical, -TrainingSpec.LimitDescentSpeed);
            f.Velocity.y += (vertical - f.Velocity.y) * Mathf.Min(1f, dt * 4f);

            f.Yaw = TrainingSpec.PosMod(f.Yaw + input.Yaw * 65f * dt, 360f);
            f.Position += f.Velocity * dt;
            f.Pitch = Mathf.Lerp(f.Pitch, input.Forward * 0.18f, Mathf.Min(1f, dt * 5f));
            f.Roll = Mathf.Lerp(f.Roll, -input.Right * 0.18f, Mathf.Min(1f, dt * 5f));
            f.Battery = Mathf.Max(0f, f.Battery - dt * 0.035f);

            if (f.Position.y <= 0f)
            {
                f.Impact = f.Velocity.y < -TrainingSpec.LimitHardLanding;
                f.Position.y = 0f;
                f.Velocity = Vector3.zero;
                f.Armed = false;
            }
        }

        public static bool FootprintInside(FlightState f, Vector3 center, float radius)
        {
            float a = f.Yaw * Mathf.Deg2Rad;
            float margin = radius - TrainingSpec.LimitLineWidth * 0.5f;
            float[] signs = { -1f, 1f };
            foreach (float sx in signs)
            {
                foreach (float sz in signs)
                {
                    float gx = sx * TrainingSpec.LimitGearWidth;
                    float gz = sz * TrainingSpec.LimitGearLength;
                    Vector3 pt = f.Position + new Vector3(gx * Mathf.Cos(a) + gz * Mathf.Sin(a), 0f, gz * Mathf.Cos(a) - gx * Mathf.Sin(a));
                    if (TrainingSpec.HorizDistance(pt, center) >= margin)
                        return false;
                }
            }
            return true;
        }

        public static bool HeightOk(float y, float target)
        {
            if (Mathf.Approximately(target, 1.5f))
                return y >= 1f && y <= 2f;
            return Mathf.Abs(y - target) <= TrainingSpec.LimitHighAltitude;
        }

        public static StepEvaluation Evaluate(FlightState f, FlightStep item)
        {
            float dist = TrainingSpec.HorizDistance(f.Position, item.Target);
            float speed = new Vector2(f.Velocity.x, f.Velocity.z).magnitude;
            bool headingOk = !item.Yaw.HasValue || Mathf.Abs(TrainingSpec.AngleDiff(f.Yaw, item.Yaw.Value)) <= TrainingSpec.LimitHeading;
            bool airborne = f.Armed && f.Position.y > 0.5f;
            bool inPos = dist <= item.Radius;
            bool hasPath = !string.IsNullOrEmpty(item.FlightPath);
            bool altOk = hasPath
                ? Mathf.Abs(f.Position.y - item.Target.y) <= TrainingSpec.LimitSlopeHeight
                : HeightOk(f.Position.y, item.Target.y);

            float headingRad = (item.Yaw ?? f.Yaw) * Mathf.Deg2Rad;
            float fwdSpeed = f.Velocity.x * Mathf.Sin(headingRad) + f.Velocity.z * Mathf.Cos(headingRad);
            bool slopeOk = !hasPath || (
                fwdSpeed >= TrainingSpec.LimitMinCruise
                && (item.FlightPath == "climb" ? f.Velocity.y > 0.03f : f.Velocity.y < -0.03f)
            );

            float trackYaw = TrainingSpec.PosMod(Mathf.Atan2(f.Velocity.x, f.Velocity.z) * Mathf.Rad2Deg, 360f);
            float expectedTrack = (item.Yaw ?? 0f) + (item.Backwards ? 180f : 0f);
            bool motionOk = !item.Yaw.HasValue || Mathf.Abs(TrainingSpec.AngleDiff(trackYaw, expectedTrack)) <= TrainingSpec.LimitTrackHeading;
            bool directionOk = item.Continuous || speed < 0.15f || motionOk;
            bool stable = airborne && inPos && altOk && headingOk && speed < TrainingSpec.LimitHoverSpeed && Mathf.Abs(f.Velocity.y) < TrainingSpec.LimitVerticalSpeed;

            bool complete = false;
            if (item.Kind == "land")
                complete = !f.Armed && f.Position.y == 0f && headingOk && FootprintInside(f, item.Target, item.Radius);
            else if (item.Kind == "reach")
                complete = airborne && inPos && altOk && headingOk && directionOk && slopeOk;

            return new StepEvaluation
            {
                Distance = dist,
                Stable = stable,
                Complete = complete,
                HeightError = Mathf.Abs(f.Position.y - item.Target.y),
                HeightOk = altOk,
                HeadingOk = headingOk,
                DirectionOk = directionOk,
                SlopeOk = slopeOk,
            };
        }

        public static float Projection(Vector3 p, Vector3 a, Vector3 b)
        {
            Vector2 line = new Vector2(b.x - a.x, b.z - a.z);
            float sqr = line.sqrMagnitude;
            if (sqr == 0f) return 0f;
            return Mathf.Clamp01(Vector2.Dot(new Vector2(p.x - a.x, p.z - a.z), line) / sqr);
        }

        public static float SegmentDistance(Vector3 p, Vector3 a, Vector3 b)
        {
            return TrainingSpec.HorizDistance(p, Vector3.Lerp(a, b, Projection(p, a, b)));
        }

        public static List<string> ComputeDeviations(FlightState f, FlightStep item)
        {
            StepEvaluation e = Evaluate(f, item);
            Vector3 prior = item.HasFrom ? item.From : TrainingSpec.Home;
            float speed = new Vector2(f.Velocity.x, f.Velocity.z).magnitude;
            var bad = new Dictionary<string, bool>();

            if (item.Kind == "land")
            {
                bad["position"] = !FootprintInside(f, item.Target, item.Radius);
                bad["descent"] = Mathf.Abs(f.Velocity.y) > TrainingSpec.LimitSafeLanding;
                bad["heading"] = !e.HeadingOk;
            }
            else if (item.Kind == "hold" || item.Kind == "emergency" || item.Kind == "rotate")
            {
                bad["position"] = e.Distance > item.Radius;
                bad["height"] = !e.HeightOk;
                bad["heading"] = item.Kind != "rotate" && !e.HeadingOk;
                bad["speed"] = speed >= TrainingSpec.LimitHoverSpeed;
                bad["descent"] = Mathf.Abs(f.Velocity.y) >= TrainingSpec.LimitVerticalSpeed;
            }
            else if (item.Approach)
            {
                bad["height"] = f.Position.y > prior.y + 2f || f.Position.y < 1f;
                bad["approach"] = f.Position.y > 2f && -f.Velocity.y > Mathf.Max(0.3f, speed * TrainingSpec.LimitGlideSlope);
                bad["speed"] = speed > TrainingSpec.LimitMaxCruise;
            }
            else
            {
                float expectedY = Mathf.Lerp(prior.y, item.Target.y, Projection(f.Position, prior, item.Target));
                bool hasPath = !string.IsNullOrEmpty(item.FlightPath);
                bad["height"] = hasPath
                    ? Mathf.Abs(f.Position.y - expectedY) > TrainingSpec.LimitSlopeHeight
                    : !HeightOk(f.Position.y, expectedY);
                bad["position"] = item.HasArc
                    ? Mathf.Abs(TrainingSpec.HorizDistance(f.Position, item.ArcCenter) - item.ArcRadius) > item.ArcRadius * 0.4f + TrainingSpec.LimitAircraftRadius
                    : SegmentDistance(f.Position, prior, item.Target) > TrainingSpec.LimitRouteRadius;
                bad["heading"] = !e.HeadingOk;
                if (item.Continuous)
                {
                    bad["speed"] = speed < TrainingSpec.LimitMinCruise || speed > TrainingSpec.LimitMaxCruise;
                    float trackYaw = TrainingSpec.PosMod(Mathf.Atan2(f.Velocity.x, f.Velocity.z) * Mathf.Rad2Deg, 360f);
                    bad["direction"] = speed >= TrainingSpec.LimitMinCruise && Mathf.Abs(TrainingSpec.AngleDiff(f.Yaw, trackYaw)) > TrainingSpec.LimitTrackHeading;
                }
                else
                {
                    bad["direction"] = !e.DirectionOk;
                }
                if (hasPath)
                    bad["direction"] = bad["direction"] || !e.SlopeOk;
            }

            var reasons = new List<string>();
            foreach (var kv in bad)
                if (kv.Value) reasons.Add(kv.Key);
            return reasons;
        }

        private void RecordDeviations(List<string> reasons, float dt, bool count)
        {
            CurrentDeviations.Clear();
            foreach (string key in reasons)
                if (!CurrentDeviations.Contains(key)) CurrentDeviations.Add(key);
            if (count && CurrentDeviations.Count > 0)
            {
                Faults += dt;
                foreach (string key in CurrentDeviations)
                    DeviationSeconds[key] += dt;
            }
        }

        private void UpdateHold(FlightStep item, bool stable, float dt)
        {
            if (stable)
            {
                StableFor += dt;
                UnstableFor = 0f;
                return;
            }
            UnstableFor += dt;
            bool minor = TrainingSpec.HorizDistance(Flight.Position, item.Target) <= item.Radius + 0.5f
                && Mathf.Abs(Flight.Position.y - item.Target.y) <= 0.75f
                && (!item.Yaw.HasValue || Mathf.Abs(TrainingSpec.AngleDiff(Flight.Yaw, item.Yaw.Value)) <= 55f)
                && new Vector2(Flight.Velocity.x, Flight.Velocity.z).magnitude < 1.8f
                && Mathf.Abs(Flight.Velocity.y) < 1f;
            if (!minor || UnstableFor > TrainingSpec.LimitHoldCorrection)
                StableFor = 0f;
        }

        private void AppendTrail(Vector3 p)
        {
            if (Trail.Count == 0 || (Trail[Trail.Count - 1] - p).sqrMagnitude >= 0.09f)
            {
                Trail.Add(p);
                if (Trail.Count > MaxTrailPoints)
                    Trail.RemoveAt(0);
            }
        }

        public void Tick(ControlAxes input, float dt)
        {
            if (Paused || dt <= 0f) return;
            if (Phase != "active" && Phase != "declaration" && Phase != "checklist" && Phase != "awaitingEnd")
                return;
            if (dt > 0.05f)
            {
                float rem = dt;
                while (rem > 1e-6f)
                {
                    Tick(input, Mathf.Min(0.05f, rem));
                    rem -= 0.05f;
                }
                return;
            }

            Elapsed += dt;
            SessionElapsed += dt;
            string code = CurrentModule.Code;
            if (code != "A" && code != "G")
                TotalElapsed += dt;

            if (TotalElapsed >= 1800f)
            {
                Finish("U", "超過 30 分鐘術科飛行測驗時限（不含飛行前、後檢查）。");
                return;
            }

            if (Phase == "checklist")
            {
                if (code == "A" && CheckedCount == 10)
                {
                    for (int i = 0; i < 8; i++)
                    {
                        ControlCheckItem c = TrainingSpec.ControlChecks[i];
                        if (input.GetAxis(c.Axis) * c.Sign > 0.7f)
                            ControlsMask |= 1 << i;
                    }
                }
                return;
            }

            if ((code == "A" || code == "G") && Phase == "awaitingEnd") return;
            if (Phase == "declaration" && !EmergencyOrigin.HasValue) return;

            FlightState before = Flight.Clone();
            Advance(Flight, input, Config, dt, TotalElapsed);
            if (Flight.Armed) AppendTrail(Flight.Position);

            FieldGeometry g = TrainingSpec.GetGeometry(Config.level);
            FlightStep item = CurrentStep;

            if (Flight.Impact) { Finish("U", "下降速度過大，造成撞擊性落地。"); return; }
            if (Flight.Position.z < 0f) { Finish("U", "重大違失：飛越應考人後方。"); return; }
            if (Mathf.Abs(Flight.Position.x) > g.HalfLength + 10f || Flight.Position.z > TrainingSpec.Home.z + g.Depth + 15f || Flight.Position.y > 35f)
            {
                Finish("U", "超出模擬安全空域。");
                return;
            }
            if (Flight.Battery <= 0f) { Finish("U", "電池耗盡，訓練中止。"); return; }
            if (Flight.Position.y < TrainingSpec.LimitConeHeight)
            {
                foreach (Vector3 cone in g.Points.Values)
                {
                    if (SegmentDistance(cone, before.Position, Flight.Position) < TrainingSpec.LimitAircraftRadius + TrainingSpec.LimitConeRadius)
                    {
                        Finish("U", "重大違失：撞擊角錐。");
                        return;
                    }
                }
            }

            if (before.Armed && !Flight.Armed)
            {
                Landed = true;
                if (item == null || item.Kind != "land" || !Evaluate(Flight, item).Complete)
                {
                    Finish("U", "未依程序降落，或起落架超出落區／壓到標線。");
                    return;
                }
                if (Mathf.Abs(before.Velocity.y) > TrainingSpec.LimitSafeLanding || new Vector2(before.Velocity.x, before.Velocity.z).magnitude > TrainingSpec.LimitHoverSpeed)
                {
                    Finish("U", "降落不穩定：下降率或水平速度超過模擬容差。");
                    return;
                }
            }

            if (Phase == "declaration")
            {
                StepAge += dt;
                if (EmergencyOrigin.HasValue && (
                    TrainingSpec.HorizDistance(Flight.Position, EmergencyOrigin.Value) > TrainingSpec.LimitEmergencyHorizontal
                    || Mathf.Abs(Flight.Position.y - EmergencyOrigin.Value.y) > TrainingSpec.LimitEmergencyVertical))
                {
                    Finish("U", "接獲緊急返航後未立即原處懸停。");
                }
                else if (StepAge > TrainingSpec.LimitEmergencyResponse)
                {
                    Finish("U", "緊急口令未在 30 秒內確認。");
                }
                return;
            }

            if (Phase == "awaitingEnd")
            {
                if (code == "C" || code == "D" || code == "E")
                {
                    FlightStep last = Steps[Steps.Count - 1];
                    EndReady = Evaluate(Flight, last).Stable;
                    RecordDeviations(ComputeDeviations(Flight, last), dt, true);
                }
                return;
            }

            if (item == null) return;

            StepAge += dt;
            if (code == "F" && !EmergencyOrigin.HasValue && Flight.Armed && Flight.Position.y >= 1f && Elapsed >= EmergencyAt)
            {
                TriggerEmergency();
                return;
            }

            StepEvaluation e = Evaluate(Flight, item);
            if (Flight.Armed && !item.Approach && item.Kind != "land" && (item.Continuous || StepAge > TrainingSpec.LimitRecovery))
                MaxHeightError = Mathf.Max(MaxHeightError, e.HeightError);

            float yawDelta = TrainingSpec.AngleDiff(Flight.Yaw, before.Yaw);
            if (item.Kind == "rotate" && item.Clockwise)
            {
                RotationAccum += yawDelta;
                ReverseRotation += Mathf.Max(0f, -yawDelta);
                if (ReverseRotation > TrainingSpec.LimitReverseCorrection)
                {
                    Finish("U", "四面停懸未依規定順時針旋轉。");
                    return;
                }
            }

            float speed = new Vector2(Flight.Velocity.x, Flight.Velocity.z).magnitude;
            if (item.Continuous && speed >= 0.5f)
            {
                if (CruiseFor < 2f)
                    CruiseSpeed = CruiseSpeed < 0f ? speed : (CruiseSpeed * CruiseFor + speed * dt) / (CruiseFor + dt);
                CruiseFor += dt;
            }
            if (!item.Continuous)
            {
                CruiseSpeed = -1f;
                CruiseFor = 0f;
            }

            List<string> reasons = ComputeDeviations(Flight, item);
            if (item.Continuous)
            {
                if (CruiseFor >= 2f && CruiseSpeed >= 0f && Mathf.Abs(speed - CruiseSpeed) > TrainingSpec.LimitCruiseVariation)
                    reasons.Add("speed");
                if (Mathf.Max(Mathf.Abs(Flight.Roll - before.Roll), Mathf.Abs(Flight.Pitch - before.Pitch)) / dt > TrainingSpec.LimitAttitudeRate)
                    reasons.Add("attitude");
            }
            RecordDeviations(reasons, dt, Flight.Armed && (item.Continuous || StepAge > TrainingSpec.LimitRecovery));

            if (item.Kind == "hold" || item.Kind == "emergency")
                UpdateHold(item, e.Stable, dt);

            bool rotateDone = item.Kind == "rotate" && e.Stable && (!item.Clockwise || RotationAccum >= 90f - TrainingSpec.LimitHeading);
            bool holdDone = (item.Kind == "hold" || item.Kind == "emergency") && e.Stable && StableFor >= item.Seconds;

            if (e.Complete || rotateDone || holdDone)
            {
                if (code == "F" && !EmergencyOrigin.HasValue && StepIndex == Steps.Count - 1)
                {
                    TriggerEmergency();
                    return;
                }
                StepIndex++;
                StableFor = 0f;
                UnstableFor = 0f;
                CurrentDeviations.Clear();
                StepAge = 0f;
                RotationAccum = 0f;
                ReverseRotation = 0f;
                if (StepIndex >= Steps.Count)
                {
                    Phase = "awaitingEnd";
                    EndReady = true;
                }
            }
        }

        public bool Passed()
        {
            foreach (ModuleInfo m in TrainingSpec.Modules)
                if (!Results.TryGetValue(m.Code, out ModuleResult r) || r.Grade != "S")
                    return false;
            return true;
        }

        public string Instruction()
        {
            switch (Phase)
            {
                case "briefing": return CurrentModule.Description;
                case "declaration":
                    return EmergencyOrigin.HasValue
                        ? "監評：緊急返航！立即原處懸停，口誦「3、2、1、Go」後確認。"
                        : "接獲監評指令，請口誦「3、2、1、Go」後確認。";
                case "checklist": return "依自備表及指定順序檢查，完成後按確認。";
                case "awaitingEnd":
                    string c = CurrentModule.Code;
                    return (c == "C" || c == "D" || c == "E")
                        ? "保持 H 上方約 1–2 m 朝外懸停，口誦「結束」後確認。"
                        : "請口誦「結束」後確認。";
                case "result": return Results[CurrentModule.Code].Reason;
                case "complete":
                    return Passed() ? "七科練習完成，可匯出本次訓練紀錄。" : "本次訓練結束，請查看科目紀錄與待改善項目。";
            }

            FlightStep item = CurrentStep;
            if (item == null) return "";
            if (!Flight.Armed && item.Kind != "land")
                return item.FlightPath == "climb"
                    ? "按 Space 啟動馬達，再同時前進與爬升（↑＋W）。"
                    : "按 Space 啟動馬達，W 緩緩爬升至 1–2 m。";
            if (!string.IsNullOrEmpty(item.FlightPath))
                return item.Title + (item.FlightPath == "climb" ? " · 同時使用 ↑＋W" : " · 同時使用 ↑＋S");
            if (item.Kind == "land")
                return item.Title + " · S 緩降，觸地下降率需低於 1 m/s。";
            return item.Title;
        }

        public string CorrectionHint()
        {
            FlightStep item = CurrentStep;
            if (item == null) return "";
            if (!string.IsNullOrEmpty(item.FlightPath) && CurrentDeviations.Count > 0)
                return $"同時前進與{(item.FlightPath == "climb" ? "上升（↑＋W）" : "下降（↑＋S）")}，目標航點高度 {item.Target.y:F1} m。";
            if (CurrentDeviations.Contains("height"))
                return $"W／S 調整高度：目前 {Flight.Position.y:F1} m → 目標 {item.Target.y:F1} m。";
            if (CurrentDeviations.Contains("heading"))
                return $"Q／E 調整機頭：目前 {(int)Flight.Yaw:D3}° → 目標 {(int)(item.Yaw ?? 0f):D3}°。";
            if (CurrentDeviations.Contains("position"))
                return $"修正位置：距離目標 {TrainingSpec.HorizDistance(Flight.Position, item.Target):F1} m，沿引導航線靠近。";
            if (CurrentDeviations.Contains("descent"))
                return "放開 W／S 並稍候穩定，減少升降速度。";
            if (CurrentDeviations.Contains("direction"))
                return item.Backwards ? "維持機頭朝向，使用後退鍵。" : "調整機頭，使飛行方向與航向一致。";
            if (CurrentDeviations.Contains("speed"))
                return "放開方向鍵減速；按住 Shift 可慢速微調。";
            if (CurrentDeviations.Contains("approach"))
                return "延長進場距離，配合前進放緩下降。";
            return "";
        }

        public string ExportJson()
        {
            var sb = new StringBuilder();
            string annotation = Config.assist == "position" ? "定位模式" : "一般測驗";
            sb.AppendLine("{");
            sb.AppendLine("  \"schema_version\": 2,");
            sb.AppendLine("  \"application\": \"AEROFIELD Unity\",");
            sb.AppendLine($"  \"engine\": \"Unity {Application.unityVersion}\",");
            sb.AppendLine($"  \"exported_at\": \"{DateTime.Now:yyyy-MM-ddTHH:mm:ss}\",");
            sb.AppendLine($"  \"reference\": \"{EscapeJson(TrainingSpec.Reference)}\",");
            sb.AppendLine("  \"rating_level\": \"無人多旋翼機基本級\",");
            sb.AppendLine($"  \"annotation\": \"{annotation}\",");
            sb.AppendLine("  \"assessment\": \"practice-completion\",");
            sb.AppendLine("  \"timer_policy\": \"exclude-pre-and-post-flight-inspection\",");
            sb.AppendLine($"  \"config\": {{ \"mode\": \"{Config.mode}\", \"level\": \"{Config.level}\", \"assist\": \"{Config.assist}\", \"wind_from\": {Config.windFrom} }},");
            sb.AppendLine($"  \"total_duration\": {TotalElapsed:F2},");
            sb.AppendLine($"  \"session_duration\": {SessionElapsed:F2},");
            sb.AppendLine($"  \"passed\": {(Passed() ? "true" : "false")},");
            sb.AppendLine("  \"results\": {");
            int idx = 0;
            foreach (var kv in Results)
            {
                ModuleResult r = kv.Value;
                sb.Append($"    \"{r.Code}\": {{ \"grade\": \"{r.Grade}\", \"duration\": {r.Duration:F2}, \"faults\": {r.Faults:F2}, \"height_error\": {r.HeightError:F2}, \"reason\": \"{EscapeJson(r.Reason)}\" }}");
                sb.AppendLine(++idx < Results.Count ? "," : "");
            }
            sb.AppendLine("  }");
            sb.AppendLine("}");
            return sb.ToString();
        }

        private static string EscapeJson(string s)
        {
            return (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"").Replace("\n", "\\n");
        }

        public static string FormatTime(float seconds)
        {
            int total = Mathf.Max(0, (int)seconds);
            return $"{total / 60:D2}:{total % 60:D2}";
        }
    }
}
