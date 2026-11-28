using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Aerofield.Tests
{
    public class FlightEngineTests
    {
        private static FlightEngine Started(string code = "B", TrainingConfig cfg = null)
        {
            var sim = new FlightEngine(cfg ?? new TrainingConfig(), seed: 42);
            sim.ModuleIndex = "ABCDEFG".IndexOf(code);
            sim.StartModule();
            sim.ConfirmStart();
            sim.Arm();
            return sim;
        }

        private static FlightState At(Vector3 p, float yaw = 0f)
        {
            return new FlightState { Position = p, Yaw = yaw, Armed = true };
        }

        private static void Hover(FlightEngine sim, float seconds)
        {
            int steps = Mathf.CeilToInt(seconds * 120f);
            for (int i = 0; i < steps; i++)
                sim.Tick(ControlAxes.Zero, 1f / 120f);
        }

        private static FlightEngine Fly(string code, TrainingConfig cfg, FlightEngine existing = null, bool autoEmergency = false)
        {
            FlightEngine sim = existing ?? Started(code, cfg);
            if (existing != null)
            {
                sim.StartModule();
                sim.ConfirmStart();
                sim.Arm();
            }
            sim.EmergencyAt = autoEmergency ? (cfg.windFrom == 90 ? 24f : 44f) : 10000f;

            for (int frame = 0; frame < 120 * 900; frame++)
            {
                if (sim.Phase != "active" && sim.Phase != "declaration") break;
                if (sim.Phase == "declaration") { sim.ConfirmStart(); continue; }
                if (code == "F" && !autoEmergency && !sim.EmergencyOrigin.HasValue && Mathf.Abs(sim.Flight.Position.x) > 25f)
                {
                    sim.TriggerEmergency();
                    continue;
                }

                FlightStep item = sim.CurrentStep;
                FlightState f = sim.Flight;
                float rad = f.Yaw * Mathf.Deg2Rad;
                float desired = item.Yaw ?? f.Yaw;
                float delta = TrainingSpec.AngleDiff(desired, f.Yaw);
                float dist = TrainingSpec.HorizDistance(item.Target, f.Position);
                float height = item.Kind == "land" ? (dist < 0.3f ? -0.1f : 1.5f) : item.Target.y;

                float wx = Mathf.Clamp((item.Target.x - f.Position.x) * 0.9f - f.Velocity.x * 0.4f, -0.85f, 0.85f);
                float wz = Mathf.Clamp((item.Target.z - f.Position.z) * 0.9f - f.Velocity.z * 0.4f, -0.85f, 0.85f);
                if (item.Continuous)
                {
                    float a = (item.Yaw ?? 0f) * Mathf.Deg2Rad;
                    Vector2 dir = new Vector2(item.Target.x - f.Position.x + Mathf.Sin(a) * 0.8f, item.Target.z - f.Position.z + Mathf.Cos(a) * 0.8f).normalized;
                    wx = Mathf.Clamp((dir.x * 1.2f - f.Velocity.x) * 1.6f, -1f, 1f);
                    wz = Mathf.Clamp((dir.y * 1.2f - f.Velocity.z) * 1.6f, -1f, 1f);
                }
                float tLim = item.Kind == "land" ? 0.22f : 0.65f;
                var inp = new ControlAxes
                {
                    Right = Mathf.Clamp(wx * Mathf.Cos(rad) - wz * Mathf.Sin(rad), -1f, 1f),
                    Forward = Mathf.Clamp(wz * Mathf.Cos(rad) + wx * Mathf.Sin(rad), -1f, 1f),
                    Throttle = Mathf.Clamp((height - f.Position.y) * 0.8f - f.Velocity.y * 0.2f, -tLim, tLim),
                    Yaw = Mathf.Clamp(delta / 25f, -1f, 1f),
                };
                sim.Tick(inp, 1f / 120f);
            }

            Assert.AreEqual("awaitingEnd", sim.Phase, $"Physical flight failed on {cfg.mode}/{cfg.level}/{cfg.assist}/{code}");
            sim.ConfirmEnd();
            Assert.IsTrue(sim.Results.ContainsKey(code) && sim.Results[code].Grade == "S");
            return sim;
        }

        [Test]
        public void OralDeclarationGatesArming()
        {
            var sim = new FlightEngine(seed: 1);
            sim.ModuleIndex = 1;
            sim.StartModule();
            sim.Arm();
            Assert.IsFalse(sim.Flight.Armed);
            Assert.AreEqual("declaration", sim.Phase);
            sim.ConfirmStart();
            sim.Arm();
            Assert.IsTrue(sim.Flight.Armed);
        }

        [Test]
        public void PreAndPostInspectionExcludeExam30MinClock()
        {
            foreach (string code in new[] { "A", "G" })
            {
                var sim = new FlightEngine(seed: 2);
                sim.ModuleIndex = "ABCDEFG".IndexOf(code);
                sim.StartModule();
                sim.Tick(ControlAxes.Zero, 10f);
                Assert.AreEqual(0f, sim.TotalElapsed, 1e-4f);
                Assert.GreaterOrEqual(sim.SessionElapsed, 9.99f);

                List<ChecklistItem> list = TrainingSpec.GetChecklist(code);
                for (int i = 0; i < list.Count; i++)
                {
                    if (code == "A" && i == 10)
                    {
                        foreach (ControlCheckItem c in TrainingSpec.ControlChecks)
                        {
                            var inp = new ControlAxes
                            {
                                Forward = c.Axis == "forward" ? c.Sign : 0f,
                                Right = c.Axis == "right" ? c.Sign : 0f,
                                Throttle = c.Axis == "throttle" ? c.Sign : 0f,
                                Yaw = c.Axis == "yaw" ? c.Sign : 0f,
                            };
                            sim.Tick(inp, 0.02f);
                        }
                        Assert.AreEqual(255, sim.ControlsMask);
                    }
                    sim.CheckNext(i);
                }
                Assert.AreEqual("awaitingEnd", sim.Phase);
                sim.ConfirmEnd();
                Assert.AreEqual("S", sim.Results[code].Grade);
            }
        }

        [Test]
        public void ModuleEStartsWithOutward5sHoverAndTurnsIntoWind()
        {
            foreach (string level in new[] { "I", "II", "III" })
            {
                foreach (int wind in new[] { 90, 270 })
                {
                    List<FlightStep> steps = TrainingSpec.BuildSteps("E", level, wind);
                    Assert.AreEqual("hold", steps[0].Kind);
                    Assert.AreEqual(5f, steps[0].Seconds);
                    Assert.AreEqual(0f, steps[0].Yaw.Value);
                    Assert.AreEqual("rotate", steps[1].Kind);
                    Assert.AreEqual((float)wind, steps[1].Yaw.Value);
                }
            }
        }

        [Test]
        public void EmergencyLandingAllowsAnyHeadingAndNo5sHold()
        {
            var sim = Started("F");
            sim.Flight = At(new Vector3(-25f, 20f, 20f), 90f);
            sim.TriggerEmergency();
            Assert.AreEqual("left", sim.EmergencySide);
            Assert.IsFalse(sim.Steps[sim.Steps.Count - 1].Yaw.HasValue);
            Assert.AreEqual(0f, sim.Steps[2].Seconds);
        }

        [Test]
        public void SafetyBoundariesFailWithGradeU()
        {
            var sim = Started("B");
            sim.Flight = At(new Vector3(0f, 1.5f, -0.1f));
            sim.Tick(ControlAxes.Zero, 0.01f);
            Assert.AreEqual("U", sim.Results["B"].Grade);
        }

        [Test]
        public void FullSevenModuleSessionCompletesPhysically()
        {
            var cfg = new TrainingConfig { mode = "mock", level = "I", assist = "attitude", windFrom = 270 };
            var sim = new FlightEngine(cfg, seed: 7);
            foreach (string code in new[] { "A", "B", "C", "D", "E", "F", "G" })
            {
                if (code == "A" || code == "G")
                {
                    sim.StartModule();
                    List<ChecklistItem> list = TrainingSpec.GetChecklist(code);
                    for (int i = 0; i < list.Count; i++)
                    {
                        if (code == "A" && i == 10)
                        {
                            foreach (ControlCheckItem c in TrainingSpec.ControlChecks)
                            {
                                var inp = new ControlAxes
                                {
                                    Forward = c.Axis == "forward" ? c.Sign : 0f,
                                    Right = c.Axis == "right" ? c.Sign : 0f,
                                    Throttle = c.Axis == "throttle" ? c.Sign : 0f,
                                    Yaw = c.Axis == "yaw" ? c.Sign : 0f,
                                };
                                sim.Tick(inp, 0.02f);
                            }
                        }
                        sim.CheckNext(i);
                    }
                    sim.ConfirmEnd();
                }
                else
                {
                    Fly(code, cfg, sim);
                }
                sim.NextModule();
            }
            Assert.AreEqual("complete", sim.Phase);
            Assert.IsTrue(sim.Passed());
        }
    }
}
