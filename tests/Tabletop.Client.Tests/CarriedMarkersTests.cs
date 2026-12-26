using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

/// <summary>A marker a unit carries (spec 2026-12-25-scoring-design.md → Carried markers): who has it, in words, and where a dropped one may go.
/// viewer/tests/carriedMarkers.test.ts is the same.</summary>
public class CarriedMarkersTests
{
    static readonly Guid Objective = TableUx.Board.Table.Markers.Single(m => m.Kind == Content.MarkerKind.Objective).Id;
    static readonly Guid Squad = TableUx.Squad.Id;
    static readonly EventPayload[] Taken = [new ObjectiveControlSet(Objective, TableUx.T1), new ObjectiveCarried(Objective, Squad)];
    static Projection Carried(params EventPayload[] then) => TableUx.After([TableUx.Deploy, .. Taken, .. then]);
    static Names N(Projection p) => new(TableUx.Game, p);

    static MarkerPlacement Legal(Projection p)
    {
        var m = p.Models.Values.First(x => x.UnitId == Squad && x.Location is OnTable);
        return new(Objective, [new PlacedModel(new ModelBody(m.Slot.Base, m.Slot.Height), ((OnTable)m.Location).Placement)], 1);
    }

    [Fact]
    public void A_carrying_unit_says_so_over_it_on_its_card_in_the_roster_and_in_the_header()
    {
        var p = Carried(); var words = $"Carries {N(p).Marker(Objective)}";
        Assert.Equal(words, CarriedMarkers.Text(p, Squad));
        Assert.Contains(UnitMarkers.Of(p, _ => true).Single(u => u.UnitId == Squad).Icons, i => i == new MarkerIcon("objective", words, CarriedMarkers.Badge));
        Assert.Contains(UnitSheet.Of(p, N(p), Squad, RuleTexts.Empty, new Dictionary<Guid, int>()).Chips, c => c == new SheetChip(ChipKind.Carries, words));
        Assert.Contains($"carried by {N(p).Unit(Squad)}", ObjectiveView.HeaderTip(p, TableUx.Game, Objective, null));
        Assert.Contains(HeaderView.Objectives(p), o => o.MarkerId == Objective);
        Assert.Null(CarriedMarkers.Text(p, TableUx.Orcs.Id));
    }

    [Fact]
    public void A_dropped_marker_is_carried_no_more()
    {
        var p = Carried(new ObjectiveDropped(Objective, new Point3(10, 10, 0)));
        Assert.Null(CarriedMarkers.Text(p, Squad));
        Assert.Equal(new Point3(10, 10, 0), p.MarkersOnTable.Single(m => m.Id == Objective).Position);
    }

    [Fact]
    public void A_click_inside_the_area_answers_and_one_outside_does_not()
    {
        var legal = Legal(Carried()); var m = legal.Near[0]; var at = m.Placement.Position; var edge = m.Body.Base.A / 2;
        Assert.Equal(new MarkerPlaced(at with { X = at.X + edge + 0.9 }), CarriedMarkers.Placed(legal, at with { X = at.X + edge + 0.9 }));
        Assert.Null(CarriedMarkers.Placed(legal, at with { X = at.X + edge + 1.1 }));
        Assert.NotEmpty(CarriedMarkers.Area(legal).Segments);
    }

    [Fact]
    public void The_card_names_the_marker_and_the_log_says_what_happened()
    {
        var p = Carried(); var n = N(p); var marker = n.Marker(Objective);
        var ask = new Ask(Guid.CreateVersion7(), "drop_marker", "Place it within 1\" of Squad", [TableUx.T2], Legal(p), false, false, null, null);
        Assert.Equal(new CardHead("objective", $"Place {marker}", null, ask.Prompt), DecisionCard.Head(ask, p, n));
        Assert.Equal(AskMode.PlaceMarker, AskViewModel.ModeOf(ask.Legal));
        Assert.Equal($"{n.Unit(Squad)} picked up {marker}", LogText.RoundChange(new ObjectiveCarried(Objective, Squad), n));
        Assert.Equal($"{marker} was dropped", LogText.RoundChange(new ObjectiveDropped(Objective, default), n));
    }
}
