using Tabletop.Client.Core; using Tabletop.Content; using Tabletop.Geometry; using Tabletop.Protocol;
namespace Tabletop.Client.Tests;

public class UnitMarkersTests
{
    static readonly Guid Frame = Guid.CreateVersion7();
    static readonly Guid A = TableUx.ModelOf(TableUx.Squad), B = TableUx.ModelOf(TableUx.Squad, 1);
    static EventPayload Shoot => new SequenceStarted(Frame, "s", new SequenceContext(TableUx.Squad.Id, [], [], "Hold"));
    static GameEvent Step(long seq, params StateChange[] changes) => new(seq, TableUx.P1, new StepCompleted(Frame, "s", null, [], changes), null);

    [Fact]
    public void Icons_sit_over_the_centroid_above_the_tallest_model()
    {
        var p = TableUx.After(TableUx.Deploy, new ActionRecorded(TableUx.Squad.Id, "Advance"), new ConditionSet(new Subject(SubjectKind.Model, A), "shaken", true), new WoundsSet(B, 1));
        var m = UnitMarkers.Of(p, Icons).Single();                 // Orcs carry nothing; Reserve is off the table
        Assert.Equal((TableUx.Squad.Id, new Point3(12, 10, 1.5)), (m.UnitId, m.Anchor));
        Assert.Equal(new MarkerIcon[] { Activated, new("shaken", "Shaken") }, m.Icons);                // wounds are per model (ModelMarks)
        Assert.Empty(UnitMarkers.Of(TableUx.After(TableUx.Deploy, new WoundsSet(B, 1)), Icons));
    }

    [Fact]
    public void The_terrain_a_unit_stands_in_shows_after_activated_only_while_it_is_in_focus()
    {
        var p = TableUx.After(TableUx.Deploy, new ActionRecorded(TableUx.Squad.Id, "Hold"));
        var standing = new Dictionary<Guid, IReadOnlyList<string>> { [TableUx.Squad.Id] = ["cover", "difficult"] };
        var focused = UnitMarkers.Of(p, Icons, [TableUx.Squad.Id], standing).Single().Icons;
        Assert.Equal(["activated", "cover", "difficult"], focused.Select(i => i.Key));
        Assert.Equal([TerrainEffects.Of(TerrainDeclarations.Cover).Colour, TerrainEffects.Of(TerrainDeclarations.Difficult).Colour], focused.Skip(1).Select(i => i.Tint!.Value));
        Assert.Equal(UiThemes.SciFi.Success, focused[0].Tint);                                  // activated: a badge in the green of the activated band
        Assert.Equal(new MarkerIcon[] { Activated }, UnitMarkers.Of(p, Icons, standing: standing).Single().Icons);   // not in focus: the table stays quiet
        Assert.Empty(UnitMarkers.Of(TableUx.After(TableUx.Deploy), Icons, standing: standing));
        var worded = UnitMarkers.Of(TableUx.After(TableUx.Deploy), Icons, [TableUx.Squad.Id],
            new Dictionary<Guid, IReadOnlyList<string>> { [TableUx.Squad.Id] = ["dangerous"] }, new Dictionary<string, string> { ["dangerous"] = "Hazard" });
        Assert.Equal("Hazard", worded.Single().Icons.Single().Text);   // the server's word for the declaration
    }

    [Fact]
    public void A_hovered_units_row_stands_beside_its_name_as_tall_as_its_text()
    {
        var name = new UnitMarkers.NameLine(Right: 400, Middle: 300, Height: 40);
        var (x, y, k) = UnitMarkers.BesideName(name, rowHeight: 34, gap: 8);
        Assert.Equal(1f, k, 3);                                  // 34 px of row fills 85% of a 40 px line
        Assert.Equal((408f, 283f), (x, y));                      // a gap right of the name, centred on its line
        Assert.Equal(2f, UnitMarkers.BesideName(name with { Height = 80 }, 34, 8).Scale, 3);   // a larger label, larger icons
        Assert.Equal(1f, UnitMarkers.ScaleTo(40, 0));            // an unmeasured row stays as it is
    }

    [Fact]
    public void A_terrain_icon_is_filled_with_its_effects_colour_the_one_its_volumes_are_tinted()
    {
        foreach (var e in TerrainEffects.All) Assert.Equal(e.Colour, UnitMarkers.Terrain(e.Name)!.Tint);
    }

    static bool Icons(string condition) => condition is "shaken" or "fatigued";
    [Fact]
    public void An_activated_unit_that_did_not_move_wears_the_hold_bars_where_the_rule_set_marks_moves()
    {
        const string Mark = "activated and moved this round";
        var held = TableUx.After(TableUx.Deploy, new ActionRecorded(TableUx.Squad.Id, "Hold"));
        var stood = new MarkerIcon("hold", "Didn't move", UiThemes.SciFi.Success);
        Assert.Equal(new[] { stood }, UnitMarkers.Of(held, Icons, movedMark: Mark).Single().Icons);                 // 3.6: activated, didn't move
        var moved = TableUx.After(TableUx.Deploy, new ActionRecorded(TableUx.Squad.Id, "Advance"), new ConditionSet(new Subject(SubjectKind.Unit, TableUx.Squad.Id), Mark, true));
        Assert.Equal(new[] { Activated }, UnitMarkers.Of(moved, Icons, movedMark: Mark).Single().Icons);           // moved inside its activation: the check
        Assert.Equal(new[] { Activated }, UnitMarkers.Of(held, Icons).Single().Icons);                              // 3.5.1 writes no mark: the check, never the bars
        Assert.Empty(UnitMarkers.Of(TableUx.After(TableUx.Deploy), Icons, movedMark: Mark));                        // not activated: nothing
    }

