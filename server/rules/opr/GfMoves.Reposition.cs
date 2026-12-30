using Tabletop.Engine.Effects;
using Tabletop.Engine.Interpreter;
using Tabletop.Engine.Properties;
using Tabletop.Engine.Rules;
using Tabletop.Geometry;
using Tabletop.Protocol;

namespace Tabletop.Rules.Opr;

public static partial class GfMoves
{
    public static Sequence Reposition() => new(GfNames.RepositionSeq, [new RepositionStep()]);

    /// <summary>
    /// A move a rule offered at a point (army-rule hooks spec). The context names the unit and, as its Action, the rule — which is how usage_count counts
    /// this use. The row is re-read from the live set with every condition but at_point and usage_count judged, since this frame's own start is now a use.
    /// Phases: ask (answered Passed ends the step and consumes nothing), apply and consume a grant (Repeat), then the dangerous terrain test (Push).
    /// The dice are checked before the row is re-read: the apply spent a granted instance, so nothing is offered on the repeat.
    /// </summary>
    public sealed class RepositionStep : IStep
    {
        public string Name => "reposition";
        public StepOutcome Run(StepContext ctx)
        {
            var unit = ctx.Frame.Context.ActorUnitId!.Value; var entry = ctx.Frame.Context.Action!;
            if (ctx.Frame.Value("dangerous_dice") > 0) return ctx.History.Children.Count == 0 ? new Push(DangerousSeq(ctx.State), new SequenceContext(unit, [], [], entry)) : new Complete([]);
            if (MayNotBeMoved(ctx.State, ctx.Properties, unit)) return new Finish([]);
            var live = Lone(ctx, unit, ActionOf(ctx.Frame));
            if (Offered(live, entry) is not var (source, row)) return new Finish([]);
            if (row.Kind == EffectKind.Place) return Place(ctx, unit, entry, live, source, row);
            if (row.AmountDice is not null && ctx.Frame.Value("distance_tenths") == 0) return RollDistance(ctx, entry, source, row);
            // "move all models with this rule in it by up to D3"": a rolled move takes the holding models (the whole unit when the rule is granted).
            var allowance = row.AmountDice is null ? row.EffectiveAmount(null) : Distance(ctx.Frame, entry, row);
            var movers = row.AmountDice is null ? Lookup.AliveModels(ctx.State, unit) : Holders(ctx, unit, entry);
            if (ctx.History.LastClosed("move") is not { } closed)
            {
                var rules = TerrainFor(ctx, unit, live, movers);
                var (impassable, difficult, steep) = RegionVolumes(ctx.State, rules);
                var (dangerous, unstable, unstableOver) = RegionDangers(ctx.State, rules, null);
                return new OpenAsks([ctx.Ask("move", $"{entry}: {Rolled(ctx.Frame, entry, row)}move up to {allowance:0.#}\"", ctx.ActorTeam!.Value,
                    new MoveRegion(movers, allowance, impassable, difficult, rules.DifficultCap, Separation: rules.Aircraft || MayEndClose(ctx, unit, allowance) ? null : GfNames.Separation, PassesModels: rules.PassesModels, IgnoresTerrain: rules.IgnoresAllTerrain, SteepVolumeIds: steep,
                        DangerousVolumeIds: dangerous, UnstableVolumeIds: unstable, UnstableOver: unstableOver, KeepAway: KeptBy(ctx, unit, entry), Standing: GfStanding.ForMove(ctx.State, ctx.Properties, unit), Climb: ClimbFor(rules)), allowPass: true, rule: entry)]);   // the cap ApplyMove holds the move to
            }
            var applied = ApplyMove(ctx, unit, live, allowance, [.. GfAnswers.Moves(ctx.State, closed).Where(m => row.AmountDice is null || movers.Contains(m.ModelId))], null,
                region: closed.Ask.Legal as MoveRegion);
            var (changes, dice, tested) = (applied.Changes, applied.DangerousDice, applied.Tested);
            if (changes.Count == 0) return new Complete([]);                  // declined, or every landing refused: the grant waits for the next point
            changes.AddRange(ChildConditions(row, changes));
            changes.AddRange(MarkClose(ctx.State, unit, closed.Ask.Legal as MoveRegion, changes));
            live.Read(source);
            var (spent, held) = ConsumeKeepingFlying(live);
            changes.AddRange(spent);
            held["dangerous_dice"] = dice;
            MarkTested(ctx.State, unit, held, tested);
            return new Complete(changes, held, Repeat: dice > 0);
        }

