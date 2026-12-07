using System.Globalization;
using Tabletop.Sounds;

namespace Tabletop.Sounds.Tests;

public class SoundTests
{
    static readonly string Shipped = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../client/content/sounds"));
    static readonly string Source = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "../../../../../scripts/Sounds"));

    public static TheoryData<string> Names() { var d = new TheoryData<string>(); foreach (var r in Recordings.All) d.Add(r.Name); return d; }
    static byte[] Bytes(string name) => File.ReadAllBytes(Path.Combine(Shipped, $"{name}.wav"));
    static short[] Pcm(byte[] wav) => Enumerable.Range(0, (wav.Length - 44) / 2).Select(i => BitConverter.ToInt16(wav, 44 + 2 * i)).ToArray();

    [Fact]
    public void The_sounds_are_the_files_the_client_loads() =>
        Assert.Equal(["shoot-1", "shoot-2", "shoot-3", "shoot-4", "shoot-5", "impact", "miss", "melee", "whiff", "block", "wound", "cast-friendly",
            "cast-enemy", "fizzle", "move", "wipe"], Recordings.All.Select(r => r.Name));

    [Theory, MemberData(nameof(Names))]
    public void A_sound_is_a_16_bit_mono_wav_under_three_seconds(string name)
    {
        var wav = Bytes(name);
        Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4)); Assert.Equal("WAVE", System.Text.Encoding.ASCII.GetString(wav, 8, 4));
        Assert.Equal((short)1, BitConverter.ToInt16(wav, 20));          // PCM
        Assert.Equal((short)1, BitConverter.ToInt16(wav, 22));          // mono
        Assert.Equal(44100, BitConverter.ToInt32(wav, 24));
        Assert.Equal((short)16, BitConverter.ToInt16(wav, 34));
        Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4)); Assert.Equal(wav.Length - 44, BitConverter.ToInt32(wav, 40));
        Assert.InRange(Pcm(wav).Length, 4410, 3 * 44100);
    }

    [Theory, MemberData(nameof(Names))]
    public void A_sound_is_mastered_to_its_loudness_under_a_minus_1_dBFS_ceiling(string name)
    {
        var target = Recordings.All.Single(r => r.Name == name).Lufs;
        var m = Measure.Of(Measure.Read(Bytes(name)));
        Assert.InRange(m.MomentaryMaxLufs, target - 0.5, target + 0.5);
        Assert.True(m.PeakDb <= -1, $"peak {m.PeakDb:F2} dBFS");
    }

    [Theory, MemberData(nameof(Names))]
    public void A_sound_starts_and_ends_at_zero_with_no_click(string name)
    {
        var pcm = Pcm(Bytes(name));
        Assert.Equal(0, pcm[0]); Assert.Equal(0, pcm[^1]);
        Assert.True(pcm.Take(44).All(s => Math.Abs((int)s) < 32767 / 2));
        Assert.True(pcm.TakeLast(44).All(s => Math.Abs((int)s) < 32767 / 10));
    }

    [Fact]
    public void The_loudness_targets_rank_a_heavy_gun_first_and_footsteps_last()
    {
        double L(string n) => Recordings.All.Single(r => r.Name == n).Lufs;
        Assert.All(Recordings.All, r => Assert.InRange(r.Lufs, -22, -12));
        Assert.True(L("shoot-4") > L("shoot-2") && L("wound") > L("whiff") && L("impact") > L("miss"));
        Assert.Equal(Recordings.All.Min(r => r.Lufs), L("move"));
    }

    [Fact]
    public void Every_recording_is_cut_by_a_known_recipe_from_an_https_source()
    {
        Assert.All(Recordings.All, r =>
        {
            Assert.StartsWith("https://", r.Url); Assert.StartsWith("https://", r.Page);
            var p = r.Clip.Split(':');
            Assert.Contains(p[0], new[] { "peak", "whole", "window", "lead" });
            Assert.All(p.Skip(1), v => Assert.True(double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out var s) && s >= 0));
        });
    }

    [Fact]
    public void A_cut_takes_the_loudest_sound_and_trims_it_to_its_length()
    {
        var x = new float[3 * 44100];
        for (var i = 0; i < 4410; i++) { x[22050 + i] = 0.2f; x[88200 + i] = 0.9f; }   // a quiet sound at 0.5 s, the loud one at 2 s
        var cut = Recordings.Cut(x, "peak:1.0");
        Assert.InRange(cut.Length, 4410, 44100);
        Assert.Equal(0.9f, cut.Max(), 3);
        Assert.Equal(22050, Recordings.Cut(x, "window:1.0:0.5").Length);
        Assert.Equal(44100 + 22050, Recordings.Cut(x, "lead:1.0:0.5").Length);
    }

    [Fact]
    public void The_shipped_sounds_and_credits_are_the_tools_output()
    {
        Assert.Equal(Recordings.All.Select(r => r.Name).Order(), Directory.GetFiles(Shipped, "*.wav").Select(Path.GetFileNameWithoutExtension).Order());
        var stamp = File.ReadAllText(Path.Combine(Source, Stamp.FileName));
        Assert.True(stamp == Stamp.Of(Source, Recordings.All.Select(r => (r.Name, Bytes(r.Name)))), "the shipped sounds are stale: run scripts/sounds");
        Assert.Equal(Credits.Of(Recordings.All), File.ReadAllText(Path.Combine(Shipped, Credits.FileName)));
    }
}
