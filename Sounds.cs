// Soft bubble "boops", made in code so there are no audio files to ship.
using System;
using System.IO;
using System.Media;

namespace Blink
{
    static class Sounds
    {
        const int Rate = 44100;

        // One smooth, unbroken "boop": gliding up as the break screen appears, down as it leaves.
        public static void Appear() { Play(Boop(360, 620, 0.32)); }
        public static void Leave() { Play(Boop(620, 300, 0.42)); }

        static void Play(byte[] wav)
        {
            // Play() copies the stream and returns at once.
            using (var player = new SoundPlayer(new MemoryStream(wav))) player.Play();
        }

        // A single pure tone sliding between two pitches, as a WAV file in memory.
        public static byte[] Boop(double from, double to, double seconds)
        {
            int count = (int)(Rate * seconds);
            var samples = new double[count];
            double phase = 0;
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / count;
                double glide = 0.5 - 0.5 * Math.Cos(Math.PI * t);
                phase += 2 * Math.PI * from * Math.Pow(to / from, glide) / Rate;
                // One swell and one long release, with no dip in between.
                double volume = t < 0.1
                    ? Math.Sin(t / 0.1 * Math.PI / 2)
                    : Math.Pow(Math.Cos((t - 0.1) / 0.9 * Math.PI / 2), 1.6);
                samples[i] = Math.Sin(phase) * volume * 0.22;
            }

            var stream = new MemoryStream();
            var w = new BinaryWriter(stream);
            w.Write("RIFF".ToCharArray()); w.Write(36 + count * 2); w.Write("WAVE".ToCharArray());
            w.Write("fmt ".ToCharArray()); w.Write(16); w.Write((short)1); w.Write((short)1);
            w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(count * 2);
            foreach (var sample in samples) w.Write((short)(sample * short.MaxValue));
            w.Flush();
            return stream.ToArray();
        }
    }
}
