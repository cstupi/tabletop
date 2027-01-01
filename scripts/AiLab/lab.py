#!/usr/bin/env python3
"""The AI lab: paired AI-against-AI games through `sim computer`, and the numbers the experiment log quotes.
AGENTS.md beside this file has the method; experiments.md is the log.

  ai-lab build [--worktree DIR]             build sim in the .NET SDK container and stamp the build with the commit it is of
  ai-lab test  [--worktree DIR] [FILTER]    the AI's unit tests, in the same container
  ai-lab run CELL --a L --b L [--weights W=N,..] [--armies SET] --seeds F..T [--chunk N] [--worktree DIR]
                                            play a cell's games; finished chunks are skipped
  ai-lab report CELL [CONTROL]              a cell's games, and its score against a control cell on the same seeds
  ai-lab row LABEL CELL.. [--minus CELL..]  one row of the log, the cells pooled
  ai-lab row LABEL --screen PREFIX WEIGHT   one row of the log, a weight's effect over a screen's cells
  ai-lab screen PREFIX                      every two-level weight's effect over the cells that start with PREFIX
  ai-lab verify [LOG]                       check that the log says how to play each row again, recompute the rows whose games are here,
                                            and check the packed games and code
  ai-lab same CELL OTHER                    are two cells the same games?
  ai-lab pack CELL|EXP.. [--code CODE] [--partial]
                                            the cells' games and set-ups into games/, and their code into code/ when main has not got it
  ai-lab patch CODE..                       builds' code into code/, when main has not got it
  ai-lab code CODE DIR                      a kept build's code in a worktree: at its commit, or its patch on the commit it grew from
  ai-lab again CELL --seeds F..T [--trace] [--worktree DIR]
                                            play some of a cell's seeds once more, and say whether the games are the same;
                                            --trace also writes down how each activation was decided

A cell is EXP/NAME: one set-up (players, A's weights, armies, the build's code) over a seed range. A is the side under test.
Where a row names cells, CELL is read as A's score less a half, CELL:CONTROL adjusts it by a control cell of like players on the
same seeds, CELL/B reads a cell from B's side, and CELL@ARMY only the games where the side read brings that army.
"""
import argparse, collections, glob, gzip, hashlib, math, os, re, shlex, shutil, subprocess, sys, tempfile

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
LAB = os.environ.get("LAB_HOME") or os.path.join(REPO, ".lab")
RESULTS = os.path.join(LAB, "results")
# The log's games and code, in the repository: a table of games for each experiment and cells.tsv, the cells' set-ups; and a patch for
# each build whose code main has not got.
GAMES = os.path.join(HERE, "games")
CODE = os.path.join(HERE, "code")
COLUMNS = ["cell", "army_a", "army_b", "seed", "status", "rounds", "winner", "margin", "commands", "refused", "fallbacks", "longest", "other"]
SETUP = ["cell", "a", "b", "weights", "armies", "env", "code", "sources", "code_from", "seeds", "games", "hash"]
IMAGE = os.environ.get("LAB_IMAGE", "mcr.microsoft.com/dotnet/sdk:10.0")
SLOT = "-lab"
# `sim computer` writes how each activation was decided to the files this variable names. It changes no game, so it is no part of a cell's
# set-up: `again --trace` sets it, to files beside the games it plays again.
TRACE, TRACES = "TABLETOP_AI_TRACE", "trace."
DLL = f"/src/sim/bin/{SLOT}/Release/net10.0/Tabletop.Sim.dll"
STAMP = os.path.join("sim", "bin", SLOT, "lab-code.txt")
# What a build of sim is made of (test_lab.py checks it against the project files): a change under these since the commit is part
# of the code a cell is stamped with. The folders' documents are not.
SOURCES = ["ai", "libs", "server", "sim", "client/content/builtin/tables", "tests/Tabletop.Management.Tests/Fixtures",
           "Directory.Build.props", "global.json", ":(exclude,glob)**/*.md"]
# The AI's own armies (ai/Armies/), by game.
ARMIES = {"gf": ["battle-brothers", "orc-marauders", "dark-elf-raiders", "alien-hives", "robot-legions"],
          "aof": ["human-empire", "orcs", "chivalrous-kingdoms", "shadow-stalkers", "dwarves"]}
# The same factions at the large size: 2,000 points, and 1,500 in Age of Fantasy.
ARMIES |= {"gf-large": [f"{n}-2000" for n in ARMIES["gf"]], "aof-large": [f"{n}-1500" for n in ARMIES["aof"]]}
SETS = {"mirror": ("gf", False), "cross": ("gf", True), "aof": ("aof", False), "aof-cross": ("aof", True),
        "large": ("gf-large", False), "large-cross": ("gf-large", True), "aof-large": ("aof-large", False), "aof-large-cross": ("aof-large", True)}
# The AI's time limits, 10 s an activation and 0.4 s any other answer, as the sim's lines round them.
LIMIT_ACTIVATION, LIMIT_OTHER = 9.9, 0.39
LINE = re.compile(r"(ended|FAIL )\s+seed (\d+)\s+round (\d+)\s+(A|B|draw).*? by (\d+)\s+(\d+) commands\s+(\d+) refused\s+(\d+) fallbacks\s+"
                  r"longest activation ([\d.]+) s, other ([\d.]+) s")
CELL = re.compile(r"(\w[\w.-]*)/(\w[\w.-]*)(/B)?(?:@([\w-]+))?")
ROW = re.compile(r"^\| (.+?) \| (.+?) \| (.+?) \| ([\d,]+) \| ([+-][\d.]+ ±[\d.]+) \| ([+-][\d.]+) \| `(.+)` \|$")


def text(path):
    with open(path, encoding="utf-8") as f: return f.read()


def write(path, content):
    with open(path, "w", encoding="utf-8") as f: f.write(content)


def ask(*args):
    """What Docker answers, or nothing."""
    try: return subprocess.run(["docker", *args], capture_output=True, text=True).stdout.strip()
    except OSError: return ""


def emulated():
    """The image's architecture when it is not the machine's: Docker runs such an image all the same, several times slower."""
    image, machine = ask("image", "inspect", IMAGE, "--format", "{{.Architecture}}"), ask("version", "--format", "{{.Server.Arch}}")
    return image if image and machine and image != machine else None


def processors():
    """How many processors Docker has, or None when it does not say."""
    n = ask("info", "--format", "{{.NCPU}}")
    return int(n) if n.isdigit() and int(n) > 0 else None