        /// <summary>Phase 0: roll the distance when the row has dice (p.4's D3: a D6 halved, rounded up), recorded in tenths on the frame; then ask; then apply.
        /// A declined offer or a landing refused everywhere consumes nothing: a grant is spent only by the placement it makes (the dice are rolled once chosen, never at the offer).</summary>
        static StepOutcome Place(StepContext ctx, Guid unit, string entry, LiveSet live, LiveProperty source, Effect row)
        {
            if (row.AmountDice is not null && ctx.Frame.Value("distance_tenths") == 0) return RollDistance(ctx, entry, source, row);
            var distance = row.AmountDice is null ? row.EffectiveAmount(null) : Distance(ctx.Frame, entry, row);
            var models = Holders(ctx, unit, entry);
            if (ctx.History.LastClosed("move") is not { } placed)
                return new OpenAsks([ctx.Ask("move", $"{entry}: {Rolled(ctx.Frame, entry, row)}place anywhere fully within {distance:0.#}\"", ctx.ActorTeam!.Value,
                    PlacementRegion(models, distance, IsAircraft(ctx, unit), charging: ActionOf(ctx.Frame) == GfNames.Charge || MayEndClose(ctx, unit, distance)) with { KeepAway = KeptBy(ctx, unit, entry) }, allowPass: true, rule: entry)]);
            var changes = ApplyPlacement(ctx, unit, distance, models, GfAnswers.Moves(ctx.State, placed)).ToList();
            if (changes.Count == 0) return new Complete([]);
            changes.AddRange(MarkActivationMove(ctx, unit, changes.OfType<ModelsMoved>().SelectMany(m => m.Moves).ToList()));
            changes.AddRange(ChildConditions(row, changes));
            changes.AddRange(MarkClose(ctx.State, unit, placed.Ask.Legal as MoveRegion, changes));
            live.Read(source);
            changes.AddRange(ctx.Consume(live));
            return new Complete(changes);
        }

        /// <summary>A taken move or place row's set_condition children, each set on every model the answer relocated (AoF Ethereal: "If you do, this model …").</summary>
        static IEnumerable<StateChange> ChildConditions(Effect row, IReadOnlyList<StateChange> changes) =>
            from condition in SetByUse(row)
            from m in changes.OfType<ModelsMoved>().SelectMany(x => x.Moves).Select(x => x.ModelId).Distinct().ToList()
            select (StateChange)new ConditionSet(new Subject(SubjectKind.Model, m), condition, true);

        /// <summary>The roll of a rolled distance, recorded in tenths on the frame, then the step repeats to ask. The count is the row's plus the instance's
        /// parameter: Enhanced Wolfborn's `modify_parameter Wolfborn +1` rolls 2D3.</summary>
        static StepOutcome RollDistance(StepContext ctx, string entry, LiveProperty source, Effect row)
        {
            // RollPlan wants a roll name's convention; a bare D6 pool has none of its own, so it borrows the hit roll's (a plain d6, no threshold).
            var record = ctx.Roll(new Tabletop.Engine.Dice.RollPlan(entry, null, [], ctx.Rules.RollSpec(GfNames.Hit).Convention, null, new HashSet<int>()), DiceCount(source, row));
            return new Complete([], new Dictionary<string, int> { ["distance_tenths"] = (int)Math.Round(Inches(record, row) * 10) }, Repeat: true);
        }

        /// <summary>"rolled a 5, ": the dice of a rolled distance as they now stand, before what they give; empty for a fixed one.</summary>
        static string Rolled(FrameView frame, string entry, Effect row) => row.AmountDice is null ? ""
            : frame.Frame.Steps.SelectMany(s => s.Rolls).LastOrDefault(r => r.Roll == entry) is { } roll ? $"rolled {string.Join(" + ", roll.Dice.Select(d => d.Raw))}, " : "";

        /// <summary>A rolled distance's dice: the row's count plus the instance's parameter.</summary>
        internal static int DiceCount(LiveProperty source, Effect row) => row.EffectiveAmount(null) + (source.Parameter ?? 0);

        /// <summary>The unit's models carrying the rule, or the whole unit when none does (the rule held by a grant).</summary>
        static IReadOnlyList<Guid> Holders(StepContext ctx, Guid unit, string entry)
        {
            var holders = Lookup.AliveModels(ctx.State, unit).Where(m => ctx.Projection.Models[m].Slot.Properties.Any(p => p.Name == entry)).ToList();
            return holders.Count > 0 ? holders : Lookup.AliveModels(ctx.State, unit).ToList();
        }

        /// <summary>p.4's D3, a D6 halved and rounded up, per die; "D3+1" (Bounding, Dash) adds one per die.</summary>
        static double Inches(RollRecord record, Effect row) => record.Dice.Sum(d => (d.Raw + 1) / 2) + (row.AmountDice == "d3+1" ? record.Dice.Count : 0);

