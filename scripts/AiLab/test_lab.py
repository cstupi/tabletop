#!/usr/bin/env python3
"""Tests of how the lab reads games, of its arithmetic, and of what it packs into the repository. Nothing here plays a game or needs Docker.

  python3 scripts/AiLab/test_lab.py
"""
import argparse, contextlib, gzip, io, os, re, shutil, subprocess, sys, tempfile, unittest

sys.dont_write_bytecode = True
sys.path.insert(0, os.path.dirname(os.path.abspath(__file__)))
import lab

ARMY = "alien-hives"


def game(seed, winner, by=1, kind="ended", longest=0.3, other=0.02, refused=0, fallbacks=0):
    """A game as `sim computer` writes it."""
    who = {"A": "A (medium)", "B": "B (medium)", "draw": "draw"}[winner]
    return f"{kind}  seed {seed}  round 4  {who} by {by}  120 commands  {refused} refused  {fallbacks} fallbacks  longest activation {longest} s, other {other} s\n"


class LabTest(unittest.TestCase):
    def setUp(self):
        self.home = tempfile.mkdtemp()
        self.was = lab.RESULTS, lab.GAMES, lab.CODE, lab.REPO
        lab.RESULTS, lab.GAMES, lab.CODE = (os.path.join(self.home, d) for d in ("results", "games", "code"))    # none of the repository's own
        lab.cache.clear()
        lab.packs.clear()

    def tearDown(self):
        lab.RESULTS, lab.GAMES, lab.CODE, lab.REPO = self.was
        lab.cache.clear()
        lab.packs.clear()
        shutil.rmtree(self.home)

    def said(self, call, *args):
        """What a call printed, and what it gave back."""
        out = io.StringIO()
        with contextlib.redirect_stdout(out): status = call(*args)
        return out.getvalue().strip(), status

    def cell(self, name, games, meta="a=medium b=medium weights=- armies=mirror", first=None, army=ARMY, other=None):
        """A cell of one chunk: `games` are lines, and `first` is the chunk's first counted seed."""
        d = os.path.join(lab.RESULTS, *name.split("/"))
        os.makedirs(d, exist_ok=True)
        if meta: lab.write(os.path.join(d, "cell.txt"), meta + "\n")
        seeds = [int(l.split("seed ")[1].split()[0]) for l in games]
        first = first if first is not None else min(seeds)
        with open(os.path.join(d, f"{army}__{other or army}__{first}-{max(seeds)}.txt"), "a") as f:
            f.writelines(games)
            f.write(f"{len(games)} of {len(games)} ended; A (medium) scored 1 of {len(games)}\n# elapsed 12 s\n")
        return name


class Reading(LabTest):
    def test_a_game_is_its_score_margin_and_whether_it_counts(self):
        c = self.cell("t/a", [game(10, "A"), game(11, "A", 2), game(12, "draw", 0), game(13, "B", 1)], first=11)
        g = lab.games(c)
        self.assertEqual(sorted(k[2] for k in g), [11, 12, 13])                      # seed 10 warmed the process up
        self.assertEqual([(g[ARMY, ARMY, s]["score"], g[ARMY, ARMY, s]["margin"]) for s in (11, 12, 13)], [(1, 2), (0.5, 0), (0, -1)])
        self.assertTrue(all(x["clean"] for x in g.values()))

    def test_a_game_at_a_time_limit_or_one_that_failed_is_left_out(self):
        c = self.cell("t/a", [game(1, "A", longest=9.9), game(2, "A", other=0.39), game(3, "A", longest=9.8, other=0.38), game(4, "A", kind="FAIL ")])
        g = lab.games(c)
        self.assertEqual([g[ARMY, ARMY, s]["clean"] for s in (1, 2, 3, 4)], [False, False, True, False])
        self.assertEqual([(g[ARMY, ARMY, s]["timed"], g[ARMY, ARMY, s]["ok"]) for s in (1, 4)], [(True, True), (False, False)])
        self.assertEqual(lab.score_points(c), [(3, 0.5)])

    def test_a_cell_read_from_bs_side_swaps_score_margin_and_armies(self):
        c = self.cell("t/a", [game(1, "A", 3)], other="orcs")
        self.assertEqual(lab.games(c)[ARMY, "orcs", 1]["score"], 1)
        flipped = lab.games(c + "/B")["orcs", ARMY, 1]
        self.assertEqual((flipped["score"], flipped["margin"]), (0, -3))

    def test_a_cell_can_be_read_one_army_at_a_time(self):
        c = self.cell("t/a", [game(1, "A"), game(2, "B")])
        self.cell("t/a", [game(1, "B", 2), game(2, "A")], army="orcs", other="dwarves")
        self.assertEqual(sorted(lab.games(c)), [(ARMY, ARMY, 1), (ARMY, ARMY, 2), ("orcs", "dwarves", 1), ("orcs", "dwarves", 2)])
        self.assertEqual(sorted(lab.games(f"{c}@orcs")), [("orcs", "dwarves", 1), ("orcs", "dwarves", 2)])
        self.assertEqual(sorted(lab.games(f"{c}/B@dwarves")), [("dwarves", "orcs", 1), ("dwarves", "orcs", 2)])    # the army B brings, read from its side
        self.assertEqual(lab.games(f"{c}/B@dwarves")["dwarves", "orcs", 1]["margin"], 2)
        self.assertEqual(lab.games(f"{c}@dwarves"), {})
        self.assertEqual(lab.row("orcs", [f"{c}@orcs"], code="1234abcd"), "| orcs | 1234abcd | 1..2 | 2 | +0.0 ±98.0 | +0.00 | `t/a@orcs` |")
        with self.assertRaises(SystemExit): lab.row("dwarves", [f"{c}@dwarves"])                                  # no games
        with self.assertRaises(SystemExit): lab.row("one seed", [self.cell("t/one", [game(1, "A")])])              # no interval

    def test_a_cell_is_an_experiment_and_a_name(self):
        self.assertEqual(lab.cell_dir("exp/name/B"), os.path.join(lab.RESULTS, "exp", "name"))
        self.assertEqual(lab.cell_dir("exp/name/B@orcs"), os.path.join(lab.RESULTS, "exp", "name"))
        self.assertEqual(lab.parts("exp/name.2@orcs"), (os.path.join(lab.RESULTS, "exp", "name.2"), False, "orcs"))
        for bad in ("name", "exp/", "a/b/c", "../exp/name", "exp/..", "exp/na me", "exp/name@", "/exp/name", "~exp/name", "exp/name/A", "exp/name@orcs/B"):
            with self.assertRaises(SystemExit): lab.cell_dir(bad)


