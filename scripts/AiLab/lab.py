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
  ai-lab verify [LOG]                       recompute every row of the log from the games on this machine
  ai-lab same CELL OTHER                    are two cells the same games?

A cell is EXP/NAME: one set-up (players, A's weights, armies, the build's commit) over a seed range. A is the side under test.
Where a row names cells, CELL is read as A's score less a half, CELL:CONTROL adjusts it by a control cell of like players on the
same seeds, CELL/B reads a cell from B's side, and CELL@ARMY only the games where the side read brings that army.
"""
import argparse, collections, glob, hashlib, math, os, re, shlex, subprocess, sys

HERE = os.path.dirname(os.path.abspath(__file__))
REPO = os.path.dirname(os.path.dirname(HERE))
LAB = os.environ.get("LAB_HOME") or os.path.join(REPO, ".lab")
RESULTS = os.path.join(LAB, "results")
IMAGE = os.environ.get("LAB_IMAGE", "mcr.microsoft.com/dotnet/sdk:10.0")
SLOT = "-lab"
DLL = f"/src/sim/bin/{SLOT}/Release/net10.0/Tabletop.Sim.dll"
STAMP = os.path.join("sim", "bin", SLOT, "lab-code.txt")
# What a build of sim is made of (test_lab.py checks it against the project files): a change under these since the commit is part
# of the code a cell is stamped with. The folders' documents are not.
SOURCES = ["ai", "libs", "server", "sim", "client/content/builtin/tables", "tests/Tabletop.Management.Tests/Fixtures",
           "Directory.Build.props", "global.json", ":(exclude,glob)**/*.md"]
# The AI's own armies (ai/Armies/), by game.
ARMIES = {"gf": ["battle-brothers", "orc-marauders", "dark-elf-raiders", "alien-hives", "robot-legions"],
          "aof": ["human-empire", "orcs", "chivalrous-kingdoms", "shadow-stalkers", "dwarves"]}
SETS = {"mirror": ("gf", False), "cross": ("gf", True), "aof": ("aof", False), "aof-cross": ("aof", True)}
# The AI's time limits, 10 s an activation and 0.4 s any other answer, as the sim's lines round them.
LIMIT_ACTIVATION, LIMIT_OTHER = 9.9, 0.39
LINE = re.compile(r"(ended|FAIL )\s+seed (\d+)\s+round (\d+)\s+(A|B|draw).*? by (\d+)\s+(\d+) commands\s+(\d+) refused\s+(\d+) fallbacks\s+"
                  r"longest activation ([\d.]+) s, other ([\d.]+) s")
CELL = re.compile(r"(\w[\w.-]*)/(\w[\w.-]*)(/B)?(?:@([\w-]+))?")
ROW = re.compile(r"^\| (.+?) \| (.+?) \| (.+?) \| ([\d,]+) \| ([+-][\d.]+ ±[\d.]+) \| ([+-][\d.]+) \| `(.+)` \|$")


def text(path):
    with open(path) as f: return f.read()


def write(path, content):
    with open(path, "w") as f: f.write(content)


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
            # A host variable named TABLETOP_AI_* reaches the games, for a switch an experiment adds.
            *[x for k, v in os.environ.items() if k.startswith("TABLETOP_AI_") for x in ("-e", f"{k}={v}")], IMAGE, "sh", "-c", command]
    return subprocess.call(args)


def quietly(command, lines):
    """A shell line that runs the command, shows only the end of what it wrote, and keeps its exit status."""
    return f"{command} > /tmp/lab.log 2>&1; status=$?; tail -n {lines} /tmp/lab.log; exit $status"


def git(worktree, *args):
    try: return subprocess.run(["git", "-C", worktree, *args], capture_output=True, text=True, check=True).stdout
    except (OSError, subprocess.CalledProcessError): return None


def code_of(worktree):
    """The commit a worktree's game code is at, and a hash of what differs from it when something does."""
    head = git(worktree, "rev-parse", "--short=8", "HEAD")
    if head is None: return "unknown"
    changed = git(worktree, "status", "--porcelain", "--untracked-files=all", "--", *SOURCES) or ""
    if not changed.strip(): return head.strip()
    h = hashlib.sha1((git(worktree, "diff", "HEAD", "--binary", "--", *SOURCES) or "").encode())
    for line in changed.splitlines():
        if not line.startswith("??"): continue
        h.update(line.encode())
        path = os.path.join(worktree, line[3:].strip('"'))
        if os.path.isfile(path):
            with open(path, "rb") as f: h.update(f.read())
    return f"{head.strip()}+{h.hexdigest()[:6]}"