def slots():
    """Games at once: LAB_SLOTS or 8, and no more than there are processors, since a game takes one and a slower game runs into its time limits."""
    wanted = int(os.environ.get("LAB_SLOTS") or 8)
    return max(1, min(wanted, processors() or wanted))


def docker(worktree, command, cpus, readonly=False, extra=()):
    other = emulated()
    if other:
        sys.exit(f"{IMAGE} is here for {other}, which this machine would emulate: games would take several times as long and run into the AI's time "
                 f"limits. Name an image of the machine's own kind in LAB_IMAGE, or pull this one again for it.")
    os.makedirs(os.path.join(LAB, "nuget"), exist_ok=True)
    args = ["docker", "run", "--rm", "--cpus", str(min(cpus, processors() or cpus)), "-v", f"{worktree}:/src" + (":ro" if readonly else ""),
            "-v", f"{LAB}/nuget:/root/.nuget/packages", "-v", f"{HERE}:/lab:ro", "-v", "tabletop-ai-lab-locks:/locks",
            "-w", "/src", "-e", f"TabletopBuildSlot={SLOT}", "-e", "DOTNET_NOLOGO=1", "-e", "DOTNET_CLI_TELEMETRY_OPTOUT=1", *extra,
            # A host variable named TABLETOP_AI_* reaches the games, for a switch an experiment adds. The trace is the lab's own to set.
            *[x for k, v in os.environ.items() if k.startswith("TABLETOP_AI_") and k != TRACE for x in ("-e", f"{k}={v}")], IMAGE, "sh", "-c", command]
    return subprocess.call(args)


def quietly(command, lines):
    """A shell line that runs the command, shows only the end of what it wrote, and keeps its exit status."""
    return f"{command} > /tmp/lab.log 2>&1; status=$?; tail -n {lines} /tmp/lab.log; exit $status"


def git(worktree, *args, env=None, input=None, raw=False):
    """What git answers in the worktree, or None when it fails. `raw` gives bytes, as a patch must stay."""
    try:
        out = subprocess.run(["git", "-C", worktree, *args], capture_output=True, check=True, env=env, input=input.encode() if input is not None else None).stdout
        return out if raw else out.decode("utf-8")
    except (OSError, subprocess.CalledProcessError, UnicodeDecodeError): return None


def looking():
    """An environment in which `git status` only reads: it would otherwise write the checkout's index afresh, as `git diff` would without
    the setting code_of gives it."""
    return dict(os.environ, GIT_OPTIONAL_LOCKS="0")


def code_of(worktree):
    """The commit a worktree's game code is at, and a hash of what differs from it when something does."""
    head = git(worktree, "rev-parse", "--short=8", "HEAD")
    if head is None: return "unknown"
    changed = git(worktree, "status", "--porcelain", "--untracked-files=all", "--", *SOURCES, env=looking()) or ""
    if not changed.strip(): return head.strip()
    h = hashlib.sha1((git(worktree, "-c", "diff.autoRefreshIndex=false", "diff", "HEAD", "--binary", "--", *SOURCES) or "").encode())
    for line in changed.splitlines():
        if not line.startswith("??"): continue
        h.update(line.encode())
        path = os.path.join(worktree, line[3:].strip('"'))
        if os.path.isfile(path):
            with open(path, "rb") as f: h.update(f.read())
    return f"{head.strip()}+{h.hexdigest()[:6]}"


def name_of(worktree, sources):
    """What a worktree's code goes by. The commit of main it grew from, when it has that commit's sources: a branch that changes nothing
    a build reads plays main's code. Else the build of code/ whose patch gives these sources, so more cells of a build that main has
    not got can be played and packed from any clone. Else its own commit, with `+` when the folder differs from it."""
    ref = main_of()
    base = (git(worktree, "merge-base", "HEAD", ref) or "").strip() if ref else ""
    if base and fingerprint(worktree, base=base) == sources: return (git(worktree, "rev-parse", "--short=8", base) or base[:8]).strip()
    for path in sorted(glob.glob(os.path.join(CODE, "*.patch"))):
        name = os.path.basename(path)[:-6]
        if patch_of(name)["sources"] == sources: return name
    return code_of(worktree)


def fingerprint(worktree, base=None, patch=None):
    """A hash of what a build of sim reads: the worktree's files as they are, or those of commit `base`, with `patch` put on them when one is
    given. Two builds with one fingerprint are of the same game code, whatever commit it sits in. None when git cannot tell."""
    objects, top = git(worktree, "rev-parse", "--path-format=absolute", "--git-path", "objects"), git(worktree, "rev-parse", "--show-toplevel")
    # Only the top of a checkout: in a folder inside one, the paths below would name nothing.
    if objects is None or top is None or os.path.realpath(top.strip()) != os.path.realpath(worktree): return None
    with tempfile.TemporaryDirectory() as tmp:
        # An index and an object store of its own, over the repository's: nothing is left in either.
        os.mkdir(os.path.join(tmp, "objects"))
        env = dict(os.environ, GIT_INDEX_FILE=os.path.join(tmp, "index"), GIT_OBJECT_DIRECTORY=os.path.join(tmp, "objects"), GIT_ALTERNATE_OBJECT_DIRECTORIES=objects.strip())
        if git(worktree, "read-tree", (base or "HEAD") + "^{commit}", env=env) is None: return None
        if base is None:
            changed = git(worktree, "status", "--porcelain", "-z", "--no-renames", "--untracked-files=all", "--", *SOURCES, env=looking())
            if changed is None: return None
            paths = [entry[3:] for entry in changed.split("\0") if entry]
            if paths and git(worktree, "update-index", "--add", "--remove", "-z", "--stdin", env=env, input="\0".join(paths) + "\0") is None: return None
        if patch is not None and has_diff(patch) and git(worktree, "apply", "--cached", "--whitespace=nowarn", os.path.abspath(patch), env=env) is None: return None
        listed = git(worktree, "ls-files", "-s", "-z", "--", *SOURCES, env=env)
    files = sorted(f"{entry.split()[1]} {entry.split(chr(9), 1)[1]}" for entry in (listed or "").split("\0") if entry)
    return hashlib.sha256("\n".join(files).encode()).hexdigest()[:12] if files else None


def has_diff(patch):
    with open(patch, "rb") as f: return b"\ndiff --git " in f.read()


def sources_in(worktree):
    """The fingerprint of the code in a worktree, which the lab must be able to take before it builds or plays it."""
    return fingerprint(worktree) or sys.exit(f"{worktree} is not the top of a git checkout with the game's code in it, so the lab cannot say what code it is")


