using Tabletop.Client.Core;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Client.Tests;

public class PresencePlacementsTests
{
    static readonly Guid A = Guid.NewGuid(), B = Guid.NewGuid(), C = Guid.NewGuid();
    static Placement At(double x, double y, double yaw = 0) => new(new Point3(x, y, 0), new Yaw(yaw));
    static readonly IReadOnlyDictionary<Guid, Placement> None = new Dictionary<Guid, Placement>();

    [Fact]
    public void Models_in_hand_are_held_unless_proposed()
    {
        var hand = new Dictionary<Guid, Placement> { [A] = At(1, 1), [B] = At(2, 2) };
        var list = PresencePlacements.Of(hand, new HashSet<Guid> { B }, None, _ => null);
        Assert.Equal([new PresencePlacement(A, At(1, 1).Position, new Yaw(0), PlacementKind.Held), new PresencePlacement(B, At(2, 2).Position, new Yaw(0), PlacementKind.Proposed)], list);
    }

    [Fact]
    public void A_dropped_ghost_stays_in_presence_until_committed()
    {
        var ghosts = new Dictionary<Guid, Placement> { [A] = At(5, 6, 90) };
        var list = PresencePlacements.Of(None, new HashSet<Guid> { A }, ghosts, _ => At(1, 1));
        Assert.Equal([new PresencePlacement(A, new Point3(5, 6, 0), new Yaw(90), PlacementKind.Proposed)], list);
    }

    [Fact]
    public void A_ghost_still_where_the_model_stands_is_not_sent()
    {
        var ghosts = new Dictionary<Guid, Placement> { [A] = At(1, 1), [B] = At(1, 1, 45) };
        var list = PresencePlacements.Of(None, new HashSet<Guid> { A, B }, ghosts, _ => At(1, 1));
        Assert.Equal([B], list.Select(p => p.PieceId));   // B only turned
    }

    [Fact]
    public void Single_precision_noise_and_a_full_turn_still_stand()
    {
        var ghosts = new Dictionary<Guid, Placement> { [A] = At((float)35.123, (float)-12.987, 359.999) };
        Assert.Empty(PresencePlacements.Of(None, new HashSet<Guid> { A }, ghosts, _ => At(35.123, -12.987, 0)));
    }

    [Fact]
    public void A_deployment_ghost_of_a_model_off_the_table_is_sent()
    {
        var ghosts = new Dictionary<Guid, Placement> { [A] = At(10, 10) };
        Assert.Single(PresencePlacements.Of(None, new HashSet<Guid> { A }, ghosts, _ => null));
    }

    [Fact]
    public void A_model_in_hand_is_sent_once_and_models_not_proposed_are_not_ghosts()
    {
        var hand = new Dictionary<Guid, Placement> { [A] = At(3, 3) };
        var ghosts = new Dictionary<Guid, Placement> { [A] = At(9, 9), [C] = At(4, 4) };
        var list = PresencePlacements.Of(hand, new HashSet<Guid> { A }, ghosts, _ => null);
        Assert.Equal([new PresencePlacement(A, At(3, 3).Position, new Yaw(0), PlacementKind.Proposed)], list);
    }

    [Fact]
    public void At_most_the_servers_cap_is_sent()
    {
        var ids = Enumerable.Range(0, 80).Select(_ => Guid.NewGuid()).ToList();
        var ghosts = ids.ToDictionary(id => id, _ => At(7, 7));
        Assert.Equal(PresencePlacements.Max, PresencePlacements.Of(None, ids.ToHashSet(), ghosts, _ => null).Count);
    }
}