def build(worktree):
    code = code_of(worktree)
    stamp = os.path.join(worktree, STAMP)
    if os.path.exists(stamp): os.remove(stamp)
    # The stamp goes on only when this build succeeded: after one that failed, the files of the build before are still there.
    status = docker(worktree, quietly("dotnet build sim -c Release -v q", 5), 6)
    if status == 0:
        write(stamp, code + "\n")
        print(f"built {code}")
    return status


def built(worktree):
    """The code the worktree's build is of; a run is refused when it is not the code that is there now."""
    stamp = os.path.join(worktree, STAMP)
    if not os.path.exists(stamp): sys.exit(f"no stamped build in {worktree}: run `ai-lab build` there first")
    was, now = text(stamp).strip(), code_of(worktree)
    if was != now: sys.exit(f"the build in {worktree} is of {was} and the code is now {now}: run `ai-lab build` there again")
    return was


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


def meta_of(cell):
    path = os.path.join(cell_dir(cell), "cell.txt")
    return dict(x.split("=", 1) for x in text(path).split() if "=" in x) if os.path.exists(path) else {}


def run(a):
    out = cell_dir(a.cell)
    if parts(a.cell)[1:] != (False, None): sys.exit(f"{a.cell}: a cell to play is EXP/NAME alone")
    if not re.fullmatch(r"\d+\.\.\d+", a.seeds): sys.exit(f"{a.seeds}: seeds are FROM..TO")
    for word in (a.a, a.b, a.weights or "-", a.armies):          # they go to job.sh as words of a line
        if not re.fullmatch(r"[\w=,./:-]+", word): sys.exit(f"{word}: not a player, weights or armies the lab can pass on")
    lo, hi = (int(x) for x in a.seeds.split(".."))
    meta = f"a={a.a} b={a.b} weights={a.weights or '-'} armies={a.armies} code={built(a.worktree)}\n"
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
                    extra=["-v", f"{out}:/out", "-e", "DOTNET_PROCESSOR_COUNT=2", "-e", f"LAB_SLOTS={n}", "-e", f"LAB_CELL={os.path.relpath(out, RESULTS)}"])
    done = sum(finished(os.path.join(out, os.path.basename(j.split()[0]))) for j in jobs)
    print(f"{a.cell}: {done} of {len(jobs)} chunks played" + (f"; the container left with {status}" if status else ""))
    report_one(a.cell)
    return 0 if status == 0 and done == len(jobs) else 1


def finished(chunk):
    """A chunk is played when the sim's closing line is in it, as job.sh tells too."""
    return os.path.exists(chunk) and " ended; A " in text(chunk)


def read(directory):
    """(A's army, B's army, seed) -> game, without the warm-up game that job.sh plays before each chunk."""
    games = {}
    for f in glob.glob(os.path.join(directory, "*__*__*.txt")):
        mine, theirs, span = os.path.basename(f)[:-4].split("__")
        first = int(span.split("-")[0])
        for l in text(f).splitlines():
            m = LINE.match(l)
            if not m or int(m[2]) < first: continue
            sign = {"A": 1, "B": -1, "draw": 0}[m[4]]
            g = games[mine, theirs, int(m[2])] = dict(ok=m[1] == "ended", score=(sign + 1) / 2, margin=sign * int(m[5]), rounds=int(m[3]), commands=int(m[6]),
                                                      refused=int(m[7]), fallbacks=int(m[8]), longest=float(m[9]), other=float(m[10]))
            # An answer that ran into its time limit was cut short or swapped for the fallback's without being counted: such a game
            # depends on the machine's load, so it is not the game its seed gives, and no figure counts it.
            g["timed"] = g["longest"] >= LIMIT_ACTIVATION or g["other"] >= LIMIT_OTHER
            g["clean"] = g["ok"] and not g["timed"]
    return games


cache = {}