class Arithmetic(LabTest):
    def test_games_of_one_seed_count_together(self):
        s = lab.summary([(1, .5), (1, .5), (2, -.5), (2, -.5)])
        self.assertEqual((s["games"], s["seeds"]), (4, 2))
        self.assertAlmostEqual(s["gain"], 0)
        self.assertAlmostEqual(s["half"], 98.0)              # two seeds of +1 and -1: sqrt(2/1 * 2) / 4 = 0.5, by 196

    def test_one_game_a_seed_gives_the_usual_standard_error(self):
        s = lab.summary([(1, .5), (2, -.5), (3, .5), (4, 0)])
        v = [.5, -.5, .5, 0]
        m = sum(v) / 4
        sd = (sum((x - m) ** 2 for x in v) / 3) ** .5
        self.assertAlmostEqual(s["gain"], 100 * m)
        self.assertAlmostEqual(s["half"], 196 * sd / 2)
        self.assertAlmostEqual(s["z"], m / (sd / 2))

    def test_one_seed_has_no_interval(self):
        s = lab.summary([(1, .5), (1, 0)])
        self.assertTrue(s["half"] != s["half"] and s["z"] != s["z"])

    def test_a_control_that_shares_every_game_takes_all_the_luck_away(self):
        results = [game(1, "A"), game(2, "B"), game(3, "A"), game(4, "draw", 0)]
        v, c = self.cell("t/v", results, meta="a=medium b=medium weights=Approach=0.9 armies=mirror"), self.cell("t/c", results)
        self.assertTrue(all(abs(x) < 1e-12 for _, x in lab.adjusted_points(v, c)))
        self.assertAlmostEqual(lab.summary(lab.score_points(v))["gain"], 12.5)

    def test_a_control_that_tells_nothing_leaves_the_score_as_it_is(self):
        v = self.cell("t/v", [game(1, "A"), game(2, "B"), game(3, "A")], meta="a=medium b=medium weights=Approach=0.9 armies=mirror")
        c = self.cell("t/c", [game(1, "draw", 0), game(2, "draw", 0), game(3, "draw", 0)])
        self.assertEqual(sorted(lab.adjusted_points(v, c)), sorted(lab.score_points(v)))

    def test_the_adjustment_keeps_only_games_clean_in_both(self):
        v = self.cell("t/v", [game(1, "A"), game(2, "B"), game(3, "A"), game(4, "A")], meta="a=medium b=medium weights=Approach=0.9 armies=mirror")
        c = self.cell("t/c", [game(1, "A"), game(2, "A"), game(3, "B", longest=10.0)])
        self.assertEqual(sorted(s for s, _ in lab.adjusted_points(v, c)), [1, 2])

    def test_only_like_players_are_a_control(self):
        v = self.cell("t/v", [game(1, "A"), game(2, "B")])
        for meta in ("a=medium b=first weights=- armies=mirror", "a=medium b=medium weights=Approach=0.9 armies=mirror", "a=medium b=medium weights=- armies=orcs:dwarves",
                     "a=medium b=medium weights=- armies=mirrored", "a=medium b=medium weights=-", None):
            shutil.rmtree(os.path.join(lab.RESULTS, "t", "c"), ignore_errors=True)
            lab.cache.clear()
            with self.assertRaises(SystemExit): lab.adjusted_points(v, self.cell("t/c", [game(1, "A"), game(2, "B")], meta=meta))
        for meta in ("a=hard b=hard weights=- armies=cross", "a=first b=first weights=- armies=aof", "a=medium b=medium weights=- armies=orcs:orcs,dwarves:dwarves code=abc"):
            shutil.rmtree(os.path.join(lab.RESULTS, "t", "c"))
            lab.cache.clear()
            self.assertEqual(len(lab.adjusted_points(v, self.cell("t/c", [game(1, "A"), game(2, "B")], meta=meta))), 2)

    def test_a_difference_is_taken_game_by_game_over_the_games_clean_in_all(self):
        a = self.cell("t/a", [game(1, "A"), game(2, "A"), game(3, "A"), game(4, "A")])
        b = self.cell("t/b", [game(1, "A"), game(2, "draw", 0), game(3, "B"), game(4, "B", other=0.5)])
        c = self.cell("t/c", [game(1, "B"), game(2, "B"), game(3, "B")])
        self.assertEqual(sorted(lab.difference_points([a], [b])), [(1, 0), (2, .5), (3, 1)])
        self.assertEqual(sorted(lab.difference_points([a, b], [c])), [(1, 1), (2, .75), (3, .5)])
        self.assertEqual(sorted(lab.points_of([a], [b])), sorted(lab.difference_points([a], [b])))

    def test_seeds_are_written_as_spans(self):
        self.assertEqual(lab.spans([3003, 3001, 3002, 4001, 5001, 5002, 3002]), "3001..3003, 4001, 5001..5002")