def build(worktree):
    sources = sources_in(worktree)
    code, stamp = name_of(worktree, sources), os.path.join(worktree, STAMP)
    if os.path.exists(stamp): os.remove(stamp)
    # The stamp goes on only when this build succeeded: after one that failed, the files of the build before are still there.
    status = docker(worktree, quietly("dotnet build sim -c Release -v q", 5), 6)
    if status == 0:
        write(stamp, f"{code} {sources}\n")
        print(f"built {code}, sources {sources}")
    return status


def built(worktree):
    """The commit and the fingerprint of the code the worktree's build is of; a run is refused when that is not the code there now."""
    stamp = os.path.join(worktree, STAMP)
    if not os.path.exists(stamp): sys.exit(f"no stamped build in {worktree}: run `ai-lab build` there first")
    was, now = text(stamp).split(), sources_in(worktree)
    code = name_of(worktree, now)
    if len(was) != 2 or was[1] != now:
        sys.exit(f"the build in {worktree} is of {' sources '.join(was) or 'nothing'} and the code is now {code} sources {now}: run `ai-lab build` there again")
    return code, now


def pairs_of(armies):
    if armies in SETS:
        names, unlike = ARMIES[SETS[armies][0]], SETS[armies][1]
        return [(a, b) for a in names for b in names if (a != b) == unlike]
    pairs = [tuple(p.split(":")) for p in armies.split(",")]
    if any(len(p) != 2 or not all(p) for p in pairs): sys.exit(f"{armies or 'no armies'}: armies are one of {', '.join(SETS)}, or pairs as in orcs:dwarves,dwarves:orcs")
    return pairs


def parts(cell):
    """A cell's folder, whether it is read from B's side (EXP/NAME/B), and the army the side read must bring (@ARMY), if any."""
    m = CELL.fullmatch(cell)
    if not m: sys.exit(f"{cell}: a cell is EXP/NAME, of letters, digits, dots and dashes")
    return os.path.join(RESULTS, m[1], m[2]), bool(m[3]), m[4]


def cell_dir(cell): return parts(cell)[0]


def plain(cell):
    """EXP/NAME, however the cell is read."""
    m = CELL.fullmatch(cell)
    if not m: sys.exit(f"{cell}: a cell is EXP/NAME, of letters, digits, dots and dashes")
    return f"{m[1]}/{m[2]}"


packs = {}


def packed():
    """The cells in games/ and their set-ups, as `pack` wrote them to cells.tsv."""
    if "" not in packs:
        path = os.path.join(GAMES, "cells.tsv")
        lines = text(path).splitlines() if os.path.exists(path) else []
        packs[""] = {r["cell"]: r for r in (dict(zip(lines[0].split("\t"), l.split("\t"))) for l in lines[1:])}
    return packs[""]


def table(exp):
    """An experiment's packed games: a cell's name in it -> its games."""
    if exp not in packs:
        cells, path = collections.defaultdict(dict), os.path.join(GAMES, exp + ".tsv.gz")
        if os.path.exists(path):
            with gzip.open(path, "rt", encoding="utf-8") as f:
                next(f)
                for l in f:
                    name, mine, theirs, seed, *words = l.rstrip("\n").split("\t")
                    cells[name][mine, theirs, int(seed)] = game_of(*words)
        packs[exp] = cells
    return packs[exp]


def local_meta(cell):
    path = os.path.join(cell_dir(cell), "cell.txt")
    return dict(x.split("=", 1) for x in text(path).split() if "=" in x) if os.path.exists(path) else {}


def meta_of(cell):
    """A cell's set-up: the packed one when the cell is in games/, else its folder's."""
    return packed().get(plain(cell)) or local_meta(cell)


def known(cell):
    return plain(cell) in packed() or os.path.isdir(cell_dir(cell))


def cells_under(prefix):
    """The cells whose name starts with the prefix, packed or in the results folder."""
    exp, _, start = prefix.partition("/")
    here = {f"{exp}/{os.path.basename(d)}" for d in glob.glob(os.path.join(RESULTS, exp, start + "*")) if os.path.isdir(d)}
    return sorted(here | {c for c in packed() if c.startswith(f"{exp}/{start}")})


def switches():
    """The host's TABLETOP_AI_* variables, which reach the games: part of a cell's set-up. The trace is not one of them."""
    return ",".join(f"{k}={v}" for k, v in sorted(os.environ.items()) if k.startswith("TABLETOP_AI_") and k != TRACE) or "-"


def run(a):
    out = cell_dir(a.cell)
    if os.environ.get(TRACE): sys.exit(f"{TRACE} is the lab's to set: `ai-lab again CELL --seeds F..T --trace` writes the traces of a cell's games beside those it plays again")
    if parts(a.cell)[1:] != (False, None): sys.exit(f"{a.cell}: a cell to play is EXP/NAME alone")
    if plain(a.cell) in packed(): sys.exit(f"{a.cell} is among the log's games (games/), which are not played over: play new seeds into a new cell and pool the two in a row")
    if not re.fullmatch(r"\d+\.\.\d+", a.seeds): sys.exit(f"{a.seeds}: seeds are FROM..TO")
    for word in (a.a, a.b, a.weights or "-", a.armies, switches()):          # the first four go to job.sh as words of a line, and all to cell.txt
        if not re.fullmatch(r"[\w=,./:-]+", word): sys.exit(f"{word}: not a player, weights, armies or switches the lab can pass on")
    lo, hi = (int(x) for x in a.seeds.split(".."))
    code, sources = built(a.worktree)
    meta = f"a={a.a} b={a.b} weights={a.weights or '-'} armies={a.armies} env={switches()} code={code} sources={sources}\n"
    path = os.path.join(out, "cell.txt")
    if os.path.exists(path) and text(path) != meta: sys.exit(f"{a.cell} holds another set-up: {text(path).strip()}")
    os.makedirs(out, exist_ok=True)
    write(path, meta)
    jobs = []
    for mine, theirs in pairs_of(a.armies):
        s = lo
        while s <= hi:
            e = min(hi, s + a.chunk - 1)
            jobs.append(f"/out/{mine}__{theirs}__{s}-{e}.txt {DLL} {a.a} {a.b} {mine} {theirs} {s} {e} {a.weights or '-'}")
            s = e + 1
    write(os.path.join(out, "jobs"), "\n".join(jobs) + "\n")
    # One game a process at a time; the slots in job.sh hold every run on the machine to one budget.
    n = slots()
    status = docker(a.worktree, f"xargs -P {n} -L 1 sh /lab/job.sh < /out/jobs", n, readonly=True,
                    extra=["-v", f"{out}:/out", "-e", "DOTNET_PROCESSOR_COUNT=2", "-e", f"LAB_SLOTS={n}", "-e", f"LAB_CELL={os.path.relpath(out, RESULTS)}",
                           *(["-e", f"{TRACE}=/out/{TRACES}"] if getattr(a, "trace", False) else [])])
    done = sum(finished(os.path.join(out, os.path.basename(j.split()[0]))) for j in jobs)
    print(f"{a.cell}: {done} of {len(jobs)} chunks played" + (f"; the container left with {status}" if status else ""))
    report_one(a.cell)
    return 0 if status == 0 and done == len(jobs) else 1


