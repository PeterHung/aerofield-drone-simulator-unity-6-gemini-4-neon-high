using UnityEngine;

namespace Aerofield
{
    /// <summary>
    /// Procedural audio synthesizer (quadcopter rotor hum, UI tones, soft background music).
    /// Strictly muted by default and silenced on focus loss.
    /// </summary>
    public class FlightAudio : MonoBehaviour
    {
        private const int SampleRate = 22050;
        private static readonly float[] Notes = { 261.63f, 329.63f, 392.0f, 329.63f, 293.66f, 349.23f, 440.0f, 349.23f };

        public bool EffectsEnabled;
        public bool MusicEnabled;
        public bool Focused = true;

        private AudioSource _toneSource;
        private AudioSource _streamSource;
        private float _motorLevel;
        private float _motorFreq = 80f;
        private double _motorPhase;
        private double _musicPhase;
        private double _musicTime;
        private double _outputRate = 48000.0;

        private void Awake()
        {
            _outputRate = AudioSettings.outputSampleRate > 0 ? AudioSettings.outputSampleRate : 48000.0;

            _toneSource = gameObject.AddComponent<AudioSource>();
            _toneSource.playOnAwake = false;
            _toneSource.volume = 0.25f;

            _streamSource = gameObject.AddComponent<AudioSource>();
            _streamSource.playOnAwake = true;
            _streamSource.loop = true;
            _streamSource.volume = 0.2f;
            _streamSource.Play();
        }

        public void UpdateFlight(FlightEngine engine)
        {
            bool active = engine.Flight.Armed && !engine.Paused
                && (engine.Phase == "active" || engine.Phase == "declaration" || engine.Phase == "awaitingEnd");
            _motorLevel = active ? 1f : 0f;
            float horiz = new Vector2(engine.Flight.Velocity.x, engine.Flight.Velocity.z).magnitude;
            _motorFreq = 78f + horiz * 9f + Mathf.Abs(engine.Flight.Velocity.y) * 12f;
        }

        private void OnAudioFilterRead(float[] data, int channels)
        {
            bool playMotor = EffectsEnabled && Focused && _motorLevel > 0.01f;
            bool playMusic = MusicEnabled && Focused;
            if (!playMotor && !playMusic)
            {
                for (int i = 0; i < data.Length; i++) data[i] = 0f;
                return;
            }

            double invRate = 1.0 / _outputRate;
            for (int i = 0; i < data.Length; i += channels)
            {
                float sample = 0f;
                if (playMotor)
                {
                    _motorPhase = (_motorPhase + 2.0 * System.Math.PI * _motorFreq * invRate) % (2.0 * System.Math.PI);
                    sample += (float)(System.Math.Sin(_motorPhase) * 0.22 + System.Math.Sin(_motorPhase * 2.0) * 0.08) * _motorLevel;
                }
                if (playMusic)
                {
                    float note = Notes[(int)(_musicTime / 0.6) % Notes.Length];
                    _musicPhase = (_musicPhase + 2.0 * System.Math.PI * note * invRate) % (2.0 * System.Math.PI);
                    double env = System.Math.Pow(System.Math.Max(0.0, 1.0 - (_musicTime % 0.6) / 0.6), 2.0);
                    sample += (float)((System.Math.Sin(_musicPhase) * 0.14 + System.Math.Sin(_musicPhase * 0.5) * 0.07) * env);
                    _musicTime += invRate;
                }
                for (int c = 0; c < channels; c++)
                    data[i + c] = sample;
            }
        }

        public void Beep(float frequency = 660f)
        {
            if (!EffectsEnabled || !Focused || _toneSource == null) return;
            int count = (int)(SampleRate * 0.12f);
            float[] samples = new float[count];
            for (int i = 0; i < count; i++)
                samples[i] = Mathf.Sin(2f * Mathf.PI * frequency * i / SampleRate) * 0.35f * (1f - (float)i / count);
            AudioClip clip = AudioClip.Create("Beep", count, 1, SampleRate, false);
            clip.SetData(samples, 0);
            _toneSource.PlayOneShot(clip);
        }

        public void SetFocused(bool focused)
        {
            Focused = focused;
            if (!focused && _toneSource != null)
                _toneSource.Stop();
        }

        public void MuteAll()
        {
            EffectsEnabled = false;
            MusicEnabled = false;
            if (_toneSource != null)
                _toneSource.Stop();
        }
    }
}