class Rows(LabTest):
    def test_a_row_says_how_to_make_it_again(self):
        v = self.cell("t/v", [game(s, "A" if s % 4 else "B") for s in range(1, 9)], meta="a=medium b=medium weights=Approach=0.9 armies=mirror code=1234abcd")
        c = self.cell("t/c", [game(s, "A" if s % 2 else "B") for s in range(1, 9)], meta="a=medium b=medium weights=- armies=mirror code=1234abcd")
        self.assertEqual(lab.row("Approach 0.9", [v]), "| Approach 0.9 | 1234abcd | 1..8 | 8 | +25.0 ±32.1 | +1.53 | `t/v` |")
        self.assertTrue(lab.row("Approach 0.9", [f"{v}:{c}"]).endswith("| `t/v:t/c` |"))
        self.assertTrue(lab.row("Approach 0.9", [v], [c]).endswith("| +25.0 ±32.1 | +1.53 | `t/v --minus t/c` |"))

    def test_a_row_gives_the_seeds_played_and_the_games_that_count(self):
        v = self.cell("t/v", [game(1, "A"), game(2, "B", longest=10.0), game(3, "B"), game(4, "B"), game(5, "A"), game(6, "A")],
                      meta="a=medium b=medium weights=Approach=0.9 armies=mirror")
        c = self.cell("t/c", [game(1, "A"), game(2, "B"), game(3, "B"), game(4, "A", kind="FAIL "), game(6, "B")])
        self.assertIn("| 1..6 | 5 |", lab.row("x", [v]))
        self.assertIn("| 1..4, 6 | 3 |", lab.row("x", [f"{v}:{c}"]))
        self.assertIn("| 1..4, 6 | 3 |", lab.row("x", [v], [c]))

    def test_a_row_names_every_build_it_read_or_the_one_it_is_told(self):
        a = self.cell("t/a", [game(1, "A"), game(2, "B"), game(3, "A")], meta="a=medium b=medium weights=- armies=mirror code=aaaaaaaa")
        b = self.cell("t/b", [game(1, "A"), game(2, "A"), game(3, "B")], meta="a=medium b=medium weights=- armies=mirror code=bbbbbbbb")
        old = self.cell("t/old", [game(1, "B"), game(2, "A"), game(3, "A")])
        self.assertIn("| aaaaaaaa, bbbbbbbb |", lab.row("x", [a], [b]))
        self.assertIn("| ? |", lab.row("x", [a, old]))
        self.assertIn("| cccccccc |", lab.row("x", [a, old], code="cccccccc"))
        self.assertIn("| aaaaaaaa |", lab.row("x", [a], code="cccccccc"))

    def screen(self):
        outcomes = {"p1": "AAAB", "p2": "AABB", "p3": "ABBB", "p4": "BBBB"}
        for name, (marker, approach) in {"p1": ("60/87", "0.9"), "p2": ("60/87", "0.4"), "p3": ("135/195", "0.9"), "p4": ("135/195", "0.4")}.items():
            self.cell(f"s/{name}", [game(s + 1, w) for s, w in enumerate(outcomes[name])], meta=f"a=first b=first weights=Marker={marker},Approach={approach},Shared=1 armies=mirror")

    def test_a_screen_compares_the_cells_with_a_weight_high_and_those_with_it_low(self):
        self.screen()
        high, low, top, bottom = lab.screened("s/p", "Marker")
        self.assertEqual((high, low, top, bottom), (["s/p3", "s/p4"], ["s/p1", "s/p2"], "135/195", "60/87"))
        self.assertTrue(lab.row(None, (), screen=("s/p", "Marker")).startswith("| `Marker` 135/195 less 60/87 | ? | 1..4 | 4 | -50.0 ±"))
        with self.assertRaises(SystemExit): lab.screened("s/p", "Shared")          # one level: nothing to compare
        out = io.StringIO()
        with contextlib.redirect_stdout(out): lab.screen("s/p")
        self.assertEqual([l.split(" | ")[0] for l in out.getvalue().splitlines()], ["| `Marker` 135/195 less 60/87", "| `Approach` 0.9 less 0.4"])

    def test_the_log_is_checked_against_the_games(self):
        self.screen()
        v = self.cell("t/v", [game(s, "A" if s % 4 else "B") for s in range(1, 9)], meta="a=medium b=medium weights=Approach=0.9 armies=mirror")
        rows = [lab.row("Approach 0.9", [v], code="1234abcd"), lab.row(None, (), screen=("s/p", "Marker"), code="1234abcd"),
                "| Played elsewhere | 1234abcd | 1..8 | 8 | +1.0 ±1.0 | +1.96 | `gone/cell` |"]
        log = os.path.join(self.home, "log.md")
        lab.write(log, "# Log\n\n| What | Code | Seeds | Games | Gain | z | Cells |\n| --- | --- | --- | --- | --- | --- | --- |\n" + "\n".join(rows) + "\n")
        out = io.StringIO()
        with contextlib.redirect_stdout(out): status = lab.verify(log)
        self.assertEqual((status, out.getvalue().strip()), (0, "2 rows agree with the games, 0 differ, 1 have no games on this machine"))
        lab.write(log, rows[0].replace("+25.0", "+26.0") + "\n")
        with contextlib.redirect_stdout(io.StringIO()): self.assertEqual(lab.verify(log), 1)
        lab.write(log, rows[0].replace("+1.53", "about 1.5") + "\n")                # a row that is no longer one is not passed over
        with contextlib.redirect_stdout(io.StringIO()): self.assertEqual(lab.verify(log), 1)
        lab.write(log, rows[0].replace("`t/v`", "`t/v:t/v`") + "\n" + rows[0] + "\n")  # a row that cannot be made stops nothing after it
        out = io.StringIO()
        with contextlib.redirect_stdout(out): self.assertEqual(lab.verify(log), 1)
        self.assertIn("1 rows agree with the games, 1 differ", out.getvalue())
        with self.assertRaises(SystemExit): lab.row("x", ["t/v:t/v:t/v"])