def finished(chunk):
    """A chunk is played when the sim's closing line is in it, as job.sh tells too."""
    return os.path.exists(chunk) and " ended; A " in text(chunk)


def game_of(status, rounds, winner, margin, commands, refused, fallbacks, longest, other):
    """A game from the words of the sim's line, which `words` keeps as they were written."""
    sign = {"A": 1, "B": -1, "draw": 0}[winner]
    g = dict(ok=status == "ended", score=(sign + 1) / 2, margin=sign * int(margin), rounds=int(rounds), commands=int(commands), refused=int(refused),
             fallbacks=int(fallbacks), longest=float(longest), other=float(other), words=(status, rounds, winner, margin, commands, refused, fallbacks, longest, other))
    # An answer that ran into its time limit was cut short or swapped for the fallback's without being counted: such a game
    # depends on the machine's load, so it is not the game its seed gives, and no figure counts it.
    g["timed"] = g["longest"] >= LIMIT_ACTIVATION or g["other"] >= LIMIT_OTHER
    g["clean"] = g["ok"] and not g["timed"]
    return g


def read(directory):
    """(A's army, B's army, seed) -> game, from a cell's folder, without the warm-up game that job.sh plays before each chunk."""
    games = {}
    for f in sorted(glob.glob(os.path.join(directory, "*__*__*.txt"))):
        mine, theirs, span = os.path.basename(f)[:-4].split("__")
        first = int(span.split("-")[0])
        for l in text(f).splitlines():
            m = LINE.match(l)
            if m and int(m[2]) >= first: games[mine, theirs, int(m[2])] = game_of(m[1].strip(), m[3], m[4], m[5], m[6], m[7], m[8], m[9], m[10])
    return games


cache = {}


def games(cell):
    """A cell's games, from games/ when the cell is packed and else from its folder; CELL/B gives them from B's side, and CELL@ARMY only
    those where the side read brings that army."""
    if cell not in cache:
        directory, other, army = parts(cell)
        exp, name = plain(cell).split("/")
        g = table(exp)[name] if plain(cell) in packed() else read(directory)
        if other: g = {(k[1], k[0], k[2]): dict(v, score=1 - v["score"], margin=-v["margin"]) for k, v in g.items()}
        cache[cell] = {k: v for k, v in g.items() if k[0] == army} if army else g
    return cache[cell]


def mean(v):
    v = list(v)
    return sum(v) / len(v)


def slope(x, y):
    """How much of the control's luck the variant shares: the covariance of the two over the control's variance."""
    mx, my = mean(x), mean(y)
    spread = sum((q - my) ** 2 for q in y)
    return sum((p - mx) * (q - my) for p, q in zip(x, y)) / spread if spread > 0 else 0.0


def like_players(control):
    """A control's true score is a half only when both sides are the same player and the armies swap evenly between them."""
    m = meta_of(control)
    return bool(m) and m.get("a") == m.get("b") and m.get("weights") == "-" and (m.get("armies") in SETS or all(a == b for a, b in pairs_of(m.get("armies", ""))))


def score_points(cell):
    """Each clean game's score for A less a half, by seed."""
    return [(k[2], g["score"] - 0.5) for k, g in games(cell).items() if g["clean"]]


def adjusted_points(cell, control):
    """The same, less the share of the control's luck on that seed: the control's games are like players', whose true score is a half."""
    if not like_players(control): sys.exit(f"{control} is no control: it must be the same player and army on both sides, with no weights changed")
    v, c = games(cell), games(control)
    keys = [k for k in v if k in c and v[k]["clean"] and c[k]["clean"]]
    if len(keys) < 2: return []
    x, y = [v[k]["score"] for k in keys], [c[k]["score"] for k in keys]
    k = slope(x, y)
    return [(key[2], p - k * (q - 0.5) - 0.5) for key, p, q in zip(keys, x, y)]


def difference_points(cells, others):
    """The first cells' mean score less the others', game by game over the games clean in all of them."""
    sets = [games(c) for c in cells + others]
    keys = [k for k in sets[0] if all(k in s and s[k]["clean"] for s in sets)]
    return [(k[2], mean(s[k]["score"] for s in sets[:len(cells)]) - mean(s[k]["score"] for s in sets[len(cells):])) for k in keys]


def points_of(cells, minus=()):
    if minus: return difference_points(list(cells), list(minus))
    if any(c.count(":") > 1 for c in cells): sys.exit("a cell takes one control: CELL:CONTROL")
    return [p for c in cells for p in (adjusted_points(*c.split(":")) if ":" in c else score_points(c))]


def played(cells, minus=()):
    """The seeds a row's games were played on, whether or not they count."""
    if minus:
        sets = [games(c) for c in list(cells) + list(minus)]
        return {k[2] for k in sets[0] if all(k in s for s in sets)}
    return {k[2] for c in cells for k in games(c.split(":")[0]) if all(k in games(o) for o in c.split(":")[1:])}


def summary(points):
    """The mean in points of score, its 95% interval and z. Games of one seed count together: they share a table, sides and dice."""
    n, est = len(points), mean(v for _, v in points)
    by = collections.defaultdict(float)
    for seed, v in points: by[seed] += v - est
    c = len(by)
    se = math.sqrt(c / (c - 1) * sum(t * t for t in by.values())) / n if c > 1 else float("nan")
    return dict(games=n, seeds=c, gain=100 * est, half=196 * se, z=est / se if se and se == se else float("nan"))


def spans(seeds):
    """3001, 3002, 3003, 4001 -> 3001..3003, 4001"""
    out, seeds = [], sorted(set(seeds))
    for s in seeds:
        if out and s == out[-1][1] + 1: out[-1][1] = s
        else: out.append([s, s])
    return ", ".join(f"{a}..{b}" if a != b else str(a) for a, b in out)


