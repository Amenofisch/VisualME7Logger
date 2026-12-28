using System;
using System.IO;
using System.Media;

namespace VisualME7Logger.Dashboard
{
    /// <summary>One short, soft beep. Windows plays it in the background, so Play returns at once.</summary>
    public sealed class Beep : IDisposable
    {
        const int Rate = 22050;
        const int Hertz = 1200;
        const int Milliseconds = 70;

        readonly SoundPlayer player = new SoundPlayer(new MemoryStream(CreateWave()));

        public Beep()
        {
            this.player.Load();
        }

        public void Play()
        {
            try
            {
                this.player.Play();
            }
            catch (Exception)
            {
                // A computer without a sound device still shows the colors.
            }
        }

        /// <summary>16 bit mono WAV.</summary>
        public static byte[] CreateWave()
        {
            int count = Rate * Milliseconds / 1000;
            MemoryStream file = new MemoryStream();
            BinaryWriter w = new BinaryWriter(file);
            w.Write("RIFF"u8);
            w.Write(36 + count * 2);
            w.Write("WAVEfmt "u8);
            w.Write(16);
            w.Write((short)1);
            w.Write((short)1);
            w.Write(Rate);
            w.Write(Rate * 2);
            w.Write((short)2);
            w.Write((short)16);
            w.Write("data"u8);
            w.Write(count * 2);
            for (int i = 0; i < count; ++i)
            {
                // The short ramp avoids clicks.
                double ramp = Math.Min(1, Math.Min(i, count - 1 - i) / 300.0);
                w.Write((short)(Math.Sin(2 * Math.PI * Hertz * i / Rate) * ramp * 9000));
            }
            return file.ToArray();
        }

        public void Dispose()
        {
            this.player.Dispose();
        }
    }
}