class Setups(LabTest):
    def test_games_at_once_are_no_more_than_the_processors(self):
        was, env = lab.processors, os.environ.pop("LAB_SLOTS", None)
        try:
            for have, asked, slots in ((12, None, 8), (4, None, 4), (None, None, 8), (12, "10", 10), (4, "10", 4), (None, "10", 10), (12, "0", 1)):
                lab.processors = lambda: have
                if asked is None: os.environ.pop("LAB_SLOTS", None)
                else: os.environ["LAB_SLOTS"] = asked
                self.assertEqual(lab.slots(), slots, (have, asked))
        finally:
            lab.processors = was
            os.environ.pop("LAB_SLOTS", None)
            if env is not None: os.environ["LAB_SLOTS"] = env

    def test_a_chunk_is_played_when_the_sim_closed_it(self):
        c = self.cell("t/a", [game(1, "A"), game(2, "B")])
        chunk = os.path.join(lab.cell_dir(c), f"{ARMY}__{ARMY}__1-2.txt")
        self.assertTrue(lab.finished(chunk))
        lab.write(chunk, game(1, "A") + "Unhandled exception. System.InvalidOperationException\n")
        self.assertFalse(lab.finished(chunk))
        self.assertFalse(lab.finished(chunk + ".none"))

    def test_the_sets_are_the_ais_own_armies(self):
        self.assertEqual([len(lab.pairs_of(s)) for s in ("mirror", "cross", "aof", "aof-cross")], [5, 20, 5, 20])
        self.assertTrue(all(a == b for a, b in lab.pairs_of("mirror") + lab.pairs_of("aof")) and all(a != b for a, b in lab.pairs_of("cross") + lab.pairs_of("aof-cross")))
        self.assertEqual(lab.pairs_of("orcs:dwarves,dwarves:orcs"), [("orcs", "dwarves"), ("dwarves", "orcs")])
        for bad in ("", "mirrored", "orcs", "orcs:", "orcs:dwarves:orcs", "orcs:dwarves,"):
            with self.assertRaises(SystemExit): lab.pairs_of(bad)
        for name in lab.ARMIES["gf"] + lab.ARMIES["aof"]:
            self.assertTrue(os.path.exists(os.path.join(lab.REPO, "ai", "Armies", name + ".json")), name)
        shipped = {f[:-5] for f in os.listdir(os.path.join(lab.REPO, "ai", "Armies")) if f.endswith(".json")}
        self.assertEqual(shipped, set(lab.ARMIES["gf"] + lab.ARMIES["aof"]))

    def test_the_stamp_covers_every_file_a_build_of_sim_reads(self):
        seen, todo, read = set(), [os.path.join(lab.REPO, "sim", "Tabletop.Sim.csproj")], []
        while todo:
            project = todo.pop()
            if project in seen: continue
            seen.add(project)
            read.append(os.path.dirname(project))
            for kind, included in re.findall(r'<(ProjectReference|EmbeddedResource|Content|None|Compile)\s+Include="([^"]+)"', lab.text(project)):
                for path in included.replace("\\", "/").split(";"):
                    whole = os.path.normpath(os.path.join(os.path.dirname(project), re.split(r"[*%$]", path)[0]))
                    if kind == "ProjectReference": todo.append(whole)
                    else: read.append(whole)
        self.assertGreater(len(seen), 5)
        for path in read:
            inside = os.path.relpath(path, lab.REPO).replace(os.sep, "/")
            self.assertTrue(any(inside == s or inside.startswith(s + "/") for s in lab.SOURCES), inside)
            self.assertFalse(inside.endswith(".md"), inside)                         # the stamp leaves documents out


@unittest.skipUnless(shutil.which("git"), "git is not installed")
class TreeTest(LabTest):
    """A repository of the test's own, with one commit on main, that the lab takes for its own."""
    def setUp(self):
        super().setUp()
        self.tree = lab.REPO = os.path.join(self.home, "tree")
        os.makedirs(os.path.join(self.tree, "ai"))
        self.write("ai/Weights.cs", "a\n")
        self.write("README.md", "a\n")
        self.write(".gitignore", "bin/\nobj/\n")                                   # as this repository ignores what a build writes
        self.git("init", "-q", "-b", "main")
        self.first = self.commit("first")

    def git(self, *args): return subprocess.run(["git", "-C", self.tree, *args], check=True, capture_output=True, text=True).stdout.strip()

    def write(self, path, text):
        os.makedirs(os.path.dirname(os.path.join(self.tree, path)), exist_ok=True)
        lab.write(os.path.join(self.tree, path), text)

    def commit(self, message):
        self.git("add", "-A")
        self.git("-c", "user.name=lab", "-c", "user.email=lab@example.invalid", "commit", "-q", "-m", message)
        return self.git("rev-parse", "--short=8", "HEAD")


