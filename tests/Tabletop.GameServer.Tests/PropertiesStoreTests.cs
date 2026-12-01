using Tabletop.Content;
using Tabletop.Engine.Properties;
using Tabletop.GameServer.Modules;
using Tabletop.GameServer.Properties;
using Tabletop.GameServer.Tests.Infrastructure;

namespace Tabletop.GameServer.Tests;

[Collection("Postgres")]
[Trait("Category", "E2E")]
public class PropertiesStoreTests(PostgresFixture pg)
{
    readonly PostgresPropertiesStore _store = new(pg.Db);

    [Fact]
    public async Task Seeding_the_core_document_round_trips_through_the_eight_tables_and_is_idempotent()
    {
        // [24..32], not [..6]: a v7 guid's leading hex digits are its millisecond timestamp (PostgresFixture.SeedPropertiesAsync's
        // comment), identical across calls made minutes or even hours apart, which collided with a stale row from an earlier
        // run of this very test; the tail is random.
        var doc = TestProperties.CoreDocument with { Name = "Core " + Guid.CreateVersion7().ToString("N")[24..32] };
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.Null(await _store.LoadAsync(hash, CancellationToken.None));
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            await pg.CountAsync("update management.properties set seeded_at = now() - interval '1 day' where content_hash = $1", hash);
            Assert.False(await _store.SeedAsync(doc, CancellationToken.None));
            Assert.Equal(1, await pg.CountAsync("select count(*) from management.properties where content_hash = $1 and seeded_at > now() - interval '1 hour'", hash));   // a re-seed marks the set current again
            var set = await _store.LoadAsync(hash, CancellationToken.None);
            Assert.NotNull(set);
            var expected = PropertiesJson.ToSet(doc, Guid.CreateVersion7);
            Assert.Equal(Shape(expected), Shape(set));
            Assert.Equal(expected.Entries.Count, set.Entries.Count);
            Assert.Equal(1, await pg.CountAsync("select count(*) from management.properties where content_hash = $1", hash));
            Assert.Equal(expected.AllEffects().Count(), await pg.CountAsync("select count(*) from management.effect where properties_hash = $1", hash));
            var again = await _store.LoadAsync(hash, CancellationToken.None);
            Assert.Equal(set.Entry("Bane")!.Effects[0].Id, again!.Entry("Bane")!.Effects[0].Id);     // ids are stable once seeded
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    [Fact]
    public async Task Played_round_trips_through_the_catalog_entry_table()
    {
        var name = "Played " + Guid.CreateVersion7().ToString("N")[24..32];
        var doc = new PropertySetDocument(name, "played-" + name, [], [], ["hit"],
            [new EntryDocument("Text Only", CatalogKind.Model, false, Aggregation.Any, null, null, "Text.", null, [], Played: false),
             new EntryDocument("Played", CatalogKind.Model, false, Aggregation.All, null, null, "Played.", null, [])]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            var set = (await _store.LoadAsync(hash, CancellationToken.None))!;
            Assert.False(set.Entry("Text Only")!.Played);
            Assert.True(set.Entry("Played")!.Played);
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    /// <summary>A generated book's text-only spell (played false; PropertySet.SpellsOf leaves it out) seeds: migration 039 dropped the check that refused it.</summary>
    [Fact]
    public async Task A_set_holding_a_text_only_spell_seeds_and_reads_it_back_unplayed()
    {
        var name = "Spell " + Guid.CreateVersion7().ToString("N")[24..32];
        var doc = new PropertySetDocument(name, "spell-" + name, [], [], ["hit"],
            [new EntryDocument("Text Only Spell", CatalogKind.Spell, false, null, 1, "Test Book", "Text.", new SpellTargeting(TargetSide.Friendly, TargetGrain.Unit, 1, 12), [], Played: false)],
            [new BookRecord("text-only-" + name, "Test Book", null, ["Text Only Spell"])]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            var set = (await _store.LoadAsync(hash, CancellationToken.None))!;
            Assert.False(set.Entry("Text Only Spell")!.Played);
            Assert.Equal(CatalogKind.Spell, set.Entry("Text Only Spell")!.Kind);
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    /// <summary>
    /// The set with every id blanked, as canonical JSON, so two loads compare on content. Stats, rolls and entries are sorted (the
    /// hash sorts them: their order carries no meaning); actions, effects, conditions and condition values keep their order, because
    /// the engine reads them in order (a turn's options, ties between equal ordinals, a roll_result's roll-then-modifier pair).
    /// </summary>
    static string Shape(PropertySet s)
    {
        Effect Blank(Effect e) => e with
        {
            Id = Guid.Empty,
            Conditions = e.Conditions.Select(c => c with { Id = Guid.Empty }).ToList(),
            Children = e.Children.Select(Blank).ToList(),
        };
        var entries = s.Entries.OrderBy(e => e.Name, StringComparer.Ordinal).Select(e => e with { Effects = e.Effects.Select(Blank).ToList() });
        return ContentJson.Serialize(new { s.ContentHash, s.Name, s.GameRules, Stats = s.Stats.OrderBy(x => x.Level).ThenBy(x => x.Name, StringComparer.Ordinal), s.Actions,
            Rolls = s.Rolls.OrderBy(r => r.Name, StringComparer.Ordinal), Entries = entries, Books = s.Books.Values.OrderBy(b => b.Uid, StringComparer.Ordinal) });
    }

    /// <summary>Ids that sort in Postgres the reverse of the order they are minted in: a random high half, then a falling counter.</summary>
    static Func<Guid> Descending()
    {
        var high = Random.Shared.NextInt64(1, long.MaxValue);
        var n = long.MaxValue;
        return () => Guid.Parse($"{high:x16}{n--:x16}");
    }

    /// <summary>Several conditions per effect, values out of alphabetical order, siblings sharing an ordinal, actions out of name order.</summary>
    static PropertySetDocument Ordered(string name)
    {
        ConditionDocument C(ConditionKind k, EffectSubject? subject, Comparison cmp, int? n, params string[] values) => new(k, subject, cmp, n, values);
        EffectDocument E(int ordinal, int amount, params ConditionDocument[] conditions) =>
            new(EffectSubject.Self, ordinal, EffectKind.ModifyRoll, "hit", null, null, null, null, null, null, amount, false, null, null, null, EffectDuration.Interaction, conditions, []);
        var effects = new[]
        {
            E(10, 1, C(ConditionKind.MostModels, EffectSubject.Opponent, Comparison.Gte, 3, "Tough"), C(ConditionKind.ActionTaken, EffectSubject.Self, Comparison.Eq, null, "Rush", "Charge", "Advance"),
                C(ConditionKind.AttackKind, null, Comparison.Eq, null, "shooting", "melee"), C(ConditionKind.Range, null, Comparison.Gt, 9)),
            E(10, 2, C(ConditionKind.RollResult, null, Comparison.Eq, 1, "hit", "raw"), C(ConditionKind.AttackKind, null, Comparison.Eq, null, "melee"), C(ConditionKind.ActionTaken, EffectSubject.Opponent, Comparison.Eq, null, "Charge")),
            E(10, 3, C(ConditionKind.UsageCount, null, Comparison.Lt, 1, "round"), C(ConditionKind.AtPoint, null, Comparison.Eq, null, "attack-start", "activation-start")),
            E(5, 4, C(ConditionKind.HoldsProperty, EffectSubject.Self, Comparison.Eq, null, "Ordered"), C(ConditionKind.RoundNumber, null, Comparison.Gte, 2)),
        };
        return new PropertySetDocument(name, "order-" + name, [], [new ActionDefinition("Hold", 0), new ActionDefinition("Advance", 6), new ActionDefinition("Rush", 12), new ActionDefinition("Charge", 12)],
            ["hit"], [new EntryDocument("Ordered", CatalogKind.Model, false, Aggregation.All, null, null, "Ordered.", null, effects)]);
    }

    [Fact]
    public async Task A_set_reads_back_in_document_order_whatever_order_its_row_ids_sort_in()
    {
        for (var run = 0; run < 20; run++)
        {
            var doc = Ordered("Ordered " + Guid.CreateVersion7().ToString("N")[24..32]);
            var hash = PropertiesJson.Hash(doc);
            try
            {
                Assert.True(await _store.SeedAsync(doc, run % 2 == 0 ? Descending() : Guid.NewGuid, CancellationToken.None));
                Assert.Equal(Shape(PropertiesJson.ToSet(doc, Guid.CreateVersion7)), Shape((await _store.LoadAsync(hash, CancellationToken.None))!));
            }
            finally { await pg.DeletePropertiesAsync(hash); }
        }
    }

    [Fact]
    public async Task The_composed_embedded_document_reads_back_as_the_document_evaluates_with_ids_minted_in_reverse()
    {
        var doc = TestProperties.CoreDocument with { Name = "Composed " + Guid.CreateVersion7().ToString("N")[24..32] };
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, Descending(), CancellationToken.None));
            Assert.Equal(Shape(PropertiesJson.ToSet(doc, Guid.CreateVersion7)), Shape((await _store.LoadAsync(hash, CancellationToken.None))!));
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    [Fact]
    public async Task Seeding_a_present_set_without_positions_fills_them_from_the_document_and_keeps_its_row_ids()
    {
        var doc = Ordered("Unpositioned " + Guid.CreateVersion7().ToString("N")[24..32]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, Descending(), CancellationToken.None));
            var before = (await _store.LoadAsync(hash, CancellationToken.None))!;
            // A set seeded before 007_properties_positions.sql: every position null.
            await pg.CountAsync("update management.action set position = null where properties_hash = $1", hash);
            await pg.CountAsync("update management.condition_value v set position = null from management.effect_condition c, management.effect e where v.condition_id = c.id and c.effect_id = e.id and e.properties_hash = $1", hash);
            await pg.CountAsync("update management.effect_condition c set position = null from management.effect e where c.effect_id = e.id and e.properties_hash = $1", hash);
            await pg.CountAsync("update management.effect set position = null where properties_hash = $1", hash);
            Assert.False(await _store.SeedAsync(doc, CancellationToken.None));
            var after = (await _store.LoadAsync(hash, CancellationToken.None))!;
            Assert.Equal(Shape(PropertiesJson.ToSet(doc, Guid.CreateVersion7)), Shape(after));
            Assert.Equal(Ids(before).Order(), Ids(after).Order());   // a game's grants name effect ids
        }
        finally { await pg.DeletePropertiesAsync(hash); }
        static IEnumerable<Guid> Ids(PropertySet s) => s.AllEffects().SelectMany(e => e.Conditions.Select(c => c.Id).Prepend(e.Id));
    }

    [Fact]
    public async Task The_embedded_documents_seed_at_startup()
    {
        var docs = GameModules.Shipped.Documents;
        Assert.Equal(RuleSets.All.Count, docs.Count);   // one set per rule set: GF 3.5.1, GF 3.6.0, AoF 3.6
        var hashes = await new PropertiesSeeder(_store, Microsoft.Extensions.Logging.Abstractions.NullLogger<PropertiesSeeder>.Instance, GameModules.Shipped.Documents).SeedEmbeddedAsync(CancellationToken.None);
        Assert.Equal(docs.Select(PropertiesJson.Hash), hashes);
        foreach (var hash in hashes) Assert.NotNull(await _store.LoadAsync(hash, CancellationToken.None));
    }

    [Fact]
    public async Task A_load_aliases_the_rows_of_the_other_sets_of_its_game_rules()
    {
        var rules = "alias-" + Guid.CreateVersion7().ToString("N")[24..32];
        var oldDoc = AliasDocs.Of(rules, "Old.");
        var newDoc = AliasDocs.Of(rules, "New.");
        try
        {
            Assert.True(await _store.SeedAsync(oldDoc, CancellationToken.None));
            Assert.True(await _store.SeedAsync(newDoc, CancellationToken.None));
            var old = (await _store.LoadAsync(PropertiesJson.Hash(oldDoc), CancellationToken.None))!;
            var current = (await _store.LoadAsync(PropertiesJson.Hash(newDoc), CancellationToken.None))!;
            var oldBolster = old.Entry("Bolster")!.Effects;
            var newBolster = current.Entry("Bolster")!.Effects;
            Assert.Equal(newBolster[0].Id, current.EffectById(oldBolster[0].Id)!.Id);
            Assert.Equal(newBolster[0].Children[0].Id, current.EffectById(oldBolster[0].Children[0].Id)!.Id);
            Assert.Equal(newBolster[1].Id, current.EffectById(oldBolster[1].Id)!.Id);
            Assert.Equal(oldBolster[1].Id, old.EffectById(newBolster[1].Id)!.Id);              // either way round
        }
        finally { foreach (var d in new[] { oldDoc, newDoc }) await pg.DeletePropertiesAsync(PropertiesJson.Hash(d)); }
    }

    static PropertySetDocument Tiny(string rules, string name, CatalogKind kind, string entry = "Alpha") =>
        new(name, rules, [], [], [], [new EntryDocument(entry, kind, false, kind == CatalogKind.Model ? Aggregation.All : null, null, null, "text", null, [])]);

    [Fact]
    public async Task A_second_set_that_changes_a_catalog_entrys_kind_for_the_same_rules_is_refused_and_a_consistent_one_seeds()
    {
        var rules = "kinds-" + Guid.CreateVersion7().ToString("N")[24..32];
        var first = Tiny(rules, "one", CatalogKind.Unit);
        var consistent = Tiny(rules, "two", CatalogKind.Unit, "Beta");
        var conflicting = Tiny(rules, "three", CatalogKind.Model);
        try
        {
            Assert.True(await _store.SeedAsync(first, CancellationToken.None));
            var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => _store.SeedAsync(conflicting, CancellationToken.None));
            Assert.Contains("Alpha", ex.Message); Assert.Contains("Unit", ex.Message); Assert.Contains("Model", ex.Message);
            Assert.Null(await _store.LoadAsync(PropertiesJson.Hash(conflicting), CancellationToken.None));
            Assert.True(await _store.SeedAsync(consistent, CancellationToken.None));
        }
        finally { foreach (var d in new[] { first, consistent, conflicting }) await pg.DeletePropertiesAsync(PropertiesJson.Hash(d)); }
    }

    [Fact]
    public async Task Books_and_the_new_effect_columns_round_trip()
    {
        var test = new EffectDocument(EffectSubject.Opponent, 10, EffectKind.TakeTest, "morale", null, null, null, null, null, null, null, false, null, null, null, EffectDuration.Interaction, [],
            [new EffectDocument(EffectSubject.Opponent, 20, EffectKind.SetCondition, null, null, null, null, null, null, null, null, false, null, null, null, EffectDuration.Interaction, [], [], TargetCondition: "fatigued")]);
        var stride = new EffectDocument(EffectSubject.Self, 10, EffectKind.CountAsTerrain, null, null, null, null, null, null, null, null, false, null, null, null, EffectDuration.Once, [], [], TargetTerrain: TargetTerrain.Dangerous);
        EntryDocument Spell(string n, EffectDocument f) => new(n, CatalogKind.Spell, false, null, 1, null, $"{n}.", new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 18), [f]);
        var doc = TestProperties.RulebookDocument with
        {
            Name = "Books " + Guid.CreateVersion7().ToString("N")[24..32],
            Entries = [.. TestProperties.RulebookDocument.Entries, Spell("Terrifying Fury", test), Spell("Cursed Stride", stride)],
            Books = [new BookRecord("b-one", "Book One", "3.5.3", ["Terrifying Fury", "Cursed Stride"]), new BookRecord("b-two", "Book Two", null, ["Cursed Stride"])],
        };
        var hash = PropertiesJson.Hash(doc);
        Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
        var set = (await _store.LoadAsync(hash, CancellationToken.None))!;
        Assert.Equal(["Terrifying Fury", "Cursed Stride"], set.Books["b-one"].Spells);
        Assert.Equal(("Book Two", (string?)null), (set.Books["b-two"].Name, set.Books["b-two"].Version));
        Assert.Equal("fatigued", set.Entry("Terrifying Fury")!.Effects[0].Children[0].TargetCondition);
        Assert.Equal(TargetTerrain.Dangerous, set.Entry("Cursed Stride")!.Effects[0].TargetTerrain);
        Assert.Equal(PropertiesJson.Hash(doc), set.ContentHash);
        await pg.DeletePropertiesAsync(hash);
    }

