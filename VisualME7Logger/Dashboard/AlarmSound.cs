using System;
using System.IO;
using System.Media;

namespace VisualME7Logger.Dashboard
{
    /// <summary>Which alarms of a gauge are audible.</summary>
    public enum SoundMode
    {
        Off,
        Danger,
        WarningAndDanger
    }

    /// <summary>Decides when a tone is due. Danger repeats while it lasts, a warning sounds once.</summary>
    public class AlarmSoundTimer
    {
        public const int RepeatMs = 1200;

        AlarmLevel last = AlarmLevel.None;
        long lastPlayed;

        public AlarmLevel Next(AlarmLevel level, long nowMs)
        {
            bool raised = level > this.last;
            this.last = level;
            if (raised || level == AlarmLevel.Danger && nowMs - this.lastPlayed >= RepeatMs)
            {
                this.lastPlayed = nowMs;
                return level;
            }
            return AlarmLevel.None;
        }
    }

    /// <summary>Two generated tones. Windows plays them in the background, so Play returns at once.</summary>
    public sealed class AlarmSound : IDisposable
    {
        const int Rate = 22050;

        // High pitched, because engine noise is mostly low.
        readonly SoundPlayer danger = Create(new[] { 2400, 0, 3000, 0, 2400, 0, 3000 }, new[] { 130, 30, 130, 30, 130, 30, 130 });
        readonly SoundPlayer warning = Create(new[] { 1500 }, new[] { 250 });

        public void Play(AlarmLevel level)
        {
            if (level == AlarmLevel.None)
            {
                return;
            }
            try
            {
                (level == AlarmLevel.Danger ? this.danger : this.warning).Play();
            }
            catch (Exception)
            {
                // A computer without a sound device still shows the colors.
            }
        }

        static SoundPlayer Create(int[] hertz, int[] milliseconds)
        {
            SoundPlayer player = new SoundPlayer(new MemoryStream(CreateWave(hertz, milliseconds)));
            player.Load();
            return player;
        }

        /// <summary>16 bit mono WAV of consecutive tones. 0 Hz is silence.</summary>
        public static byte[] CreateWave(int[] hertz, int[] milliseconds)
        {
            MemoryStream samples = new MemoryStream();
            BinaryWriter data = new BinaryWriter(samples);
            for (int t = 0; t < hertz.Length; ++t)
            {
                int count = Rate * milliseconds[t] / 1000;
                for (int i = 0; i < count; ++i)
                {
                    // Clipped sine: louder than a pure one. The short ramp avoids clicks.
                    double wave = Math.Clamp(1.8 * Math.Sin(2 * Math.PI * hertz[t] * i / Rate), -1, 1);
                    double ramp = Math.Min(1, Math.Min(i, count - 1 - i) / 60.0);
                    data.Write((short)(wave * ramp * 32000));
                }
            }
            byte[] pcm = samples.ToArray();
            MemoryStream file = new MemoryStream();
            BinaryWriter w = new BinaryWriter(file);
            w.Write("RIFF"u8);
            w.Write(36 + pcm.Length);
            w.Write("WAVEfmt "u8);
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data"u8);
            w.Write(pcm.Length);
            w.Write(pcm);
            return file.ToArray();
        }

        public void Dispose()
        {
            this.danger.Dispose();
            this.warning.Dispose();
        }
    }
}