class Stamps(TreeTest):

    def test_the_code_is_the_commit_and_a_hash_of_what_differs_in_the_game(self):
        clean = lab.code_of(self.tree)
        self.assertRegex(clean, r"^[0-9a-f]{8}$")
        self.write("README.md", "b")                                               # not part of a build of sim
        self.write("ai/AGENTS.md", "b")                                            # nor is a document in one of its folders
        self.assertEqual(lab.code_of(self.tree), clean)
        self.write("ai/Weights.cs", "b")
        changed = lab.code_of(self.tree)
        self.assertRegex(changed, rf"^{clean}\+[0-9a-f]{{6}}$")
        self.write("ai/Weights.cs", "c")
        self.assertNotEqual(lab.code_of(self.tree), changed)
        self.write("ai/Weights.cs", "a\n")
        self.assertEqual(lab.code_of(self.tree), clean)
        self.write("sim/New.cs", "a")                                              # a file git does not know yet
        new = lab.code_of(self.tree)
        self.assertRegex(new, rf"^{clean}\+[0-9a-f]{{6}}$")
        self.write("sim/New.cs", "b")
        self.assertNotEqual(lab.code_of(self.tree), new)
        self.assertEqual(lab.code_of(self.home), "unknown")                        # not a repository

    def test_the_fingerprint_is_of_what_a_build_reads_whatever_commit_it_sits_in(self):
        clean = lab.fingerprint(self.tree)
        self.assertRegex(clean, r"^[0-9a-f]{12}$")
        self.assertEqual(lab.fingerprint(self.tree, base=self.first), clean)
        self.write("README.md", "b\n")                                             # not part of a build of sim
        self.write("ai/AGENTS.md", "b\n")                                          # nor is a document in one of its folders
        self.write("sim/bin/-lab/out.dll", "b\n")                                  # nor what a build writes
        self.assertEqual(lab.fingerprint(self.tree), clean)
        self.write("ai/Weights.cs", "b\n")
        changed = lab.fingerprint(self.tree)
        self.assertNotEqual(changed, clean)
        self.git("add", "-A")                                                      # staged or not, it is what is in the folder
        self.assertEqual(lab.fingerprint(self.tree), changed)
        second = self.commit("second")                                             # and the same once committed
        self.assertEqual((lab.fingerprint(self.tree), lab.fingerprint(self.tree, base=second), lab.fingerprint(self.tree, base=self.first)), (changed, changed, clean))
        self.write("sim/New.cs", "a\n")                                            # a file git does not know yet
        new = lab.fingerprint(self.tree)
        self.assertNotIn(new, (clean, changed))
        os.remove(os.path.join(self.tree, "sim", "New.cs"))
        os.remove(os.path.join(self.tree, "ai", "Weights.cs"))                     # and one that is gone
        self.assertNotIn(lab.fingerprint(self.tree), (clean, changed, new))
        self.git("checkout", "-q", "--", "ai/Weights.cs")
        self.assertEqual(lab.fingerprint(self.tree), changed)
        self.assertIsNone(lab.fingerprint(self.home))                              # not a repository
        self.assertIsNone(lab.fingerprint(self.tree, base="0" * 40))               # nor a commit it has

    def test_taking_a_fingerprint_leaves_the_repository_as_it_was(self):
        self.write("ai/Weights.cs", "b\n")
        self.write("sim/New.cs", "a\n")
        before = self.git("status", "--porcelain"), self.git("count-objects", "-v")
        lab.fingerprint(self.tree)
        self.assertEqual((self.git("status", "--porcelain"), self.git("count-objects", "-v")), before)

    def test_a_run_is_refused_unless_the_build_is_of_the_code_that_is_there(self):
        with self.assertRaises(SystemExit) as none: lab.built(self.tree)
        self.assertIn("ai-lab build", str(none.exception))
        self.write(lab.STAMP, lab.code_of(self.tree) + "\n")                       # a stamp of the lab before fingerprints
        with self.assertRaises(SystemExit): lab.built(self.tree)
        self.write("ai/Weights.cs", "b\n")
        self.write(lab.STAMP, f"{lab.code_of(self.tree)} {lab.fingerprint(self.tree)}\n")
        self.assertEqual(lab.built(self.tree), (lab.code_of(self.tree), lab.fingerprint(self.tree)))
        self.assertIn("+", lab.built(self.tree)[0])
        second = self.commit("second")                                             # committed as it was built: the build still holds, under the commit's name
        self.assertEqual(lab.built(self.tree), (second, lab.fingerprint(self.tree)))
        self.write("ai/Weights.cs", "c\n")
        with self.assertRaises(SystemExit) as stale: lab.built(self.tree)
        self.assertIn("again", str(stale.exception))


def raw(path):
    with open(path, "rb") as f: return f.read()


