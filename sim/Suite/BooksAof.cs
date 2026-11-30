namespace Tabletop.Sim.Suite;

/// <summary>The Age of Fantasy 3.6.1 army books the AoF army games play under, as (uid, army): every book with a unit (Rift Daemons has none).</summary>
static class BooksAof
{
    public static readonly (string Uid, string Army)
        Beastmen = ("TciwNI3AOMXAM-dr", "Beastmen"), ChangeDisciples = ("CNOmkR5Q2C7Dc4Nm", "Change Disciples"),
        ChivalrousKingdoms = ("FF4UemWHh60T1VRq", "Chivalrous Kingdoms"), DaemonsOfChange = ("yxVDySKYQYRhdEgA", "Daemons of Change"),
        DaemonsOfLust = ("CuyCCyZTIHo5rc0Z", "Daemons of Lust"), DaemonsOfPlague = ("vJuokTQpJWj3_MrJ", "Daemons of Plague"),
        DaemonsOfWar = ("Q59-nh6A1AhRBrLR", "Daemons of War"), DarkElves = ("IKT625BeGZtF67EA", "Dark Elves"),
        DeepSeaElves = ("L1zCkfmeAongLj1X", "Deep-Sea Elves"), DragonEmpire = ("Lo39Hss3bevFj44V", "Dragon Empire"),
        DuchiesOfVinci = ("VU1EFPa2uODffW8D", "Duchies of Vinci"), Dwarves = ("RJDq2ZD7wjlAcUVB", "Dwarves"),
        EternalWardens = ("-MrGWaleoZR7pxIn", "Eternal Wardens"), GhostlyUndead = ("mdT4HVzHUmxGevc_", "Ghostly Undead"),
        GiantTribes = ("HjmV6_v6dmBmEdy7", "Giant Tribes"), GiantTribesChangeDisciples = ("cZEjmUJf-qCSdWSA", "Giant Tribes Change Disciples"),
        GiantTribesLustDisciples = ("KAmoZbLcBoqrt6ZS", "Giant Tribes Lust Disciples"), GiantTribesPlagueDisciples = ("EiBIYQlLB0-9V8W8", "Giant Tribes Plague Disciples"),
        GiantTribesWarDisciples = ("05ICj2EFntjZAPD9", "Giant Tribes War Disciples"), Goblins = ("q9BQlBp583ZuuOnQ", "Goblins"),
        Halflings = ("0EXXlzFwAk3q1n5e", "Halflings"), HavocDwarves = ("8siLk9I6-H8lk78b", "Havoc Dwarves"),
        HavocWarriors = ("PGxKcq4R571OtwqD", "Havoc Warriors"), HighElves = ("bPAtRGFrpFfyAjLW", "High Elves"),
        HumanEmpire = ("jZ02AVPLx_S48Mnb", "Human Empire"), KingdomOfAngels = ("RgHxqAlAXnUuF3ty", "Kingdom of Angels"),
        LustDisciples = ("zZ3RNHVtFJIZqzzN", "Lust Disciples"), MummifiedUndead = ("t-sIke2snonFSL6Q", "Mummified Undead"),
        Ogres = ("lpRj9EBwROpO1um7", "Ogres"), Orcs = ("AQSDPFVL1DiNNnSU", "Orcs"),
        OssifiedUndead = ("a_HXTYv06IFtSs9G", "Ossified Undead"), PlagueDisciples = ("upWNWC9UIXtQP2o_", "Plague Disciples"),
        Ratmen = ("tOWt5fgqK2nfpoBN", "Ratmen"), Saurians = ("BubhE1kUpgYbqZvW", "Saurians"),
        ShadowStalkers = ("gHTrjw-g76vfGCSt", "Shadow Stalkers"), SkyCityDwarves = ("AcDXPPXmWrgHChlS", "Sky-City Dwarves"),
        VampiricUndead = ("qABIfXYbYxmA75yL", "Vampiric Undead"), VolcanicDwarves = ("Ir5XtqTM8JS3YEAJ", "Volcanic Dwarves"),
        WarDisciples = ("TjNtGnCDVts3l3ER", "War Disciples"), WoodElves = ("qtuyeoRfXKlNflK0", "Wood Elves");

    /// <summary>Every book above, by uid.</summary>
    public static readonly IReadOnlyDictionary<string, (string Uid, string Army)> ByUid = new[]
    {
        Beastmen, ChangeDisciples, ChivalrousKingdoms, DaemonsOfChange, DaemonsOfLust, DaemonsOfPlague, DaemonsOfWar, DarkElves,
        DeepSeaElves, DragonEmpire, DuchiesOfVinci, Dwarves, EternalWardens, GhostlyUndead, GiantTribes, GiantTribesChangeDisciples,
        GiantTribesLustDisciples, GiantTribesPlagueDisciples, GiantTribesWarDisciples, Goblins, Halflings, HavocDwarves, HavocWarriors, HighElves,
        HumanEmpire, KingdomOfAngels, LustDisciples, MummifiedUndead, Ogres, Orcs, OssifiedUndead, PlagueDisciples,
        Ratmen, Saurians, ShadowStalkers, SkyCityDwarves, VampiricUndead, VolcanicDwarves, WarDisciples, WoodElves,
    }.ToDictionary(b => b.Uid, StringComparer.Ordinal);
}
