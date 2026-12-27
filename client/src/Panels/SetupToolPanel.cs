using Godot;
using Tabletop.Client.Core;
using Tabletop.Client.Hud;
using Tabletop.Client.Screens;
using Tabletop.Client.Theming;

namespace Tabletop.Client.Panels;

/// <summary>The open tool's panel beside the rail (spec 2026-11-21-setup-screen-layout-design.md → Tool panel): its heading (icon, title with its
/// count, the tool's one action) over its controls, which scroll; Terrain's list takes the panel's height, and the tool scrolls only when the
/// panel is lower than its least height.</summary>
public partial class SetupToolPanel : PanelContainer
{
    readonly GameScreen _screen = null!;
    /// <summary>The height a panel needs, at text size 100 %, for the Terrain tool to fill it without scrolling.</summary>
    const int FillsFrom = 560;
    VBoxContainer _column = null!; ScrollContainer? _scroll; Label _title = null!; TextureRect _icon = null!; HBoxContainer _head = null!;
    Session _s = null!; Action? _onBoard;
    public SetupTool? Tool { get; private set; }
    public SetupToolBody? Body { get; private set; }

    public SetupToolPanel() { }
    public SetupToolPanel(GameScreen screen) => _screen = screen;

    public override void _Ready()
    {
        _s = Main.Instance.Session;
        AddThemeStyleboxOverride("panel", ThemeBuilder.Nine(Ui.Current.Materials.Panel, Space.S, Space.S));   // compact over the table: two team columns fit
        _column = new VBoxContainer(); _column.AddThemeConstantOverride("separation", Space.M); AddChild(_column);
        _head = new HBoxContainer(); _head.AddThemeConstantOverride("separation", Space.S); _column.AddChild(_head);
        _head.AddChild(_icon = HudBits.Icon("terrain", Ui.Accent, 20));
        _head.AddChild(_title = new Label { ThemeTypeVariation = Variation.Accent, SizeFlagsHorizontal = SizeFlags.ExpandFill, ClipText = true,
            TextOverrunBehavior = TextServer.OverrunBehavior.TrimEllipsis, VerticalAlignment = VerticalAlignment.Center });
        _onBoard = ShowTitle; _s.BoardChanged += _onBoard; _s.GameChanged += _onBoard;
    }

    public override void _ExitTree() { if (_s is not null && _onBoard is not null) { _s.BoardChanged -= _onBoard; _s.GameChanged -= _onBoard; } }

    /// <summary>Shows the tool's controls, freeing the last tool's; null hides the panel.</summary>
    public void Open(SetupTool? tool)
    {
        Visible = tool is not null;
        if (tool == Tool && Body is not null && IsInstanceValid(Body)) return;
        Tool = tool;
        if (Body is not null && IsInstanceValid(Body)) { var old = Body.GetParent(); old.GetParent()?.RemoveChild(old); old.QueueFree(); }
        foreach (var c in _head.GetChildren().Skip(2)) { _head.RemoveChild(c); c.QueueFree(); }
        Body = null;
        if (tool is not { } t) return;
        Body = SetupToolBody.Of(t, _screen);
        _head.AddChild(Body.Heading);
        _scroll = new ScrollContainer { SizeFlagsVertical = SizeFlags.ExpandFill, HorizontalScrollMode = ScrollContainer.ScrollMode.Disabled,
            VerticalScrollMode = ScrollContainer.ScrollMode.Reserve };
        _scroll.AddChild(Body); _column.AddChild(_scroll);
        _icon.Texture = Ui.Icon(SetupTools.Icon(t));
        ShowTitle();
    }

    /// <summary>A tool that fills the panel scrolls only in a slot too low for it. The slot's height decides, never the content's, which the bar's
    /// room would change again.</summary>
    public void FitTo(float height)
    {
        if (Body is not { } body || !IsInstanceValid(body)) return;
        var fits = body.Fills && height >= FillsFrom * _s.Settings.TextSize / 100f;
        _scroll!.VerticalScrollMode = fits ? ScrollContainer.ScrollMode.Disabled : ScrollContainer.ScrollMode.Reserve;
    }

    void ShowTitle()
    {
        if (Tool is not { } t || !IsInstanceValid(_title)) return;
        var title = SetupTools.Title(t, _s.Draft, _s.Game); var cut = title.IndexOfAny("0123456789·".ToCharArray());
        _title.Text = cut < 0 ? title.ToUpperInvariant() : title[..cut].ToUpperInvariant() + title[cut..];
        _title.TooltipText = title;
    }
}