class Packing(TreeTest):
    def stamped(self, name, games, weights="-", code=None, **more):
        """A cell as the lab leaves one: its set-up names the commit and the sources that played it."""
        code = code or self.first
        return self.cell(name, games, meta=f"a=medium b=medium weights={weights} armies=mirror env=- code={code} sources={lab.fingerprint(self.tree, base=code)}", **more)

    def forget(self, *experiments):
        """The cells' folders gone, as on another clone."""
        for e in experiments: shutil.rmtree(os.path.join(lab.RESULTS, e))
        lab.cache.clear()

    def test_a_packed_cell_reads_as_its_folder_did(self):
        v = self.stamped("t/v", [game(s, "A" if s % 4 else "B", longest=round(0.3 + s / 10, 1)) for s in range(1, 9)], weights="Approach=0.9")
        c = self.stamped("t/c", [game(s, "A" if s % 2 else "B") for s in range(1, 9)])
        self.stamped("t/c", [game(s, "B" if s % 3 else "A", 2) for s in range(1, 9)], army="orcs", other="dwarves")       # a second chunk, of other armies
        for name, (marker, approach) in {"p1": ("60/87", "0.9"), "p2": ("60/87", "0.4"), "p3": ("135/195", "0.9"), "p4": ("135/195", "0.4")}.items():
            self.stamped(f"s/{name}", [game(n + 1, w) for n, w in enumerate("AAAB" if name < "p3" else "ABBB")], weights=f"Marker={marker},Approach={approach}")
        rows = lambda: [lab.row("Approach 0.9", [f"{v}:{c}"]), lab.row("less", [v], [c + "@" + ARMY]), lab.row("from B", [c + "/B@dwarves"]), lab.row(None, (), screen=("s/p", "Marker"))]
        folder, games = rows(), {k: dict(g) for k, g in lab.games(c).items()}
        self.assertEqual(self.said(lab.pack, ["t", "s/p1", "s/p2", "s/p3", "s/p4"]), ("packed 6 cells, 40 games; 0 were packed already", 0))
        self.forget("t", "s")
        self.assertEqual((lab.games(c), rows()), (games, folder))
        self.assertEqual([lab.meta_of(c + "/B")[k] for k in ("code", "weights", "seeds", "games", "code_from")], [self.first, "-", "1..8", "16", "stamp"])
        self.assertEqual(lab.meta_of(v)["weights"], "Approach=0.9")
        self.assertEqual(lab.screened("s/p", "Marker")[0], ["s/p3", "s/p4"])
        log = os.path.join(self.home, "log.md")
        lab.write(log, "\n".join(folder) + "\n| Played elsewhere | 1234abcd | 1..8 | 8 | +1.0 ±1.0 | +1.96 | `gone/cell` |\n")
        out, status = self.said(lab.verify, log)
        self.assertEqual((status, out.splitlines()), (0, ["4 rows agree with the games, 0 differ, 1 have no games on this machine", "6 packed cells are whole, 0 are not",
                                                      "1 builds' code is what their cells were played on, 0 are not, 0 start from a commit this clone has not got"]))
        self.assertEqual(raw(os.path.join(lab.GAMES, "t.tsv.gz"))[4:8], b"\0\0\0\0")                 # the table does not carry the hour it was written

    def test_only_a_whole_cell_of_a_known_commit_is_packed(self):
        c = self.cell("t/c", [game(1, "A"), game(2, "B")])                                           # as the lab before stamps left one
        with self.assertRaises(SystemExit) as e: lab.pack([c])
        self.assertIn("--code", str(e.exception))
        with self.assertRaises(SystemExit): lab.pack([c], "0123abcd")                                  # no commit of this repository
        dirty = self.cell("t/d", [game(1, "A")], meta=f"a=medium b=medium weights=- armies=mirror code={self.first}+12ab34")
        with self.assertRaises(SystemExit) as e: lab.pack([dirty])
        self.assertIn("uncommitted", str(e.exception))
        other = self.cell("t/o", [game(1, "A")], meta=f"a=medium b=medium weights=- armies=mirror code={self.first} sources=000000000000")
        with self.assertRaises(SystemExit) as e: lab.pack([other])                                    # its stamp is of other sources than the commit it names
        self.assertIn("sources", str(e.exception))
        chunk = os.path.join(lab.cell_dir(c), f"{ARMY}__{ARMY}__1-2.txt")
        closed = lab.text(chunk)
        lab.write(chunk, game(1, "A"))                                                               # a chunk that stopped
        with self.assertRaises(SystemExit) as e: lab.pack([c], self.first)
        self.assertIn("not played to its end", str(e.exception))
        lab.write(chunk, closed)
        lab.write(os.path.join(lab.cell_dir(c), "jobs"), f"/out/{ARMY}__{ARMY}__1-2.txt x\n/out/{ARMY}__{ARMY}__3-4.txt x\n")    # and one that never began
        with self.assertRaises(SystemExit) as e: lab.pack([c], self.first)
        self.assertIn("--partial", str(e.exception))
        for none in ("none/such", "nothing"):
            with self.assertRaises(SystemExit): lab.pack([none], self.first)
        self.assertFalse(os.path.exists(lab.GAMES))
        self.assertEqual(self.said(lab.pack, [c], self.first, True), ("packed 1 cells, 2 games; 0 were packed already", 0))     # packed as it is, when told to
        lab.write(chunk, game(1, "A"))
        with self.assertRaises(SystemExit) as e: lab.pack([c], self.first, True)                      # a chunk that stopped is packed under no flag
        self.assertIn("not played to its end", str(e.exception))
        lab.write(chunk, closed)
        self.assertEqual([lab.meta_of(c)[k] for k in ("code", "code_from", "sources", "env")], [self.first, "notes", lab.fingerprint(self.tree, base=self.first), "-"])
        stale = self.cell("t/stale", [game(1, "A"), game(2, "B")])                                   # games of code nobody can name are kept as they are
        self.assertEqual(self.said(lab.pack, [stale], "unknown")[1], 0)
        self.assertEqual([lab.meta_of(stale)[k] for k in ("code", "sources")], ["unknown", "?"])
        self.assertEqual(self.said(lab.verify_packed), ("2 packed cells are whole, 0 are not\n1 builds' code is what their cells were played on, 0 are not, 0 start from a commit this clone has not got", False))
        was, lab.built, lab.run = (lab.built, lab.run), (lambda worktree: ("abcd1234", "?")), (lambda cell: self.fail("it was played"))
        try:
            with self.assertRaises(SystemExit) as e: lab.again(argparse.Namespace(cell=stale, seeds="1..2", chunk=40, worktree=self.tree))     # and never played again
            self.assertIn("does not say what code", str(e.exception))
        finally: lab.built, lab.run = was

    def test_packed_games_are_not_rewritten_nor_played_over(self):
        c = self.stamped("t/c", [game(1, "A"), game(2, "B")])
        self.said(lab.pack, [c])
        table, cells = os.path.join(lab.GAMES, "t.tsv.gz"), os.path.join(lab.GAMES, "cells.tsv")
        first = raw(table), raw(cells)
        self.assertEqual(self.said(lab.pack, ["t"])[0], "packed 0 cells, 2 games; 1 were packed already")
        self.assertEqual((raw(table), raw(cells)), first)
        self.stamped("t/d", [game(1, "B"), game(2, "B")])                                            # one more cell in the experiment
        self.assertEqual(self.said(lab.pack, ["t"])[0], "packed 1 cells, 4 games; 1 were packed already")
        self.assertEqual(sorted(lab.packed()), ["t/c", "t/d"])
        chunk = os.path.join(lab.cell_dir(c), f"{ARMY}__{ARMY}__1-2.txt")
        lab.write(chunk, lab.text(chunk).replace("A (medium) by 1", "B (medium) by 1", 1))           # other games under a packed name
        with self.assertRaises(SystemExit) as e: lab.pack([c])
        self.assertIn("not rewritten", str(e.exception))
        lab.cache.clear()
        self.assertEqual(lab.games(c)[ARMY, ARMY, 1]["score"], 1)                                    # what is packed is what is read
        with self.assertRaises(SystemExit) as e: lab.run(argparse.Namespace(cell=c, a="medium", b="medium", weights=None, armies="mirror", seeds="3..4", chunk=40, worktree=self.tree))
        self.assertIn("not played over", str(e.exception))
        self.assertRegex(lab.meta_of(c)["hash"], r"^[0-9a-f]{12}$")
        self.assertNotEqual(lab.meta_of(c)["hash"], lab.meta_of("t/d")["hash"])
        setups = lab.text(cells)
        lab.write(cells, setups.replace("\t1..2\t2\t", "\t1..3\t3\t", 1))                         # a set-up that says more than its table holds
        lab.packs.clear()
        out, status = self.said(lab.verify_packed)
        self.assertEqual((status, out.splitlines()[-2]), (True, "1 packed cells are whole, 1 are not"))
        lab.write(cells, setups)
        with gzip.open(table, "rt", encoding="utf-8") as f: games = f.read()
        with gzip.open(table, "wt", encoding="utf-8") as f: f.write(games.replace("\tA\t1\t", "\tB\t1\t", 1))    # a game that changed: as many games, on the same seeds
        lab.packs.clear()
        out, status = self.said(lab.verify_packed)
        self.assertEqual((status, out.splitlines()[-2]), (True, "1 packed cells are whole, 1 are not"))
        self.assertIn("hash", out.splitlines()[0])
        with gzip.open(table, "wt", encoding="utf-8") as f: f.write(games)
        lab.packs.clear()
        self.assertEqual(self.said(lab.verify_packed)[1], False)
        replay = self.stamped("again/t.c", [game(1, "A"), game(2, "B")])                             # a cell played again is not packed: it could not be played again after
        for cells_named in ([replay], ["again"]):
            with self.assertRaises(SystemExit) as e: lab.pack(cells_named)
            self.assertIn("not packed", str(e.exception))
        self.assertNotIn("again/t.c", lab.packed())
        lab.write(cells, "\n".join(l for l in lab.text(cells).splitlines() if not l.startswith("t/c\t")) + "\n")   # and games with no set-up
        lab.packs.clear()
        out, status = self.said(lab.verify_packed)
        self.assertEqual((status, out.splitlines()[0]), (True, "t/c: games in a table, and no set-up in cells.tsv"))

    def test_a_build_main_has_not_got_is_kept_as_a_patch_that_gives_its_code_back(self):
        self.git("checkout", "-q", "-b", "try")
        for path, content in {"ai/Weights.cs": "a\nPatience = 1\n", "tests/WeightsTests.cs": "t\n", "README.md": "b\n", "scripts/lab.py": "mine\n", "ai/AGENTS.md": "doc\n"}.items():
            self.write(path, content)
        tried = self.commit("Patience, a weight for waiting")
        sources, base, path = lab.fingerprint(self.tree, base=tried), self.git("rev-parse", self.first), os.path.join(lab.CODE, tried + ".patch")
        c = self.stamped("t/c", [game(1, "A"), game(2, "B")], weights="Patience=1", code=tried)
        self.assertIn(f"wrote code/{tried}.patch: {tried} on {self.first}, sources {sources}", self.said(lab.pack, [c])[0])
        patch = lab.text(path)
        self.assertIn("  Patience, a weight for waiting\n", patch.split("diff --git")[0])
        self.assertEqual(sorted(re.findall(r"^diff --git a/(\S+)", patch, re.M)), ["ai/Weights.cs", "tests/WeightsTests.cs"])     # the game and its tests: no documents, no scripts
        self.assertEqual((lab.patch_of(tried), lab.sources_of(tried)), (dict(path=path, base=base, sources=sources), sources))
        self.git("checkout", "-q", "main")
        self.git("branch", "-q", "-D", "try")                                                        # the branch may go: the patch holds its code
        last = "1 builds' code is what their cells were played on, 0 are not, 0 start from a commit this clone has not got"
        self.assertEqual(self.said(lab.verify_packed), ("1 packed cells are whole, 0 are not\n" + last, False))
        there = os.path.join(self.home, "there")                                                     # a folder that is not there yet becomes a worktree with the code
        self.assertEqual((self.said(lab.put, tried, there)[1], lab.fingerprint(there), lab.text(os.path.join(there, "ai", "Weights.cs"))), (0, sources, "a\nPatience = 1\n"))
        self.assertEqual(self.said(lab.put, tried, there)[1], 0)                                     # asked twice, it is there already
        os.makedirs(os.path.dirname(os.path.join(there, lab.STAMP)))
        lab.write(os.path.join(there, lab.STAMP), f"built {sources}\n")
        self.assertRegex(lab.code_of(there), rf"^{self.first}\+[0-9a-f]{{6}}$")                      # to git it is the first commit with changes
        self.assertEqual(lab.built(there), (tried, sources))                                         # the lab calls its build by the code's name
        more = self.cell("t/more", [game(3, "A"), game(4, "B")], meta=f"a=medium b=medium weights=Patience=1 armies=mirror env=- code={tried} sources={sources}")
        self.assertEqual(self.said(lab.pack, [more])[0], "packed 1 cells, 2 games; 0 were packed already")   # so more cells of it are packed, with no patch written
        self.assertEqual(os.listdir(lab.CODE), [tried + ".patch"])
        lab.write(os.path.join(there, "ai", "Weights.cs"), "a\nPatience = 3\n")                      # changed again, it is no code the lab knows
        self.assertIn("+", lab.name_of(there, lab.fingerprint(there)))
        lab.write(os.path.join(there, "ai", "Weights.cs"), "a\nPatience = 1\n")
        self.assertEqual(lab.fingerprint(self.tree), lab.fingerprint(self.tree, base=self.first))   # and the lab's own folder was left alone
        on = os.path.join(self.home, "on")                                                           # a code main has is its commit
        self.assertEqual((self.said(lab.put, self.first, on)[1], lab.fingerprint(on)), (0, lab.fingerprint(self.tree, base=self.first)))
        with self.assertRaises(SystemExit): lab.put("0123abcd", os.path.join(self.home, "no"))       # a code nobody has
        self.write("ai/Weights.cs", "z\n")
        self.commit("main moves on")
        with self.assertRaises(SystemExit) as e: lab.put(tried, self.tree)                           # a worktree elsewhere than where the code grew from
        self.assertIn("is not at", str(e.exception))
        lab.write(path, patch.replace("+Patience = 1", "+Patience = 2"))                             # a patch that was changed is told
        out, status = self.said(lab.verify_packed)
        self.assertEqual((status, out.splitlines()[-1]), (True, last.replace("1 builds", "0 builds").replace("0 are not", "1 are not")))
        lab.write(path, patch.replace("base " + base, "base " + "0" * 40))                           # one that starts where this clone has not been is passed over
        out, status = self.said(lab.verify_packed)
        self.assertEqual((status, out.splitlines()[-1]), (False, last.replace("1 builds", "0 builds").replace("0 start", "1 start")))
        os.remove(path)                                                                              # and a build with neither a patch nor a place on main is told
        self.assertEqual(self.said(lab.verify_packed)[1], True)

    def test_a_cell_is_played_again_only_on_its_own_code_and_switches(self):
        c = self.stamped("t/c", [game(1, "A"), game(2, "B")], weights="Approach=0.9")
        self.said(lab.pack, [c])
        sources, played, was = lab.fingerprint(self.tree), [], (lab.built, lab.run, lab.compare)
        a = argparse.Namespace(cell=c, seeds="1..2", chunk=40, worktree=self.tree)
        try:
            lab.run = lambda cell: played.append(vars(cell)) or 0
            lab.compare = lambda cell, other: played.append((cell, other)) or 0
            lab.built = lambda worktree: ("abcd1234", "0" * 12)
            with self.assertRaises(SystemExit) as e: lab.again(a)                                    # another build than the cell's
            self.assertIn(f"`ai-lab code {self.first} DIR`", str(e.exception))
            lab.built = lambda worktree: ("ffff0000", sources)                                       # the same sources under another commit will do
            os.environ["TABLETOP_AI_TRACE"] = "1"
            try:
                with self.assertRaises(SystemExit) as e: lab.again(a)                                # a switch the cell was not played with
                self.assertIn("TABLETOP_AI_TRACE=1", str(e.exception))
            finally: del os.environ["TABLETOP_AI_TRACE"]
            self.assertEqual(lab.again(a), 0)
            self.assertEqual(played, [dict(cell="again/t.c", a="medium", b="medium", weights="Approach=0.9", armies="mirror", seeds="1..2", chunk=40, worktree=self.tree), ("again/t.c", "t/c")])
            with self.assertRaises(SystemExit): lab.again(argparse.Namespace(cell="none/such", seeds="1..2", chunk=40, worktree=self.tree))
        finally: lab.built, lab.run, lab.compare = was

    def test_a_cell_says_the_switches_and_the_sources_it_was_played_with(self):
        was, env = (lab.built, lab.docker), {k: os.environ.pop(k) for k in list(os.environ) if k.startswith("TABLETOP_AI_")}
        a = argparse.Namespace(cell="t/new", a="medium", b="first", weights="Approach=0.9", armies="mirror", seeds="1..2", chunk=40, worktree=self.tree)
        try:
            lab.built, lab.docker = (lambda worktree: ("abcd1234", "0123456789ab")), (lambda *args, **more: 0)
            self.assertEqual(lab.switches(), "-")
            os.environ["TABLETOP_AI_TRACE"], os.environ["TABLETOP_AI_DEPTH"] = "/out/trace", "2"
            self.assertEqual(self.said(lab.run, a)[1], 1)                                             # nothing was played: the container is not there
            self.assertEqual(lab.text(os.path.join(lab.cell_dir("t/new"), "cell.txt")),
                             "a=medium b=first weights=Approach=0.9 armies=mirror env=TABLETOP_AI_DEPTH=2,TABLETOP_AI_TRACE=/out/trace code=abcd1234 sources=0123456789ab\n")
            self.assertEqual(lab.meta_of("t/new")["env"], "TABLETOP_AI_DEPTH=2,TABLETOP_AI_TRACE=/out/trace")
            os.environ["TABLETOP_AI_TRACE"] = "two words"
            with self.assertRaises(SystemExit): lab.run(a)                                            # a switch that would not stay one word
        finally:
            lab.built, lab.docker = was
            for k in [k for k in os.environ if k.startswith("TABLETOP_AI_")]: del os.environ[k]
            os.environ.update(env)


if __name__ == "__main__":
    unittest.main()