def screened(prefix, weight):
    """A screen's cells with the weight at its higher level, those with it at its lower, and the two levels."""
    levels = {}
    for cell in cells_under(prefix):
        weights = dict(p.split("=", 1) for p in meta_of(cell).get("weights", "-").split(",") if "=" in p)
        if weight in weights: levels.setdefault(weights[weight], []).append(cell)
    if len(levels) != 2: sys.exit(f"{weight} has {len(levels)} levels over {prefix}*, not two")
    low, high = sorted(levels, key=lambda v: (float(v.split("/")[0]) if re.match(r"-?[\d.]+", v) else float(v == "true")))
    return levels[high], levels[low], high, low


def row(label, cells, minus=(), screen=None, code=None):
    """One row of the log. Its last column is how to make it again."""
    if screen:
        cells, minus, high, low = screened(*screen)
        how = f"--screen {screen[0]} {screen[1]}"
        label = label or f"`{screen[1]}` {high} less {low}"
    else:
        how = " ".join(cells) + (" --minus " + " ".join(minus) if minus else "")
    points = points_of(cells, minus)
    if len(points) < 2: sys.exit(f"{label}: no games to read")
    stamps = sorted({meta_of(c).get("code", "") for part in list(cells) + list(minus) for c in part.split(":")})
    code = ", ".join(stamps) if all(stamps) else code or "?"
    s = summary(points)
    if not math.isfinite(s["z"]): sys.exit(f"{label}: too few games to tell a gain from luck")
    return f"| {label} | {code} | {spans(played(cells, minus))} | {s['games']:,} | {s['gain']:+.1f} ±{s['half']:.1f} | {s['z']:+.2f} | `{how}` |"


def screen(prefix):
    values = collections.defaultdict(set)
    for c in cells_under(prefix):
        for p in meta_of(c).get("weights", "-").split(","):
            if "=" in p: values[p.split("=", 1)[0]].add(p.split("=", 1)[1])
    rows = [row(None, (), screen=(prefix, w)) for w, v in values.items() if len(v) == 2]
    for r in sorted(rows, key=lambda r: -abs(float(ROW.match(r)[6]))): print(r)


def main_of():
    """The main the repository knows: origin's, or its own."""
    for ref in ("origin/main", "main"):
        if git(REPO, "rev-parse", "-q", "--verify", ref + "^{commit}") is not None: return ref
    return None


def on_main(code):
    ref = main_of()
    return ref is not None and git(REPO, "merge-base", "--is-ancestor", code + "^{commit}", ref) is not None


def patch_of(code):
    """A build's patch in code/, the commit it goes on and the fingerprint it gives; None when the build has no patch."""
    path = os.path.join(CODE, code + ".patch")
    if not os.path.exists(path): return None
    with open(path, "rb") as f: head = f.read().split(b"\ndiff --git ")[0].decode("utf-8", "replace")
    words = dict(l.split(" ", 1) for l in head.splitlines() if l.startswith(("base ", "sources ")))
    if set(words) != {"base", "sources"}: sys.exit(f"{path} does not say its base and its sources")
    return dict(path=path, base=words["base"].strip(), sources=words["sources"].strip())


def sources_of(code):
    """The fingerprint of a build's code: its patch's, else its commit's when the repository has it."""
    p = patch_of(code)
    return p["sources"] if p else fingerprint(REPO, base=code)


def keep(code):
    """The build's code into code/, when main has not got its commit: a patch of what the commit adds to the main it grew from, in what a
    build of sim reads and in the tests."""
    path, repo = os.path.join(CODE, code + ".patch"), REPO
    if os.path.exists(path) or on_main(code): return
    ref = main_of()
    base = (git(repo, "merge-base", code + "^{commit}", ref) or "").strip() if ref else ""
    if not base: sys.exit(f"{code} is not a commit of this repository that grew from main, and code/ has no patch of it")
    paths = [*SOURCES, "tests"]
    body = git(repo, "diff", "--no-color", "--no-ext-diff", "--binary", "--full-index", "--src-prefix=a/", "--dst-prefix=b/", base, code, "--", *paths, raw=True)
    said, sources = git(repo, "log", "--reverse", "--format=%s", f"{base}..{code}", "--", *paths), fingerprint(repo, base=code)
    if body is None or said is None or sources is None: sys.exit(f"git gave no patch of {code} on {base[:8]}")
    if b"diff --git " not in body: sys.exit(f"{code} adds nothing that a build reads to main at {base[:8]}: its cells are of {base[:8]}")
    head = (f"The AI lab's code {code}: what it adds to main at {base[:8]}, in what a build of sim reads and in the tests.\n"
            + "".join(f"  {l}\n" for l in said.splitlines()) + f"base {base}\nsources {sources}\n\n")
    os.makedirs(CODE, exist_ok=True)
    with open(path, "wb") as f: f.write(head.encode("utf-8") + body)
    if fingerprint(repo, base, path) != sources:
        os.remove(path)
        sys.exit(f"a patch of {code} on {base[:8]} does not give the code of {code}")
    print(f"wrote code/{code}.patch: {code} on {base[:8]}, sources {sources}")


def lines(games):
    return sorted((k, g["words"]) for k, g in games.items())


def digest(setup, games):
    """A hash of a cell's set-up and of its games as its table has them. cells.tsv keeps it, so a change to either shows there, in a file a
    review can read, and to `verify`."""
    said = "\t".join(setup.get(k, "") for k in SETUP[:9]) + "\n" + "".join("\t".join([k[0], k[1], str(k[2]), *words]) + "\n" for k, words in lines(games))
    return hashlib.sha256(said.encode("utf-8")).hexdigest()[:12]


def write_table(exp, cells):
    """An experiment's games as games/EXP.tsv.gz. Its bytes do not hang on the day it is written, and a table that says the same is left alone."""
    rows = ["\t".join(COLUMNS)] + ["\t".join([name, k[0], k[1], str(k[2]), *words]) for name in sorted(cells) for k, words in lines(cells[name])]
    data, path = ("\n".join(rows) + "\n").encode("utf-8"), os.path.join(GAMES, exp + ".tsv.gz")
    if os.path.exists(path):
        with gzip.open(path, "rb") as f:
            if f.read() == data: return
    with open(path, "wb") as f:
        with gzip.GzipFile(filename="", mode="wb", fileobj=f, mtime=0, compresslevel=9) as z: z.write(data)


