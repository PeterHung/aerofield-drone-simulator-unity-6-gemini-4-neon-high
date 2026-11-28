using UnityEngine;

namespace Aerofield
{
    public struct PolledInput
    {
        public ControlAxes Axes;
        public bool Precision;
    }

    /// <summary>
    /// Keyboard + dual virtual-stick controller with neutral-control safety gate
    /// across pause, focus-loss, and dialog transitions.
    /// </summary>
    public class FlightInput
    {
        public const float Deadzone = 0.16f;
        public const float Expo = 1.35f;
        public const float PrecisionScale = 0.35f;

        public bool NeedsNeutral = true;
        public Vector2 LeftStick = Vector2.zero;
        public Vector2 RightStick = Vector2.zero;
        public string StatusText = "鍵盤可用 · 支援虛擬雙搖桿";

        public void Reset()
        {
            NeedsNeutral = true;
            LeftStick = Vector2.zero;
            RightStick = Vector2.zero;
        }

        public static float ApplyCurve(float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value) || Mathf.Abs(value) <= Deadzone)
                return 0f;
            float norm = (Mathf.Min(1f, Mathf.Abs(value)) - Deadzone) / (1f - Deadzone);
            return Mathf.Sign(value) * Mathf.Pow(norm, Expo);
        }

        private static float KeyAxis(bool positive, bool negative)
        {
            return (positive ? 1f : 0f) - (negative ? 1f : 0f);
        }

        public PolledInput Poll(bool blocked)
        {
            var axes = new ControlAxes
            {
                Forward = KeyAxis(Input.GetKey(KeyCode.UpArrow), Input.GetKey(KeyCode.DownArrow)),
                Right = KeyAxis(Input.GetKey(KeyCode.RightArrow), Input.GetKey(KeyCode.LeftArrow)),
                Throttle = KeyAxis(Input.GetKey(KeyCode.W), Input.GetKey(KeyCode.S)),
                Yaw = KeyAxis(Input.GetKey(KeyCode.E) || Input.GetKey(KeyCode.D), Input.GetKey(KeyCode.Q) || Input.GetKey(KeyCode.A)),
            };

            axes.Yaw = Mathf.Clamp(axes.Yaw + LeftStick.x, -1f, 1f);
            axes.Throttle = Mathf.Clamp(axes.Throttle + LeftStick.y, -1f, 1f);
            axes.Right = Mathf.Clamp(axes.Right + RightStick.x, -1f, 1f);
            axes.Forward = Mathf.Clamp(axes.Forward + RightStick.y, -1f, 1f);

            bool precision = Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift);
            bool isNeutral = !precision
                && !Input.GetKey(KeyCode.Return)
                && !Input.GetKey(KeyCode.KeypadEnter)
                && !Input.GetKey(KeyCode.Space)
                && !Input.GetKey(KeyCode.P)
                && !Input.GetKey(KeyCode.R)
                && Mathf.Approximately(axes.Forward, 0f)
                && Mathf.Approximately(axes.Right, 0f)
                && Mathf.Approximately(axes.Throttle, 0f)
                && Mathf.Approximately(axes.Yaw, 0f);

            if (blocked)
                NeedsNeutral = true;
            else if (isNeutral)
                NeedsNeutral = false;

            bool enabled = !blocked && !NeedsNeutral;
            ControlAxes outAxes = enabled ? axes : ControlAxes.Zero;
            if (enabled && precision)
            {
                outAxes.Forward *= PrecisionScale;
                outAxes.Right *= PrecisionScale;
                outAxes.Throttle *= PrecisionScale;
                outAxes.Yaw *= PrecisionScale;
            }

            StatusText = NeedsNeutral
                ? "請放開按鍵並將搖桿置中"
                : "鍵盤可用 · ↑↓←→ 移動 / W S 高度 / Q E 轉向 / Shift 微調";

            return new PolledInput
            {
                Axes = outAxes,
                Precision = precision && enabled,
            };
        }
    }
}
