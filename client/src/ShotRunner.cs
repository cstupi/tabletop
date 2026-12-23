using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Screens;
using Tabletop.Client.Table;
using Tabletop.Geometry;

namespace Tabletop;

/// <summary>
/// A development build's screenshot run (spec 2026-12-16-client-shot-script-design.md): with <c>TABLETOP_SHOTS</c> naming a script, signs in as
/// the script's dev account in memory, opens its game, runs each step until its condition holds, saves the pictures to <c>TABLETOP_SHOTS_OUT</c>
/// (default <c>shots/</c> beside the script) and quits: 0 when every step ran, 1 at the first that failed or a script that does not parse. A
/// release build never reads it.
/// </summary>
public partial class ShotRunner : Node
{
    public static string? ScriptPath => BuildInfo.Current.IsRelease ? null : System.Environment.GetEnvironmentVariable("TABLETOP_SHOTS") is { Length: > 0 } s ? Path.GetFullPath(s) : null;
    static string OutDir => System.Environment.GetEnvironmentVariable("TABLETOP_SHOTS_OUT") is { Length: > 0 } o ? Path.GetFullPath(o) : Path.Combine(Path.GetDirectoryName(ScriptPath!)!, "shots");

    const double StepSeconds = 10, GameSeconds = 180, Settle = 2, DragSeconds = 1;

    /// <summary>The login the run signs in with; Main's, held in memory.</summary>
    public SessionStore Store { get; set; } = null!;

    readonly Queue<ScriptStep> _steps = new();
    ScriptStep? _step; double _clock, _deadline, _settleUntil, _waitUntil; int _frames, _shots;
    Task? _work; TableDriver? _driver; GameScreen? _screen; Guid? _hovered; Guid _unit; Vector2 _at;
    (Vector2 From, Vector2 To, double Start) _carry; Vector2? _held;   // a drag's way, and where the pointer holds its unit until the drop

    Session Session => Main.Instance.Session;

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        ParsedScript script;
        try { script = ShotScript.Parse(File.ReadAllText(ScriptPath!)); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { Fail(null, $"cannot read {ScriptPath}: {e.Message}"); return; }
        if (!script.Ok) { foreach (var e in script.Errors) GD.PrintErr($"shots: {e}"); Quit(1); return; }
        foreach (var s in script.Steps) _steps.Enqueue(s);
        Directory.CreateDirectory(OutDir);
        GD.Print($"shots: {script.Steps.Count} steps, pictures to {OutDir}");
    }

    public override void _Process(double delta)
    {
        _clock += delta; _frames++;
        if (_step is null) { Next(); return; }
        if (_clock > _deadline) { Fail(_step, _step is GameStep ? "the game did not open" : "it did not happen in time"); return; }
        if (_work is { IsFaulted: true } w) { Fail(_step, w.Exception!.GetBaseException().Message); return; }
        if (Done(_step)) { _step = null; _work = null; }
    }

    void Next()
    {
        if (!_steps.TryDequeue(out var step)) { GD.Print($"shots: done, {_shots} pictures in {OutDir}"); Quit(0); return; }
        _step = step; _deadline = _clock + (step is GameStep or AccountStep ? GameSeconds : StepSeconds); _frames = 0; _settleUntil = 0;
        GD.Print($"shots: line {step.Line}: {step.GetType().Name.Replace("Step", "").ToLowerInvariant()}");
        if (!Start(step)) _step = null;   // Fail has already quit
    }

    /// <summary>Begins a step; false when it failed at once.</summary>
    bool Start(ScriptStep step)
    {
        switch (step)
        {
            case AccountStep a: _work = SignIn(a.Name); return true;
            case GameStep g: _work = Open(g.Id); return true;
            case WindowStep w: GetWindow().Mode = Window.ModeEnum.Windowed; GetWindow().Size = new Vector2I(w.Width, w.Height); return true;
            case FocusUnitStep f: return Unit(step, f.Unit) && CentreOn(CameraFocus.Centroid(Session.Projection!, _unit));
            case FocusPointStep p: return CentreOn(new Point3(p.X, p.Y, 0));
            case ZoomStep z: _screen!.Table.Camera.Distance = (float)z.Inches; return true;
            case HoverStep h: return Unit(step, h.Unit);
            case ClickStep c:
                if (!Unit(step, c.Unit)) return false;
                if (_driver!.Click(_unit) is null) return Fail(step, $"\"{c.Unit}\" is not on screen");
                return true;
            case KeyStep k:
                var key = OS.FindKeycodeFromString(k.Key);
                if (key == Key.None) return Fail(step, $"no key `{k.Key}`");
                TableDriver.Key(key); return true;
            case PlaceStep p:
                if (_screen!.Input.PlacementPoint is not { } place) return Fail(step, "nothing to place: pick a unit first");
                place(new Point3(p.X, p.Y, 0)); return true;
            case DragStep d:
                if (_held is not null) return Fail(step, "a unit is already held: `drop` it first");
                if (!Unit(step, d.Unit)) return false;
                if (_driver!.At(_unit) is not { } from || _driver.Over(_unit, (float)d.X, (float)d.Y) is not { } to) return Fail(step, $"\"{d.Unit}\" or the point is not on screen");
                TableDriver.Motion(from); TableDriver.Button(from, true); _held = from; _carry = (from, to, _clock); return true;
            case DropStep:
                if (_held is not { } at) return Fail(step, "nothing is held");
                TableDriver.Button(at, false); _held = null; return true;
            case WaitStep w: _waitUntil = _clock + w.Seconds; _deadline = _waitUntil + StepSeconds; return true;
            case ShotStep s: return s.Around is null || Unit(step, s.Around);
            default: return true;
        }
    }