def pack(cells, code=None, partial=False):
    """The cells' games and set-ups into games/, and the code they were played on into code/ when main has not got it. A name without a
    slash is every cell of that experiment on this machine. A cell with chunks that were never played is packed only when `partial` says so."""
    names = []
    for c in cells:
        if "/" in c: names.append(plain(c))
        else: names += [f"{c}/{os.path.basename(os.path.dirname(f))}" for f in sorted(glob.glob(os.path.join(RESULTS, c, "*", "cell.txt")))]
    if not names: sys.exit("no cells to pack")
    setups, tables, added = dict(packed()), {}, 0
    for name in dict.fromkeys(names):
        exp, short = name.split("/")
        if exp == "again": sys.exit(f"{name} is a cell played again to check another: such games are played anew each time and are not packed")
        d, meta = cell_dir(name), local_meta(name)
        if not meta: sys.exit(f"{name}: no games of it on this machine")
        jobs = os.path.join(d, "jobs")
        chunks = set(glob.glob(os.path.join(d, "*__*__*.txt"))) | {os.path.join(d, os.path.basename(j.split()[0])) for j in (text(jobs).splitlines() if os.path.exists(jobs) else []) if j.strip()}
        games, unplayed = read(d), [c for c in chunks if not os.path.exists(c)]
        if not games or not all(finished(c) for c in chunks if os.path.exists(c)): sys.exit(f"{name} has a chunk that was not played to its end: run it again first")
        on = collections.defaultdict(set)
        for mine, theirs, seed in games: on[mine, theirs].add(seed)
        uneven = len({frozenset(v) for v in on.values()}) > 1 or ("armies" in meta and set(on) != set(pairs_of(meta["armies"])))
        if (unplayed or uneven) and not partial:
            why = ([f"{len(unplayed)} chunks were never played"] if unplayed else []) + (["its army pairs are not all on the same seeds"] if uneven else [])
            sys.exit(f"{name} was not played whole ({', and '.join(why)}): run it again, or pack it as it is with --partial")
        built_on = meta.get("code") or code
        if not built_on: sys.exit(f"{name} does not say which code played it: give it with --code")
        if "+" in built_on or built_on == "?": sys.exit(f"{name} was played on uncommitted work ({built_on}): commit it, build, and play the cell on that build")
        if built_on == "unknown": sources = "?"      # games of code nobody can name, as after the stale build of the log's E08: kept as they are, never played again
        else:
            keep(built_on)
            sources = sources_of(built_on)
            if sources is None: sys.exit(f"{built_on}, the code of {name}, is not in this repository")
            if meta.get("sources", sources) != sources: sys.exit(f"{name} was played on sources {meta['sources']}, and {built_on} is sources {sources}")
        setup = dict(cell=name, a=meta.get("a", "?"), b=meta.get("b", "?"), weights=meta.get("weights", "-"), armies=meta.get("armies", "?"), env=meta.get("env", "-"),
                     code=built_on, sources=sources, code_from="stamp" if meta.get("code") else "notes", seeds=spans(k[2] for k in games), games=str(len(games)))
        setup["hash"] = digest(setup, games)
        if exp not in tables: tables[exp] = dict(table(exp))
        if name in setups or short in tables[exp]:
            if setups.get(name) != setup or lines(tables[exp].get(short, {})) != lines(games):
                sys.exit(f"{name} is packed with another set-up or other games, and packed games are not rewritten: play new seeds into a new cell")
            continue
        setups[name], tables[exp][short] = setup, games
        added += 1
    os.makedirs(GAMES, exist_ok=True)
    for exp, of in tables.items(): write_table(exp, of)
    write(os.path.join(GAMES, "cells.tsv"), "\t".join(SETUP) + "\n" + "".join("\t".join(setups[c][k] for k in SETUP) + "\n" for c in sorted(setups)))
    packs.clear()
    cache.clear()
    print(f"packed {added} cells, {sum(int(setups[n]['games']) for n in dict.fromkeys(names)):,} games; {len(dict.fromkeys(names)) - added} were packed already")
    return 0


def put(code, directory):
    """A build's code in a worktree: the commit itself when main has it, else its patch on the commit it grew from."""
    p = patch_of(code)
    if not p and not on_main(code): sys.exit(f"{code} is neither in code/ nor on main")
    base = p["base"] if p else code
    if not os.path.exists(directory) and subprocess.call(["git", "-C", REPO, "worktree", "add", "-q", "--detach", directory, base]) != 0: return 1
    at, clean = fingerprint(directory), fingerprint(directory, base=base)
    if at is None or clean is None: sys.exit(f"{directory} is not a worktree of this repository, or has not got {base[:8]}")
    want = p["sources"] if p else clean
    if at != want:
        if not p or at != clean:
            sys.exit(f"{directory} is not at {base[:8]}, the commit {code} {'grew from' if p else 'is'}: give a folder that is not there yet, or a worktree at that commit")
        if has_diff(p["path"]) and git(directory, "apply", "--whitespace=nowarn", p["path"]) is None: sys.exit(f"{p['path']} does not go onto {directory}")
        if fingerprint(directory) != want: sys.exit(f"{p['path']} on {base[:8]} does not give the code it says")
    print(f"{directory} holds {code}, sources {want}: `ai-lab build --worktree {directory}` next")
    return 0


def again(a):
    """Some seeds of a cell played once more on the worktree's build, and each of the cell's games on them set against the new one: the
    same code, set-up and seed give the same game. It passes only when every game of the cell that counts came out the same. With a
    trace, the games also write down how each activation was decided, and it passes only when they did."""
    name, meta = plain(a.cell), meta_of(a.cell)
    if not meta: sys.exit(f"{a.cell}: no such cell on this machine or in games/")
    if meta.get("sources", "?") == "?": sys.exit(f"{name} does not say what code played it, so nothing can play it again")
    if not re.fullmatch(r"\d+\.\.\d+", a.seeds): sys.exit(f"{a.seeds}: seeds are FROM..TO")
    lo, hi = (int(x) for x in a.seeds.split(".."))
    was = {k: g for k, g in games(name).items() if lo <= k[2] <= hi}
    none = set(range(lo, hi + 1)) - {k[2] for k in was}
    if none: sys.exit(f"{name} has no games on seeds {spans(none)}: it was played on {spans(k[2] for k in games(name))}")
    code, sources = built(a.worktree)
    if meta.get("sources") != sources:
        sys.exit(f"{name} was played on {meta.get('code', 'code it does not name')}, sources {meta.get('sources', 'unknown')}, and the build in {a.worktree} is of {code}, "
                 f"sources {sources}: `ai-lab code {meta.get('code', 'CODE')} DIR` puts that code in a worktree")
    if meta.get("env", "-") != switches(): sys.exit(f"{name} was played with the switches {meta.get('env', '-')}, and the host has {switches()}")
    other = argparse.Namespace(cell="again/" + name.replace("/", "."), a=meta["a"], b=meta["b"], weights=None if meta["weights"] == "-" else meta["weights"],
                               armies=meta["armies"], seeds=a.seeds, chunk=a.chunk, worktree=a.worktree, trace=a.trace)
    shutil.rmtree(cell_dir(other.cell), ignore_errors=True)       # played anew each time, so nothing of an earlier time is compared
    cache.pop(other.cell, None)
    status = run(other)
    cache.pop(other.cell, None)
    now = games(other.cell)
    count = sorted(k for k in was if was[k]["clean"])
    both = [k for k in count if k in now and now[k]["clean"]]
    differ = [k for k in both if not same(was[k], now[k])]
    print(f"{len(both)} games in both; {len(differ)} differ" + (": " + ", ".join(f"{k[0]} v {k[1]} seed {k[2]}" for k in differ[:8]) if differ else "")
          + (f"; {len(count) - len(both)} more of the cell's games failed or ran into a time limit this time" if len(both) < len(count) else ""))
    traced = traces_in(cell_dir(other.cell)) if a.trace else None
    if traced == 0: print(f"no trace was written: the code of {code} has none")
    elif traced: print(f"the traces of {traced} games, each chunk's warm-up game among them, are in {cell_dir(other.cell)}: {TRACES}*.jsonl")
    return 0 if status == 0 and both and not differ and len(both) == len(count) and traced != 0 else 1


