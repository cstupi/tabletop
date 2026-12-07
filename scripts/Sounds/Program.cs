using Tabletop.Sounds;

// Writes the table's sound effects: dotnet run --project scripts/Sounds -- [output directory].
// Each is cut from its recording (Recordings.All, downloaded and decoded once into Sources.Dir) and mastered to its loudness.
// A full run into the default directory also writes the stamp the tests check (Stamp) and the credits (Credits).
// `measure [directory]` prints each WAV's measures (Measure) instead.
const string Shipped = "client/content/sounds";
if (args is ["measure", ..])
{
    foreach (var path in Directory.GetFiles(args.Length > 1 ? args[1] : Shipped, "*.wav").Order())
        Console.WriteLine($"{Path.GetFileNameWithoutExtension(path),-14} {Measure.Of(Measure.Read(File.ReadAllBytes(path)))}");
    return;
}
var dir = args.Length > 0 ? args[0] : Shipped;
Directory.CreateDirectory(dir);
var written = new List<(string, byte[])>();
foreach (var r in Recordings.All)
{
    var bytes = Wav.Of(Mastering.Master(Recordings.Cut(await Sources.Load(r), r.Clip), r.Lufs));
    File.WriteAllBytes(Path.Combine(dir, $"{r.Name}.wav"), bytes);
    written.Add((r.Name, bytes));
    Console.WriteLine($"{r.Name,-14} {bytes.Length / 1024,4} KiB");
}
if (Path.GetFullPath(dir) == Path.GetFullPath(Shipped))
{
    File.WriteAllText(Path.Combine("scripts/Sounds", Stamp.FileName), Stamp.Of("scripts/Sounds", written));
    File.WriteAllText(Path.Combine(Shipped, Credits.FileName), Credits.Of(Recordings.All));
}