def games(cell):
    """A cell's games; CELL/B gives them from B's side, and CELL@ARMY only those where the side read brings that army."""
    if cell not in cache:
        directory, other, army = parts(cell)
        g = read(directory)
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
    exp, _, start = prefix.partition("/")
    levels = {}
    for d in sorted(glob.glob(os.path.join(RESULTS, exp, start + "*"))):
        cell = f"{exp}/{os.path.basename(d)}"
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
    exp, _, start = prefix.partition("/")
    cells = [f"{exp}/{os.path.basename(d)}" for d in sorted(glob.glob(os.path.join(RESULTS, exp, start + "*")))]
    values = collections.defaultdict(set)
    for c in cells:
        for p in meta_of(c).get("weights", "-").split(","):
            if "=" in p: values[p.split("=", 1)[0]].add(p.split("=", 1)[1])
    rows = [row(None, (), screen=(prefix, w)) for w, v in values.items() if len(v) == 2]
    for r in sorted(rows, key=lambda r: -abs(float(ROW.match(r)[6]))): print(r)


def verify(path):
    """Every row of the log made again from the games here. A row whose games are not on this machine is passed over."""
    same = differ = absent = 0
    for line in text(path).splitlines():
        m = ROW.match(line)
        if not m:
            if re.match(r"^\|.*\| `[^`]+` \|$", line): differ += 1; print(f"the log has a row that cannot be read: {line}")
            continue
        words = m[7].split()
        if words[0] == "--screen": cells, minus, shown = (), (), (words[1], words[2])
        else:
            cut = words.index("--minus") if "--minus" in words else len(words)
            cells, minus, shown = words[:cut], words[cut + 1:], None
        there = [os.path.join(RESULTS, shown[0].partition("/")[0])] if shown else [cell_dir(c) for part in cells + minus for c in part.split(":")]
        if not all(os.path.isdir(d) for d in there): absent += 1; continue
        try: again = row(m[1], cells, minus, shown, m[2])
        except SystemExit as e: again = f"no row: {e}"
        if again == line: same += 1
        else: differ += 1; print(f"the log has    {line}\nthe games give {again}")
    print(f"{same} rows agree with the games, {differ} differ, {absent} have no games on this machine")
    return 1 if differ else 0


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
    return (p["score"], p["margin"], p["rounds"], p["commands"]) == (q["score"], q["margin"], q["rounds"], q["commands"])


def compare(cell, other):
    x, y = games(cell), games(other)
    keys = sorted(k for k in x if k in y and x[k]["clean"] and y[k]["clean"])
    differ = [k for k in keys if not same(x[k], y[k])]
    print(f"{len(keys)} games in both; {len(differ)} differ" + (": " + ", ".join(f"{k[0]} v {k[1]} seed {k[2]}" for k in differ[:8]) if differ else ""))
    return 1 if differ or not keys else 0


def main(argv=None):
    p = argparse.ArgumentParser(prog="ai-lab", description=__doc__, formatter_class=argparse.RawDescriptionHelpFormatter)
    sub = p.add_subparsers(dest="verb", required=True)
    for verb in ("build", "test"):
        s = sub.add_parser(verb); s.add_argument("--worktree", default=REPO)
        if verb == "test": s.add_argument("filter", nargs="?")
    s = sub.add_parser("run"); s.add_argument("cell"); s.add_argument("--a", default="medium"); s.add_argument("--b", default="medium")
    s.add_argument("--weights"); s.add_argument("--armies", default="mirror"); s.add_argument("--seeds", required=True); s.add_argument("--chunk", type=int, default=40)
    s.add_argument("--worktree", default=REPO)
    s = sub.add_parser("report"); s.add_argument("cell"); s.add_argument("control", nargs="?")
    s = sub.add_parser("row"); s.add_argument("label"); s.add_argument("cells", nargs="*"); s.add_argument("--minus", nargs="+", default=[])
    s.add_argument("--screen", nargs=2, metavar=("PREFIX", "WEIGHT")); s.add_argument("--code")
    s = sub.add_parser("screen"); s.add_argument("prefix")
    s = sub.add_parser("verify"); s.add_argument("log", nargs="?", default=os.path.join(HERE, "experiments.md"))
    s = sub.add_parser("same"); s.add_argument("cell"); s.add_argument("other")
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
    return 0


if __name__ == "__main__":
    sys.exit(main())