def traces_in(directory):
    """The games whose traces a folder holds: each trace ends a game with a line that names its winner."""
    return sum('"winner":' in l for f in glob.glob(os.path.join(directory, TRACES + "*.jsonl")) for l in text(f).splitlines())


def verify_packed():
    """The packed games against their set-ups, and each build's code against the commit or the patch that holds it. True when one differs."""
    cells, whole, broken, named, repo = packed(), 0, 0, collections.defaultdict(set), REPO
    # A clone whose history was cut short cannot have every commit, nor say what is on main: there those two checks are passed over.
    shallow, main = (git(repo, "rev-parse", "--is-shallow-repository") or "").strip() == "true", main_of()
    for name, m in cells.items():
        exp, short = name.split("/")
        g = table(exp).get(short, {})
        named[m["code"]].add(m["sources"])
        if (str(len(g)), spans(k[2] for k in g), digest(m, g)) == (m.get("games"), m.get("seeds"), m.get("hash")): whole += 1
        else: broken += 1; print(f"{name}: cells.tsv says {m.get('games')} games on seeds {m.get('seeds')}, hash {m.get('hash')}, and its set-up and table give {len(g)}, hash {digest(m, g)}")
    for f in sorted(glob.glob(os.path.join(GAMES, "*.tsv.gz"))):
        exp = os.path.basename(f)[:-7]
        for short in table(exp):
            if f"{exp}/{short}" not in cells: broken += 1; print(f"{exp}/{short}: games in a table, and no set-up in cells.tsv")
    if whole or broken: print(f"{whole} packed cells are whole, {broken} are not")
    agree = off = absent = 0
    for code in sorted((set(named) | {os.path.basename(f)[:-6] for f in glob.glob(os.path.join(CODE, "*.patch"))}) - {"unknown"}):
        p = patch_of(code)
        base, said = p["base"] if p else code, named.get(code, set()) | ({p["sources"]} if p else set())
        if len(said) > 1: off += 1; print(f"{code}: its cells and its patch do not say the same sources: {', '.join(sorted(said))}"); continue
        if git(repo, "cat-file", "-e", base + "^{commit}") is None:
            if shallow: absent += 1
            else: off += 1; print(f"{code}: {base[:8]}, the commit {'its patch goes on' if p else 'its cells name'}, is not in this repository")
            continue
        if not p and main and not shallow and not on_main(code): off += 1; print(f"{code}: main has not got it, and code/ has no patch of it"); continue
        got = fingerprint(repo, base, p["path"] if p else None)
        if said == {got}: agree += 1
        else: off += 1; print(f"{code}: its cells and its patch say sources {', '.join(sorted(said))}, and {'the patch on ' + base[:8] if p else 'the commit'} gives {got}")
    if agree or off or absent: print(f"{agree} builds' code is what their cells were played on, {off} are not, {absent} start from a commit this clone has not got")
    return bool(broken or off)


def verify(path):
    """Every row of the log whose games are here made again from them, and the packed games and code checked. It fails on a row that comes
    out otherwise, and on one that nobody could play again: its cells are neither packed nor in an `ai-lab run` line of the log."""
    same = differ = absent = 0
    log = text(path)
    told = set(packed()) | set(re.findall(r"(?m)^\./scripts/ai-lab run (\S+)", log))
    for line in log.splitlines():
        m = ROW.match(line)
        if not m:
            if re.match(r"^\|.*\| `[^`]+` \|$", line): differ += 1; print(f"the log has a row that cannot be read: {line}")
            continue
        words = m[7].split()
        if words[0] == "--screen": cells, minus, shown = (), (), (words[1], words[2])
        else:
            cut = words.index("--minus") if "--minus" in words else len(words)
            cells, minus, shown = words[:cut], words[cut + 1:], None
        read = [c for part in cells + minus for c in part.split(":")]
        lost = [] if shown and any(c.startswith(shown[0]) for c in told) else [shown[0]] if shown else sorted({plain(c) for c in read} - told)
        if lost: differ += 1; print(f"no `./scripts/ai-lab run` line of the log says how {', '.join(lost)} was played: {line}"); continue
        if not (cells_under(shown[0]) if shown else all(known(c) for c in read)): absent += 1; continue
        try: again = row(m[1], cells, minus, shown, m[2])
        except SystemExit as e: again = f"no row: {e}"
        if again == line: same += 1
        else: differ += 1; print(f"the log has    {line}\nthe games give {again}")
    print(f"{same} rows agree with the games, {differ} differ, {absent} have no games on this machine")
    return 1 if verify_packed() or differ else 0