    static readonly MarkerIcon Activated = new("activated", "Activated", UiThemes.SciFi.Success);
    static readonly MarkerIcon Fatigued = new("fatigued", "Fatigued", Rgba.Hex("#BBBBBB"));

    [Fact]
    public void A_fatigued_unit_wears_a_grey_badge_over_it_in_focus_or_not_and_other_conditions_stay_plain()
    {
        var unit = new Subject(SubjectKind.Unit, TableUx.Squad.Id);
        var p = TableUx.After(TableUx.Deploy, new ConditionSet(unit, "fatigued", true), new ConditionSet(unit, "shaken", true));
        Assert.Equal(new MarkerIcon[] { Fatigued, new("shaken", "Shaken") }, UnitMarkers.Of(p, Icons).Single().Icons);
        Assert.Equal(new MarkerIcon[] { Fatigued, new("shaken", "Shaken") }, UnitMarkers.Of(p, Icons, [TableUx.Squad.Id]).Single().Icons);
        Assert.DoesNotContain(UnitMarkers.ConditionBadges["fatigued"], TerrainEffects.All.Select(e => e.Colour));   // tells apart from every terrain badge
    }

    [Fact]
    public void Bookkeeping_conditions_never_show_and_a_word_chip_shows_only_over_the_unit_in_focus()
    {
        var unit = new Subject(SubjectKind.Unit, TableUx.Squad.Id);
        var p = TableUx.After(TableUx.Deploy, new ConditionSet(unit, "moved this round", true), new ConditionSet(unit, "moved", true), new ConditionSet(unit, "pinned", true), new ConditionSet(unit, "fatigued", true));
        Assert.Equal(new MarkerIcon[] { Fatigued }, UnitMarkers.Of(p, Icons).Single().Icons);
        var focused = UnitMarkers.Of(p, Icons, [TableUx.Squad.Id]).Single();
        Assert.True(focused.Focus);
        Assert.Equal(new MarkerIcon[] { Fatigued, new("pinned", "Pinned") }, focused.Icons);
        Assert.Empty(UnitMarkers.Of(TableUx.After(TableUx.Deploy, new ConditionSet(unit, "moved this round", true)), Icons));
    }

    [Fact]
    public void Overlapping_rows_keep_the_focused_then_the_nearest()
    {
        Guid a = Guid.NewGuid(), b = Guid.NewGuid(), c = Guid.NewGuid(), d = Guid.NewGuid();
        var shown = MarkerDeclutter.Shown([
            new PlacedMarker(a, new HudRect(0, 0, 40, 16), 10, false),
            new PlacedMarker(b, new HudRect(20, 8, 40, 16), 5, false),     // nearer than a, over it
            new PlacedMarker(c, new HudRect(30, 0, 40, 16), 20, true),     // farthest, but focused: drawn, and b over it goes
            new PlacedMarker(d, new HudRect(100, 0, 40, 16), 30, false)]); // clear of every other
        Assert.Equal(new[] { c, d }.ToHashSet(), shown.ToHashSet());
    }

    [Fact]
    public void A_step_floats_models_removed_and_conditions_set_per_unit_and_leaves_wounds_to_the_wound_numbers()
    {
        var a = TableUx.Applier(TableUx.Deploy, Shoot); var f = new FloatingResults();
        GameEvent[] first = [Step(3, new WoundsSet(A, 1), new WoundsSet(B, 1), new ModelsMoved([new(B, new OnTable(new Placement(new Point3(12, 10, 0), new Yaw(0))), new OnShelf())]),
            new ConditionSet(new Subject(SubjectKind.Unit, TableUx.Squad.Id), "shaken", true), new ConditionSet(new Subject(SubjectKind.Unit, TableUx.Squad.Id), "moved this round", true))];
        a.ApplyAll(first);
        Assert.Equal(new[] { "-1 model", "Shaken" }, f.OnBatch(first, a.Projection, catchingUp: false)[3].Select(r => r.Text));
        GameEvent[] second = [Step(4, new WoundsSet(A, 2))]; a.ApplyAll(second);
        Assert.Empty(f.OnBatch(second, a.Projection, catchingUp: false));
    }

    /// <summary>Review Focus 3: the join's catch-up arrives in several pages, all silent until Session stops catching up.</summary>
    [Fact]
    public void The_catch_up_batch_after_a_board_floats_nothing()
    {
        var f = new FloatingResults();
        var a = TableUx.Applier(); var shaken = new ConditionSet(new Subject(SubjectKind.Unit, TableUx.Squad.Id), "shaken", true);
        var history = TableUx.Events(TableUx.Deploy, Shoot, new StepCompleted(Frame, "s", null, [], [shaken]));
        GameEvent[] page1 = [.. history.Take(2)], page2 = [history[2]];
        a.ApplyAll(page1); Assert.Empty(f.OnBatch(page1, a.Projection, catchingUp: true));
        a.ApplyAll(page2); Assert.Empty(f.OnBatch(page2, a.Projection, catchingUp: true));
        GameEvent[] next = [Step(4, shaken)]; a.ApplyAll(next);
        Assert.Equal("Shaken", f.OnBatch(next, a.Projection, catchingUp: false)[4].Single().Text);
    }
}