    [Fact]
    public async Task A_place_row_its_dice_and_its_point_round_trip()
    {
        var blink = new EntryDocument("Blink", CatalogKind.Model, false, Aggregation.None, null, null, "Blink.", null,
            [new EffectDocument(EffectSubject.Self, 10, EffectKind.Place, null, null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction,
                [new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, ["activation-start"])], [], AmountDice: "d3")]);
        var doc = TestProperties.RulebookDocument with { Name = "Hooks " + Guid.CreateVersion7().ToString("N")[24..32], Entries = [.. TestProperties.RulebookDocument.Entries, blink] };
        var hash = PropertiesJson.Hash(doc);
        Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
        var row = (await _store.LoadAsync(hash, CancellationToken.None))!.Entry("Blink")!.Effects.Single();
        Assert.Equal(("d3", EffectKind.Place, ConditionKind.AtPoint), (row.AmountDice, row.Kind, row.Conditions.Single().Kind));
        await pg.DeletePropertiesAsync(hash);
    }

    [Fact]
    public async Task Line_of_sight_round_trips_through_the_catalog_entry_table()
    {
        var name = "Sight " + Guid.CreateVersion7().ToString("N")[24..32];
        var at = new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, ["before-attacking"]);
        var row = new EffectDocument(EffectSubject.Self, 5, EffectKind.ModifyRoll, "hit", null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Once, [at], []);
        var doc = new PropertySetDocument(name, "sight-" + name, [], [], ["hit"],
            [new EntryDocument("Picker", CatalogKind.Model, false, Aggregation.None, null, null, "Pick.", new SpellTargeting(TargetSide.Friendly, TargetGrain.Unit, 1, 12, LineOfSight: false), [row])]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            Assert.Equal(new SpellTargeting(TargetSide.Friendly, TargetGrain.Unit, 1, 12, false), (await _store.LoadAsync(hash, CancellationToken.None))!.Entry("Picker")!.Targeting);
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    [Fact]
    public async Task Requires_and_remove_wounds_round_trip()
    {
        var name = "Mend " + Guid.CreateVersion7().ToString("N")[24..32];
        var at = new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, ["before-attacking"]);
        var row = new EffectDocument(EffectSubject.Self, 10, EffectKind.RemoveWounds, null, null, null, null, null, null, null, 1, false, null, null, null, EffectDuration.Interaction, [at], [], AmountDice: "d3");
        var doc = new PropertySetDocument(name, "mend-" + name, [], [], ["hit"],
            [new EntryDocument("Healer", CatalogKind.Model, false, Aggregation.None, null, null, "Heal.", new SpellTargeting(TargetSide.Friendly, TargetGrain.Model, 1, 3, false, "Healer"), [row])]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            var entry = (await _store.LoadAsync(hash, CancellationToken.None))!.Entry("Healer")!;
            Assert.Equal("Healer", entry.Targeting!.Requires);
            Assert.Equal((EffectKind.RemoveWounds, "d3"), (entry.Effects.Single().Kind, entry.Effects.Single().AmountDice));
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    [Fact]
    public async Task The_text_only_rules_grammar_round_trips()
    {
        var name = "Grammar36 " + Guid.CreateVersion7().ToString("N")[24..32];
        var at = new ConditionDocument(ConditionKind.AtPoint, null, Comparison.Eq, null, ["before-attacking"]);
        var blockOne = new ConditionDocument(ConditionKind.RollResult, null, Comparison.Eq, 1, ["defense", "raw"]);
        EffectDocument Row(EffectKind kind, EffectDuration duration, TargetModifier? modifier = null, TargetQuantity? quantity = null, bool optional = false, params ConditionDocument[] when) =>
            new(EffectSubject.Opponent, 10, kind, kind == EffectKind.ModifyRoll ? "defense" : null, null, null, null, quantity, null, modifier, 1, false, null, null, null, duration, when, [], Optional: optional);
        var doc = new PropertySetDocument(name, "grammar36-" + name, [], [], ["hit", "defense"],
        [
            new EntryDocument("Tagger", CatalogKind.Model, false, Aggregation.Any, null, null, "Tag.", new SpellTargeting(TargetSide.Enemy, TargetGrain.Unit, 1, 18, OncePerRound: true, CountFromParameter: true),
                [Row(EffectKind.ModifyRoll, EffectDuration.OneMarker, when: at)]),
            new EntryDocument("Ranged", CatalogKind.Weapon, false, null, null, null, "Ranged.", null,
            [
                Row(EffectKind.SuppressModifiers, EffectDuration.Interaction, TargetModifier.PositiveDefense, when: new ConditionDocument(ConditionKind.WeaponRange, null, Comparison.Gt, 50, [])),
                Row(EffectKind.CountWounds, EffectDuration.Interaction, when: blockOne), Row(EffectKind.RemoveSpellTokens, EffectDuration.Interaction),
                Row(EffectKind.AddHit, EffectDuration.Interaction, quantity: TargetQuantity.Attacks, optional: true, when: blockOne),
                Row(EffectKind.ModifyRoll, EffectDuration.Interaction, when: new ConditionDocument(ConditionKind.RemainingSize, EffectSubject.Opponent, Comparison.Gt, 50, ["Tough"])),
            ]),
        ]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            var set = (await _store.LoadAsync(hash, CancellationToken.None))!;
            var tagger = set.Entry("Tagger")!;
            Assert.Equal((true, true, EffectDuration.OneMarker), (tagger.Targeting!.OncePerRound, tagger.Targeting.CountFromParameter, tagger.Effects.Single().Duration));
            var rows = set.Entry("Ranged")!.Effects;
            Assert.Equal([EffectKind.SuppressModifiers, EffectKind.CountWounds, EffectKind.RemoveSpellTokens, EffectKind.AddHit, EffectKind.ModifyRoll], rows.Select(e => e.Kind));
            Assert.Equal((TargetModifier.PositiveDefense, ConditionKind.WeaponRange), (rows[0].TargetModifier!.Value, rows[0].Conditions.Single().Kind));
            Assert.Equal([false, false, false, true, false], rows.Select(e => e.Optional));
            Assert.Equal(ConditionKind.RemainingSize, rows[4].Conditions.Single().Kind);
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }

    [Fact]
    public async Task The_aof_grammar_round_trips()
    {
        var name = "GrammarAof " + Guid.CreateVersion7().ToString("N")[24..32];
        EffectDocument Row(EffectKind kind, string? condition = null, bool onFail = false, ConditionDocument[]? when = null, params EffectDocument[] children) =>
            new(EffectSubject.Self, 10, kind, kind == EffectKind.ModifyRoll ? "hit" : null, null, null, null, null, null, null, 1, false, kind == EffectKind.Roll ? 2 : null, null, null,
                EffectDuration.Interaction, when ?? [], children, TargetCondition: condition, OnFail: onFail);
        var doc = new PropertySetDocument(name, "grammaraof-" + name, [], [], ["hit"],
        [
            new EntryDocument("Near", CatalogKind.Unit, false, null, null, null, "Near.", null,
                [Row(EffectKind.ModifyRoll, when: [new ConditionDocument(ConditionKind.ClosestTarget, null, Comparison.Eq, null, [])])]),
            new EntryDocument("Gamble", CatalogKind.Unit, false, null, null, null, "Gamble.", null,
                [Row(EffectKind.Roll, children: [Row(EffectKind.SetCondition, "won"), Row(EffectKind.SetCondition, "lost", onFail: true)])]),
        ]);
        var hash = PropertiesJson.Hash(doc);
        try
        {
            Assert.True(await _store.SeedAsync(doc, CancellationToken.None));
            var set = (await _store.LoadAsync(hash, CancellationToken.None))!;
            Assert.Equal(ConditionKind.ClosestTarget, set.Entry("Near")!.Effects.Single().Conditions.Single().Kind);
            Assert.Equal([("won", false), ("lost", true)], set.Entry("Gamble")!.Effects.Single().Children.Select(c => (c.TargetCondition!, c.OnFail)));
        }
        finally { await pg.DeletePropertiesAsync(hash); }
    }
}