        /// <summary>The distance the frame's roll for the entry gives as its dice now stand, so an edit after the roll moves the placement's reach.
        /// `distance_tenths` is the same figure as rolled.</summary>
        static double Distance(FrameView frame, string entry, Effect row) =>
            Inches(frame.Frame.Steps.SelectMany(s => s.Rolls).Last(r => r.Roll == entry), row);

        /// <summary>A placement has no path (PassesModels); its landing is judged by move_overlap, by move_separation and against impassable terrain,
        /// except an Aircraft's, p.13: "Aircraft ignore all units and terrain when moving and stopping".</summary>
        /// <summary>3.6 Fanatic and Vanguard's "over 9” away from non-Vanguard enemy units" on the rule's move Ask (GrimdarkFutureRules.VanguardBreach judges it).</summary>
        static KeepAway? KeptBy(StepContext ctx, Guid unit, string entry) => GfNames.IsAfterDeployPlacement(entry) ? GfKeepAway.Vanguard(ctx.State, unit) : null;

        /// <summary>A placement's region. On a Charge (Teleport before attacking) it keeps no 1" separation, as the charge move keeps none (p.7: charging
        /// models move into base contact), nor does one made as the unit activates that it can walk back from (MayEndClose), so the placement may land in contact with the target; it may still not overlap a model.</summary>
        internal static MoveRegion PlacementRegion(IReadOnlyList<Guid> models, double distance, bool aircraft, bool charging = false) =>
            new(models, distance, [], [], null, Separation: aircraft || charging ? null : GfNames.Separation, PassesModels: true, IgnoresTerrain: aircraft);

        /// <summary>The first move or place row of the rule whose conditions other than at_point and usage_count hold.</summary>
        internal static (LiveProperty Source, Effect Row)? Offered(LiveSet live, string entry) =>
            live.On(Side.Attacker).Where(p => p.Entry.Name == entry)
                .SelectMany(p => p.Effects.Where(e => e.Kind is EffectKind.Move or EffectKind.Place).Select(e => (p, e)))
                .Where(x => x.e.Conditions.Where(c => c.Kind is not ConditionKind.AtPoint and not ConditionKind.UsageCount).All(c => Conditions.Holds(live.Interaction, x.p.Holder, c, x.p, null, live)))
                .Select(x => ((LiveProperty, Effect)?)(x.p, x.e)).FirstOrDefault();

        /// <summary>The action of the activation this frame is inside: its nearest ancestor action sequence's context.</summary>
        static string? ActionOf(FrameView frame)
        {
            for (var f = frame.Parent; f is not null; f = f.Parent)
                if (f.Frame.Sequence is GfNames.HoldSeq or GfNames.AdvanceSeq or GfNames.RushSeq or GfNames.ChargeSeq or GfNames.IdleSeq) return f.Frame.Context.Action;
            return null;
        }
    }

    /// <summary>A placement (army-rule hooks → A placement): each listed model's landing, settled on the surface, is at most `distance` from where it
    /// stood and its base touches no impassable volume (LandsInImpassable, as PathBreach judges it) and is not partly off a raised floor, unless the unit is an Aircraft (p.13 "Aircraft ignore
    /// all units and terrain when moving and stopping"). Terrain and models between are not swept. A landing that fails stays where it was. Under strict,
    /// dispatch also refuses a landing off the table (PathBreach, p.7); p.7's contact clauses are ContactBreach's, as for every move.</summary>
    public static IReadOnlyList<StateChange> ApplyPlacement(StepContext ctx, Guid unit, double distance, IReadOnlyList<Guid> models, IReadOnlyList<ModelRelocation> proposed)
    {
        var aircraft = IsAircraft(ctx, unit);
        IReadOnlyList<WorldVolume> impassable = aircraft ? [] : Declared(Battlefield.Terrain(ctx.State), TerrainDeclarations.Impassable);
        var moves = new List<ModelRelocation>();
        foreach (var m in proposed.Where(m => models.Contains(m.ModelId) && m.To is OnTable && ctx.Projection.Models[m.ModelId].Location is OnTable))
        {
            var from = ((OnTable)ctx.Projection.Models[m.ModelId].Location).Placement.Position;
            var settled = Battlefield.Settle(ctx.State, m.ModelId, ((OnTable)m.To).Placement);
            var to = settled.Position;
            var displaced = Math.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            if (displaced > distance + 1e-6) continue;
            if (LandsInImpassable(ctx.State, m.ModelId, settled, impassable)) continue;
            if (!aircraft && !Levels.Supported(Battlefield.At(ctx.State, m.ModelId, settled), Battlefield.Terrain(ctx.State))) continue;
            moves.Add(new ModelRelocation(m.ModelId, m.From, new OnTable(settled)));
        }
        return moves.Count == 0 ? [] : [new ModelsMoved(moves)];
    }
}