def report_one(cell):
    g = games(cell)
    ok = [x for x in g.values() if x["clean"]]
    if not ok: print(f"{cell}: no games"); return
    s = summary(score_points(cell))
    timed = sum(1 for x in g.values() if x["ok"] and x["timed"])
    bad = sum(1 for x in g.values() if not x["ok"] or x["refused"] or x["fallbacks"])
    print(f"{cell}: {len(ok):,} games, code {meta_of(cell).get('code', '?')}; A scores {50 + s['gain']:.1f}%, gain {s['gain']:+.1f} ±{s['half']:.1f} (z {s['z']:+.2f});"
          f" margin {mean(x['margin'] for x in ok):+.2f}; draws {100 * mean(x['score'] == .5 for x in ok):.0f}%;"
          f" left out for a time limit {timed}; refused, fell back or failed {bad}; longest activation {max(x['longest'] for x in ok):.1f} s, other {max(x['other'] for x in ok):.2f} s")
    by = collections.defaultdict(list)
    for k, x in g.items():
        if x["clean"]: by[k[0] if k[0] == k[1] else f"{k[0]} v {k[1]}"].append(x["score"] - 0.5)
    if len(by) > 1: print("  by A's army: " + "  ".join(f"{n} {100 * mean(v):+.1f}" for n, v in sorted(by.items())))


def report(cell, control):
    report_one(cell)
    if not control: return
    report_one(control)
    v, c = games(cell), games(control)
    keys = [k for k in v if k in c and v[k]["clean"] and c[k]["clean"]]
    if len(keys) < 2: print("no games in both"); return
    d = summary(difference_points([cell], [control]))
    print(f"{len(keys):,} games in both, the same game in {100 * mean(same(v[k], c[k]) for k in keys):.0f}% of them")
    print(f"  {cell} less {control}: {d['gain']:+.1f} ±{d['half']:.1f} (z {d['z']:+.2f})")
    if like_players(control):
        a = summary(adjusted_points(cell, control))
        print(f"  {cell} adjusted by {control}: {a['gain']:+.1f} ±{a['half']:.1f} (z {a['z']:+.2f})")


def same(p, q):
    """Whether two games are one: everything the sim says of them but how long the answers took."""
    return all(p[k] == q[k] for k in ("ok", "score", "margin", "rounds", "commands", "refused", "fallbacks"))


def compare(cell, other):
    x, y = games(cell), games(other)
    keys = sorted(k for k in x if k in y and x[k]["clean"] and y[k]["clean"])
    differ = [k for k in keys if not same(x[k], y[k])]
    print(f"{len(keys)} games in both; {len(differ)} differ" + (": " + ", ".join(f"{k[0]} v {k[1]} seed {k[2]}" for k in differ[:8]) if differ else ""))
    return 1 if differ or not keys else 0


def main(argv=None):
    p = argparse.ArgumentParser(prog="ai-lab", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="verb", required=True)
    there = "the checkout whose code is built and played, this one by default"
    for verb in ("build", "test"):
        s = sub.add_parser(verb); s.add_argument("--worktree", default=REPO, help=there)
        if verb == "test": s.add_argument("filter", nargs="?", help="a `dotnet test --filter`")
    s = sub.add_parser("run"); s.add_argument("cell", help="EXP/NAME, where the games go")
    s.add_argument("--a", default="medium", help="the side under test, as `sim computer` names players: hard, medium, easy, first. Medium by default")
    s.add_argument("--b", default="medium", help="its opponent, likewise")
    s.add_argument("--weights", help="A's changed weights, as in Marker=40/58/85/142,Taken=0.5")
    s.add_argument("--armies", default="mirror", help="mirror (the default), cross, aof, aof-cross, the same at the large size (large, large-cross, aof-large, aof-large-cross), or pairs as in orcs:dwarves,dwarves:orcs")
    s.add_argument("--seeds", required=True, help="FROM..TO, with as many even seeds as odd")
    s.add_argument("--chunk", type=int, default=40, help="seeds of one army pair to a process, 40 by default")
    s.add_argument("--worktree", default=REPO, help=there)
    s = sub.add_parser("report"); s.add_argument("cell"); s.add_argument("control", nargs="?", help="a cell on the same seeds to set it against")
    s = sub.add_parser("row"); s.add_argument("label"); s.add_argument("cells", nargs="*", help="CELL, CELL:CONTROL, CELL/B, CELL@ARMY")
    s.add_argument("--minus", nargs="+", default=[], help="cells whose score is taken off, game by game")
    s.add_argument("--screen", nargs=2, metavar=("PREFIX", "WEIGHT")); s.add_argument("--code", help="the code to show for cells that do not say theirs")
    s = sub.add_parser("screen"); s.add_argument("prefix")
    s = sub.add_parser("verify"); s.add_argument("log", nargs="?", default=os.path.join(HERE, "experiments.md"))
    s = sub.add_parser("same"); s.add_argument("cell"); s.add_argument("other")
    s = sub.add_parser("pack"); s.add_argument("cells", nargs="+", help="EXP/NAME, or EXP for every cell of that experiment on this machine")
    s.add_argument("--code", help="the commit that played cells which do not say theirs")
    s.add_argument("--partial", action="store_true", help="pack a cell that was not played whole, as it is")
    s = sub.add_parser("patch"); s.add_argument("codes", nargs="+", metavar="CODE", help="the commit of a build, as `ai-lab build` printed it")
    s = sub.add_parser("code"); s.add_argument("code", help="a build as the log names it"); s.add_argument("directory", help="a worktree at the commit the code grew from, or a folder to make one in")
    s = sub.add_parser("again"); s.add_argument("cell"); s.add_argument("--seeds", required=True, help="FROM..TO, among the cell's own")
    s.add_argument("--chunk", type=int, default=40, help="seeds of one army pair to a process, 40 by default"); s.add_argument("--worktree", default=REPO, help=there)
    s.add_argument("--trace", action="store_true", help="write down how each activation was decided, beside the games played again")
    a = p.parse_args(argv)
    if a.verb == "build": return build(os.path.abspath(a.worktree))
    if a.verb == "test":
        return docker(os.path.abspath(a.worktree), quietly("dotnet test tests/Tabletop.Ai.Tests -c Release" + (" --filter " + shlex.quote(a.filter) if a.filter else ""), 15), 6)
    if a.verb == "run": a.worktree = os.path.abspath(a.worktree); return run(a)
    if a.verb == "report": report(a.cell, a.control)
    if a.verb == "row": print(row(a.label, a.cells, a.minus, a.screen, a.code))
    if a.verb == "screen": screen(a.prefix)
    if a.verb == "verify": return verify(a.log)
    if a.verb == "same": return compare(a.cell, a.other)
    if a.verb == "pack": return pack(a.cells, a.code, a.partial)
    if a.verb == "patch":
        for code in a.codes: keep(code)
    if a.verb == "code": return put(a.code, os.path.abspath(a.directory))
    if a.verb == "again": a.worktree = os.path.abspath(a.worktree); return again(a)
    return 0


if __name__ == "__main__":
    sys.exit(main())