    /// <summary>Whether a started step's condition holds this frame.</summary>
    bool Done(ScriptStep step)
    {
        switch (step)
        {
            case AccountStep: return _work!.IsCompletedSuccessfully;
            case GameStep:
                if (!_work!.IsCompletedSuccessfully) return false;
                _screen ??= GetTree().Root.FindChildren("*", "", true, false).OfType<GameScreen>().FirstOrDefault();
                if (_screen is null || !IsInstanceValid(_screen) || Session.Projection is null) return false;
                if (_driver is null) { _driver = new TableDriver(_screen); _screen.Input.HoveredUnitChanged += u => _hovered = u; }
                if (!_driver.Ready) return false;
                if (_settleUntil == 0) _settleUntil = _clock + Settle;   // the facts and the first frames after the meshes
                return _clock >= _settleUntil;
            case HoverStep:
                if (_hovered == _unit && _frames > 2) return true;
                if (_driver!.At(_unit) is { } at) TableDriver.Motion(at + new Vector2(_frames % 2, 0));   // a hand is never quite still
                return false;
            case PlaceStep: return _screen!.Input.Proposing.Count > 0 && _frames > 2;
            case DragStep:
                var gone = Math.Clamp((_clock - _carry.Start) / DragSeconds, 0, 1);
                TableDriver.Motion(_carry.From.Lerp(_carry.To, (float)gone), true); _held = _carry.To;
                return gone >= 1 && _screen!.Input.Holding && _frames > 2;
            case DropStep: return !_screen!.Input.Holding && _frames >= 2;
            case WaitStep: return _clock >= _waitUntil;
            case ShotStep s: return _frames >= 2 && Save(s);
            default: return _frames >= 2;
        }
    }

    async Task SignIn(string name)
    {
        var response = await Session.Management.DevSession(name);
        Store.Write(response.SessionJwt);
        if (!await Session.TryResumeAsync()) throw new InvalidOperationException($"the dev session for {name} did not sign in");
    }

    async Task Open(Guid game)
    {
        try { await Session.Management.JoinGame(game); } catch (Exception e) { GD.Print($"shots: join: {e.Message}"); }   // already in it
        await Session.ConnectAsync(game);
    }

    bool Unit(ScriptStep step, string name)
    {
        var (unit, error) = ShotScript.FindUnit(Session.Projection!, Session.Game!, name);
        if (unit is null) return Fail(step, error!);
        _unit = unit.Value; return true;
    }

    bool CentreOn(Point3? point)
    {
        if (point is not { } p) return Fail(_step, "the unit has no models on the table");
        _screen!.Table.Camera.Centre(WorldFrame.ToGodot(p));
        return true;
    }

    bool Save(ShotStep s)
    {
        var image = GetViewport().GetTexture().GetImage();
        var file = Path.Combine(OutDir, $"{s.Name}.png");
        if (image.SavePng(file) != Error.Ok) return Fail(s, $"cannot write {file}");
        _shots++;
        if (s.Around is not null)
        {
            if (_driver!.CentreOnScreen(_unit) is not { } at) return Fail(s, $"\"{s.Around}\" is not on screen");
            var scale = image.GetWidth() / GetViewport().GetVisibleRect().Size.X;   // the window's points to the picture's pixels
            var w = Math.Min((int)(s.Width * scale), image.GetWidth()); var h = Math.Min((int)(s.Height * scale), image.GetHeight());
            var x = Math.Clamp((int)(at.X * scale) - w / 2, 0, image.GetWidth() - w); var y = Math.Clamp((int)(at.Y * scale) - h / 2, 0, image.GetHeight() - h);
            var crop = Path.Combine(OutDir, $"{s.Name}.crop.png");
            if (image.GetRegion(new Rect2I(x, y, w, h)).SavePng(crop) != Error.Ok) return Fail(s, $"cannot write {crop}");
            _shots++;
        }
        GD.Print($"shots: saved {s.Name}");
        return true;
    }

    bool Fail(ScriptStep? step, string why)
    {
        GD.PrintErr(step is null ? $"shots: {why}" : $"shots: line {step.Line}: {why}");
        Quit(1);
        return false;
    }

    void Quit(int code) { SetProcess(false); GetTree().Quit(code); }
}
