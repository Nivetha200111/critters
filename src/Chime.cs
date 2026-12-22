// Two soft little tunes, made here rather than shipped as files.
using System;
using System.IO;
using System.Media;

namespace Critters
{
    static class Chime
    {
        const int Rate = 22050;
        static readonly SoundPlayer done = Tune(523.25, 659.25, 783.99, 1046.5); // rising: ta-da
        static readonly SoundPlayer hey = Tune(783.99, 1046.5, 0, 783.99, 1046.5); // hey, hey
        static DateTime last;

        public static void Play(bool needsYou)
        {
            if ((DateTime.UtcNow - last).TotalSeconds < 2) return; // several at once make one sound
            last = DateTime.UtcNow;
            try { (needsYou ? hey : done).Play(); }
            catch (InvalidOperationException) { }
        }

        static SoundPlayer Tune(params double[] notes)
        {
            int gap = Rate / 9, total = gap * notes.Length + Rate / 3;
            var wave = new double[total];
            for (int n = 0; n < notes.Length; n++)
                for (int i = 0; i + n * gap < total && notes[n] > 0; i++)
                {
                    var t = i / (double)Rate;
                    var ring = Math.Exp(-9 * t) * Math.Min(1, t * 200); // a plucked, music-box shape
                    wave[i + n * gap] += 0.11 * ring * (Math.Sin(2 * Math.PI * notes[n] * t) + 0.3 * Math.Sin(4 * Math.PI * notes[n] * t));
                }
            var file = new MemoryStream();
            var w = new BinaryWriter(file);
            w.Write("RIFF".ToCharArray()); w.Write(36 + total * 2); w.Write("WAVEfmt ".ToCharArray());
            w.Write(16); w.Write((short)1); w.Write((short)1); w.Write(Rate); w.Write(Rate * 2); w.Write((short)2); w.Write((short)16);
            w.Write("data".ToCharArray()); w.Write(total * 2);
            foreach (var s in wave) w.Write((short)(Math.Max(-1, Math.Min(1, s)) * short.MaxValue));
            w.Flush();
            file.Position = 0;
            return new SoundPlayer(file);
        }
    }
}
