using System.Diagnostics;
using System.IO.Compression;

namespace Tabletop.Sounds;

/// <summary>Each recording downloaded once into <see cref="Dir"/> (git-ignored) and decoded there to 44.1 kHz mono float samples by
/// ffmpeg: the one on PATH, else ffmpeg in an Alpine container.</summary>
public static class Sources
{
    public const string Dir = "scripts/Sounds/sources";
    static readonly HttpClient Http = new() { Timeout = TimeSpan.FromMinutes(2) };

    public static async Task<float[]> Load(Recording r)
    {
        Directory.CreateDirectory(Dir);
        var raw = Path.Combine(Dir, r.Name + ".f32");
        if (!File.Exists(raw)) await Decode(await Download(r), raw);
        var b = await File.ReadAllBytesAsync(raw); var x = new float[b.Length / 4];
        Buffer.BlockCopy(b, 0, x, 0, x.Length * 4);
        return x;
    }

    static async Task<string> Download(Recording r)
    {
        var file = Path.Combine(Dir, Path.GetFileName(new Uri(r.Url).LocalPath));
        if (!File.Exists(file)) await File.WriteAllBytesAsync(file, await Http.GetByteArrayAsync(r.Url));
        if (r.Member is null) return file;
        var out_ = Path.Combine(Dir, r.Name + Path.GetExtension(r.Member));
        using var zip = ZipFile.OpenRead(file);
        (zip.GetEntry(r.Member) ?? throw new FileNotFoundException($"{r.Member} not in {r.Url}")).ExtractToFile(out_, true);
        return out_;
    }

    static async Task Decode(string input, string output)
    {
        string[] args = ["-nostdin", "-v", "error", "-y", "-i", "IN", "-ac", "1", "-ar", "44100", "-f", "f32le", "OUT"];
        var onPath = (Environment.GetEnvironmentVariable("PATH") ?? "").Split(Path.PathSeparator).Any(d => File.Exists(Path.Combine(d, "ffmpeg")));
        var dir = Path.GetFullPath(Dir);
        var psi = onPath
            ? new ProcessStartInfo("ffmpeg", args.Select(a => a == "IN" ? input : a == "OUT" ? output : a))
            : new ProcessStartInfo("docker", ["run", "--rm", "-v", $"{dir}:/w", "alpine:3.22", "sh", "-c",
                "apk add -q ffmpeg >/dev/null && ffmpeg " + string.Join(' ', args.Select(a => a == "IN" ? $"'/w/{Path.GetFileName(input)}'" : a == "OUT" ? $"'/w/{Path.GetFileName(output)}'" : a))]);
        using var p = Process.Start(psi)!;
        await p.WaitForExitAsync();
        if (p.ExitCode != 0 || !File.Exists(output)) throw new InvalidOperationException($"could not decode {input}: install ffmpeg or start Docker");
    }
}
