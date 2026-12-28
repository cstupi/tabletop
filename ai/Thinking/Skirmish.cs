using Tabletop.Geometry;

namespace Tabletop.Ai.Thinking;

/// <summary>
/// The rest of the game in rough: each unit a disc with wounds left, every attack an average with a swing, both sides taking turns to do what looks best to
/// them. One play takes well under a millisecond, so a plan is judged by how often the side comes out ahead after it. It is an estimate as <see cref="Wounds"/> is: it judges nothing,
/// and its dice are its own.
/// </summary>
sealed class Skirmish
{
    /// <summary>The longest gap an attack is read for, in inches.</summary>
    const int Far = 48;
    const double LeastWorth = 1e-6;
    /// <summary>How far dice stray: the variance of the wounds an attack deals, as a multiple of their average. Weapons that deal several wounds a hit make it more than one.</summary>
    const double Swing = 4;

    /// <summary>What never changes about a unit while the rest is played.</summary>
    sealed record Piece(Guid Id, bool Mine, double Points, double Starting, int Tough, double Morale, double Advance, double Rush, double Shy, int Dread, double Radius, double Longest, bool Flying, int Models, bool Arrives)
    {
        public bool Single => Models == 1;
    }

    struct Now
    {
        public Point2 At;
        public double Left;
        public bool Acted, Shaken, Tired, Off, Late;
    }

    readonly Battle _battle;
    readonly Habits _habits;
    readonly Terrain _ground;
    readonly Piece[] _pieces;
    readonly Now[] _start;
    readonly double[][] _shots;      // [from * n + to]: average wounds by the gap in inches, then the same in cover
    readonly double[] _charge, _strike, _spite;      // _spite: wounds back for each wound dealt
    readonly Terrain.Way[] _ways;
    readonly double[,] _edges;       // from each unit to each marker as the models really stand
    readonly int[] _held;
    readonly double _scored;
    readonly bool _eachRound;
    readonly Dictionary<Guid, int> _index;
    readonly int _n, _round;

    public Skirmish(Battle battle, Weights weights, Terrain ground, Deadline deadline)
    {
        (_battle, _habits, _ground) = (battle, weights.Habits, ground);
        var s = battle.Situation;
        var waiting = s.Units.Values.Where(u => u.Standing.Count == 0 && u.Conditions.Contains(Force.SetAsideCondition) && u.Models.All(m => m.Location is Protocol.OnShelf))
            .Select(u => Force.Waiting(u, s.Rules)).ToList();
        var forces = battle.All.Concat(waiting).ToList();
        _n = forces.Count;
        _round = Math.Max(1, s.Round);
        _index = forces.Select((f, i) => (f.Id, i)).ToDictionary(x => x.Id, x => x.i);
        _pieces = [.. forces.Select((f, i) => new Piece(f.Id, f.Team == s.Team, f.PointsPerWound, f.StartingWounds, Math.Max(1, f.Tough), f.Falters,
            (f.CanShoot ? f.Advance : 6) + f.Rules.Pace.Free, f.Rush + f.Rules.Pace.Free, f.Shy, f.Rules.Dread, Disc(f), f.CanShoot ? f.Longest : 0, f.Flying, f.Bodies.Count, i >= battle.All.Count))];
        _start = [.. forces.Select((f, i) => new Now { At = f.Centre, Left = f.WoundsLeft, Acted = f.Acted, Shaken = f.Shaken, Tired = f.Tired, Off = _pieces[i].Arrives })];
        _shots = new double[_n * _n][];
        _charge = new double[_n * _n];
        _strike = new double[_n * _n];
        _spite = new double[_n * _n];
        for (var i = 0; i < _n && !deadline.Past; i++)
            for (var j = 0; j < _n; j++)
            {
                if (_pieces[i].Mine == _pieces[j].Mine) continue;
                _shots[i * _n + j] = Shots(forces[i], forces[j]);
                _charge[i * _n + j] = forces[i].CanCharge || forces[i].Shaken ? Wounds.Melee(forces[i], forces[j], charging: true) : 0;
                _strike[i * _n + j] = Wounds.Melee(forces[i], forces[j], charging: false) * (forces[i].Tired ? Fresh(forces[i]) : 1);
                _spite[i * _n + j] = Wounds.Spite(forces[i], forces[j]);
            }
        _ways = [.. s.Markers.Select(m => ground.To(m.Position.Horizontal, deadline))];
        _edges = new double[_n, _ways.Length];
        for (var i = 0; i < _n; i++) for (var k = 0; k < _ways.Length; k++) _edges[i, k] = Markers.Edge(forces[i], forces[i].Places, _ways[k].Goal);
        _held = [.. s.Markers.Select(m => s.Control.TryGetValue(m.Id, out var by) ? by == s.Team ? 1 : -1 : 0)];
        _eachRound = s.Facts?.Scores?.Word == "VP";
        if (_eachRound && s.Facts!.Scores!.Teams is { } teams) _scored = teams.GetValueOrDefault(s.Team) - teams.Where(t => t.Key != s.Team).Select(t => t.Value).DefaultIfEmpty(0).Max();
    }

    /// <summary>A tired unit's blows were read at a sixth: what makes them whole again next round.</summary>
    static double Fresh(Force f) => Math.Clamp((7 - f.Quality) / 6.0, 1 / 6.0, 5 / 6.0) * 6;

    /// <summary>The unit's reach round its centre once it has formed up: its models side by side in a round block.</summary>
    static double Disc(Force f) => Math.Sqrt(f.Bodies.Count) * f.Bodies.Average(b => b.Radius) * 1.15;

    static double[] Shots(Force from, Force to)
    {
        var arms = from.Bodies.SelectMany(b => b.Arms).Where(a => a.Range is not null).GroupBy(a => a with { Weapon = Guid.Empty }).Select(g => (Arm: g.Key, Count: g.Count())).ToList();
        var by = new double[2 * (Far + 1)];
        if (arms.Count == 0) return by;
        foreach (var cover in new[] { false, true })
        {
            var target = to.AsTarget(cover);
            foreach (var (arm, count) in arms)
            {
                var (near, far) = (Wounds.Expect(arm, target, distance: 1, held: from.Advance <= 0), Wounds.Expect(arm, target, distance: 13, held: from.Advance <= 0));
                var reach = target.Reach(arm.Range!.Value);
                // The models at the back stand an inch or two farther than the gap between the units.
                for (var d = 0; d <= Far && d <= reach; d++)
                    by[(cover ? Far + 1 : 0) + d] += count * (d > 9 ? far : near) * Math.Clamp((reach - d + 1) / 2, 0.5, 1);
            }
        }
        return by;
    }

    /// <summary>How the game ends for the side after a plan, played once: 1 won, 0 lost, a half drawn, with a little for how clearly.</summary>
    public double Play(Plan plan, Random random)
    {
        var game = new Game(this, random);
        game.Do(plan);
        return game.End();
    }

    /// <summary>One play from the position to the game's end.</summary>
    sealed class Game
    {
        readonly Skirmish _s;
        readonly Random _random;
        readonly Now[] _now;
        readonly double[,] _edge;
        readonly int[] _held;
        double _scored;
        /// <summary>The side that has first finished its activations this round: it opens the next.</summary>
        bool? _done;

        public Game(Skirmish s, Random random)
        {
            (_s, _random, _now, _edge, _held, _scored) = (s, random, (Now[])s._start.Clone(), (double[,])s._edges.Clone(), (int[])s._held.Clone(), s._scored);
        }

        public void Do(Plan plan)
        {
            var i = _s._index[plan.Unit.Id];
            ref var u = ref _now[i];
            u.Acted = true;
            if (u.Shaken) { u.Shaken = u.Tired = false; return; }
            var at = new Point2(plan.Places.Average(p => p.X), plan.Places.Average(p => p.Y));
            u.At = at;
            for (var k = 0; k < _s._ways.Length; k++) _edge[i, k] = Markers.Edge(plan.Unit, plan.Places, _s._ways[k].Goal);
            if (plan.Target is null || !_s._index.TryGetValue(plan.Target.Id, out var j)) return;
            if (plan.Action == Actions.Charge) Fight(i, j); else Hurt(i, j, plan.Wounds, melee: false);
        }

        public double End()
        {
            var mine = false;       // whose turn was last: the side's own, and the loop turns it
            for (var round = _s._round; ; round++)
            {
                while (true)
                {
                    if (_done is null && Finished(mine: true) is var a && Finished(mine: false) is var b && (a || b)) _done = a && b ? !mine : a;
                    if (Act(mine, round)) mine = !mine;
                    else if (!Act(!mine, round)) break;     // it goes on alone while the other has no one left to act
                }
                Close();
                if (round >= Battle.Rounds) return Result();
                mine = _done ?? true;
                _done = null;
                for (var i = 0; i < _now.Length; i++)
                {
                    (_now[i].Acted, _now[i].Tired, _now[i].Late) = (false, false, false);
                    if (_now[i].Off) Arrive(i);
                }
            }
        }

        bool Finished(bool mine)
        {
            for (var i = 0; i < _now.Length; i++) if (_s._pieces[i].Mine == mine && Ready(i)) return false;
            return true;
        }

        bool Ready(int i) => _now[i] is { Acted: false, Off: false, Left: > 0 };

        /// <summary>One activation of a side: what looks best to it, or false with no unit left to act.</summary>
        bool Act(bool mine, int round)
        {
            var h = _s._habits;
            var (best, who, action, to) = (double.MinValue, -1, 0, -1);
            void Offer(double worth, int i, int what, int at)
            {
                worth *= 1 - h.Noise / 2 + h.Noise * _random.NextDouble();       // neither side sees everything
                if (worth > best) (best, who, action, to) = (worth, i, what, at);
            }
            var pays = _s._eachRound ? h.Marker[^1] : h.Marker[Math.Clamp(round, 1, h.Marker.Count) - 1];
            for (var i = 0; i < _now.Length; i++)
            {
                var piece = _s._pieces[i];
                if (piece.Mine != mine || !Ready(i)) continue;
                ref var u = ref _now[i];
                if (u.Shaken) { Offer(20, i, 0, -1); continue; }
                var (shot, target) = Best(i, u.At, 0);
                var stays = Standing(i, pays);
                var wary = h.Wary * (round >= Battle.Rounds ? 0.35 : 1);
                var here = wary > 0 ? Danger(i, u.At, round) : 0;
                var at = u.At;
                double Safer(double inches, int k) => wary <= 0 ? 0 : wary * (here - Danger(i, _s._ways[k].Go(at, inches, piece.Flying), round));
                Offer(shot * h.Shot + stays + LeastWorth, i, 1, target);
                for (var k = 0; k < _s._ways.Length; k++)
                {
                    var gap = _edge[i, k] - _s._battle.Situation.MarkerRange;
                    if (gap <= 0) continue;
                    var turns = Math.Max(0, (_s._ways[k].From(u.At, piece.Flying) - piece.Radius - _s._battle.Situation.MarkerRange) / piece.Rush);
                    if (turns > Battle.Rounds - round + 1) continue;
                    var worth = Taking(i, k, pays) * (turns <= 1 ? 1 : h.Near * Math.Pow(h.Farther, turns - 1)) - Leaving(i, pays);
                    if (turns * piece.Rush <= piece.Advance || piece.Longest > 0) Offer(worth * (turns * piece.Rush <= piece.Advance ? 1 : 0.6) + Best(i, _s._ways[k].Go(at, piece.Advance, piece.Flying), 0).Worth * h.Shot + Safer(piece.Advance, k), i, 2, k);
                    if (turns * piece.Rush > piece.Advance) Offer(worth + Safer(piece.Rush, k), i, 3, k);
                }
                var (nearest, whom) = (double.MaxValue, -1);
                for (var j = 0; j < _now.Length; j++)
                {
                    if (_s._pieces[j].Mine == mine || _now[j].Off || _now[j].Left <= 0) continue;
                    var gap = Gap(i, u.At, j);
                    if (gap < nearest) (nearest, whom) = (gap, j);
                    if (gap > piece.Rush - _s._pieces[j].Shy || !piece.Flying && !_s._ground.Clear(u.At, _now[j].At)) continue;
                    var (gives, takes) = (_s._charge[i * _s._n + j] * Blows(i), _s._strike[j * _s._n + i] * Blows(j) * (_now[j].Tired || _now[j].Shaken ? 0.35 : 1));
                    var share = Math.Min(1, gives / _now[j].Left);
                    Offer(h.Fight * Worth(j, gives, melee: true) - h.Back * Worth(i, takes * (1 - share) + Math.Min(gives, _now[j].Left) * _s._spite[j * _s._n + i], melee: takes + _s._pieces[j].Dread > gives + piece.Dread) + h.Deny * Denying(j, share, pays) - Leaving(i, pays), i, 4, j);
                }
                if (whom >= 0 && piece.Longest > 0 && Up(i, whom) is { } up && Best(i, up, 0) is { To: >= 0 } then)
                    Offer(then.Worth * h.Shot * h.Up + (wary > 0 ? wary * (here - Danger(i, up, round)) : 0) - Leaving(i, pays), i, 6, whom);
                if (whom >= 0 && shot <= 0) Offer(Worth(whom, Math.Max(_s._charge[i * _s._n + whom], 0) * Blows(i), melee: true) * 0.4 * Math.Pow(0.55, Math.Max(0, nearest - piece.Rush) / piece.Rush) - Leaving(i, pays), i, 5, whom);
            }
            if (who < 0) return false;
            Do(who, action, to);
            return true;
        }

        void Do(int i, int action, int to)
        {
            ref var u = ref _now[i];
            var piece = _s._pieces[i];
            u.Acted = true;
            switch (action)
            {
                case 0: u.Shaken = u.Tired = false; return;
                case 1: Shoot(i, to); return;
                case 2 or 3:
                    var goal = _s._ways[to];
                    var inches = action == 2 ? piece.Advance : piece.Rush;
                    var stop = Math.Max(0, goal.From(u.At, piece.Flying) - 0.5);      // no need to stand on its very middle
                    Move(i, goal.Go(u.At, Math.Min(inches, stop), piece.Flying));
                    if (action == 2 && Best(i, u.At, 0).To is >= 0 and var target) Shoot(i, target);
                    return;
                case 4:
                    var way = _now[to].At - u.At;
                    var apart = piece.Radius + _s._pieces[to].Radius;
                    if (way.Length > apart) Move(i, u.At + way * ((way.Length - apart) / way.Length));
                    Fight(i, to);
                    return;
                case 6:
                    Move(i, Up(i, to)!.Value);
                    Shoot(i, Best(i, u.At, 0).To);
                    return;
                default:
                    var on = _now[to].At - u.At;
                    var by = u.At + on * Math.Min(1, piece.Rush / Math.Max(on.Length, 1e-6));
                    if (piece.Flying || _s._ground.Clear(u.At, by)) Move(i, by);
                    return;
            }
        }

        /// <summary>A move up to shoot at an enemy: as far as its longest weapon needs, or back from one that is nearer than that.</summary>
        Point2? Up(int i, int j)
        {
            var (piece, at) = (_s._pieces[i], _now[i].At);
            var gap = Gap(i, at, j);
            var by = Math.Clamp(gap - piece.Longest + 1, -piece.Advance, piece.Advance);
            if (Math.Abs(by) < 1 || gap - by > piece.Longest) return null;
            var way = _now[j].At - at;
            var to = at + way * (by / Math.Max(way.Length, 1e-6));
            return _s._ground.Open(to) && (piece.Flying || _s._ground.Clear(at, to)) ? to : null;
        }

        void Move(int i, Point2 to)
        {
            _now[i].At = to;
            for (var k = 0; k < _s._ways.Length; k++) _edge[i, k] = to.DistanceTo(_s._ways[k].Goal) - _s._pieces[i].Radius;
        }

        double Gap(int i, Point2 at, int j) => Math.Max(0, at.DistanceTo(_now[j].At) - _s._pieces[i].Radius - _s._pieces[j].Radius);

        /// <summary>The share of its blows a unit still strikes: its models left, or all of them for a single model.</summary>
        double Strength(int i)
        {
            var piece = _s._pieces[i];
            return piece.Single ? 1 : Math.Ceiling(_now[i].Left / piece.Tough) * piece.Tough / _s._start[i].Left;
        }

        /// <summary>The share of its first blows in a melee it still strikes: the fewer models are left, the more of them reach.</summary>
        double Blows(int i)
        {
            var left = Strength(i);
            var models = _s._pieces[i].Models;
            return left * Wounds.Reaching(models * left) / Wounds.Reaching(models);
        }

        double Shots(int i, Point2 at, int j)
        {
            if (_s._pieces[i].Longest <= 0) return 0;
            var gap = Gap(i, at, j);
            if (gap > _s._pieces[i].Longest || gap > Far) return 0;
            return _s._shots[i * _s._n + j][(_s._ground.Covers(_now[j].At) ? Far + 1 : 0) + (int)Math.Ceiling(gap)] * Strength(i);
        }

        /// <summary>What the enemy could do to a unit at a place before it acts again: the worst of them, and a share of the rest.</summary>
        double Danger(int i, Point2 at, int round)
        {
            var (worst, sum) = (0.0, 0.0);
            for (var j = 0; j < _now.Length; j++)
            {
                if (_s._pieces[j].Mine == _s._pieces[i].Mine || _now[j].Off || _now[j].Left <= 0 || _now[j].Shaken) continue;
                if (_now[j].Acted && round >= Battle.Rounds) continue;
                var piece = _s._pieces[j];
                var gap = Gap(i, at, j);
                var wounds = gap <= piece.Rush - _s._pieces[i].Shy ? _s._charge[j * _s._n + i] * Blows(j) : 0;
                if (piece.Longest > 0 && Math.Max(0, gap - piece.Advance) is var far && far <= piece.Longest && far <= Far)
                    wounds = Math.Max(wounds, _s._shots[j * _s._n + i][(_s._ground.Covers(at) ? Far + 1 : 0) + (int)Math.Ceiling(far)] * Strength(j));
                if (wounds <= 0) continue;
                if (gap > piece.Rush && !_s._ground.Sees(_now[j].At, at)) continue;
                var worth = Worth(i, wounds, melee: false) * (_now[j].Acted ? 0.5 : 1);
                sum += worth;
                worst = Math.Max(worst, worth);
            }
            return worst + 0.3 * (sum - worst);
        }

        /// <summary>The best target of a unit's shooting from a place, and what it is worth.</summary>
        (double Worth, int To) Best(int i, Point2 at, double least)
        {
            var (best, to) = (least, -1);
            for (var j = 0; j < _now.Length; j++)
            {
                if (_s._pieces[j].Mine == _s._pieces[i].Mine || _now[j].Off || _now[j].Left <= 0) continue;
                var wounds = Shots(i, at, j);
                if (wounds <= 0) continue;
                var worth = Worth(j, wounds, melee: false) * (_now[j].Acted ? 1 : 1 + _s._habits.Fresh);
                if (worth > best && _s._ground.Sees(at, _now[j].At)) (best, to) = (worth, j);
            }
            return (best, to);
        }

        void Shoot(int i, int j) { if (j >= 0) Hurt(i, j, Shots(i, _now[i].At, j), melee: false); }

        double Worth(int j, double wounds, bool melee)
        {
            var share = Math.Min(1, wounds / _now[j].Left);
            var after = (_now[j].Left - Math.Min(wounds, _now[j].Left)) / _s._pieces[j].Starting;
            var breaks = after <= 0.5 ? _s._pieces[j].Morale * (melee ? 0.9 : 0.3) * after * _s._pieces[j].Starting : 0;
            return _s._pieces[j].Points * (Math.Min(wounds, _now[j].Left) * (1 + 0.4 * share * share) + breaks);
        }

        bool On(int i, int k) => _now[i] is { Off: false, Left: > 0, Shaken: false, Late: false } && _edge[i, k] <= _s._battle.Situation.MarkerRange;

        (int Mine, int Theirs) Count(int i, int k)
        {
            var (mine, theirs) = (0, 0);
            for (var x = 0; x < _now.Length; x++) if (x != i && On(x, k)) { if (_s._pieces[x].Mine == _s._pieces[i].Mine) mine++; else theirs++; }
            return (mine, theirs);
        }

        /// <summary>What a unit coming to a marker changes there at the round's end.</summary>
        double Taking(int i, int k, double pays)
        {
            var (mine, theirs) = Count(i, k);
            if (mine > 0) return pays * _s._habits.Second;
            var held = _held[k] * (_s._pieces[i].Mine ? 1 : -1);
            return pays * (theirs > 0 ? 1 : 1 - held + (held > 0 ? 0.15 : 0));
        }

        double Standing(int i, double pays)
        {
            var sum = 0.0;
            for (var k = 0; k < _s._ways.Length; k++) if (On(i, k)) sum += Taking(i, k, pays);
            return sum;
        }

        double Leaving(int i, double pays) => Standing(i, pays);

        double Denying(int j, double share, double pays)
        {
            var sum = 0.0;
            for (var k = 0; k < _s._ways.Length; k++) if (On(j, k)) sum += pays * share * share;
            return sum;
        }

        /// <summary>An average with the swing dice give it.</summary>
        double Roll(double average)
        {
            if (average <= 0) return 0;
            var swing = Math.Sqrt(-2 * Math.Log(1 - _random.NextDouble())) * Math.Cos(2 * Math.PI * _random.NextDouble());
            return Math.Max(0, Math.Round(average + swing * Math.Sqrt(average * Swing)));
        }

        void Hurt(int i, int j, double average, bool melee)
        {
            var wounds = Roll(average);
            if (wounds <= 0) return;
            _now[j].Left -= wounds;
            if (!melee && _now[j].Left > 0 && _now[j].Left <= _s._pieces[j].Starting / 2 && _random.NextDouble() < _s._pieces[j].Morale) _now[j].Shaken = true;
        }

        void Fight(int i, int j)
        {
            var (mine, theirs) = (_now[i].Left, _now[j].Left);
            Hurt(i, j, _s._charge[i * _s._n + j] * Blows(i), melee: true);
            if (_now[j].Left > 0) Hurt(j, i, _s._strike[j * _s._n + i] * Blows(j) * (_now[j].Tired || _now[j].Shaken ? 0.35 : 1), melee: true);
            if (_s._spite[j * _s._n + i] is > 0 and var spite) Hurt(j, i, (theirs - Math.Max(0, _now[j].Left)) * spite, melee: true);
            if (_now[i].Left > 0 && _s._spite[i * _s._n + j] is > 0 and var ours) Hurt(i, j, (mine - _now[i].Left) * ours, melee: true);
            _now[i].Tired = _now[j].Tired = true;
            if (_now[i].Left <= 0 || _now[j].Left <= 0) return;
            var (gave, took) = (theirs - _now[j].Left + _s._pieces[i].Dread, mine - _now[i].Left + _s._pieces[j].Dread);
            if (gave == took) return;
            var loser = gave > took ? j : i;
            if (!_now[loser].Shaken && _random.NextDouble() >= _s._pieces[loser].Morale) return;
            if (_now[loser].Left <= _s._pieces[loser].Starting / 2) _now[loser].Left = 0; else _now[loser].Shaken = true;
        }

        /// <summary>A unit held in Ambush comes in beside a marker, over 9" from every enemy, if one of a few places will have it.</summary>
        void Arrive(int i)
        {
            var size = _s._battle.Situation.Size;
            for (var tries = 0; tries < 6; tries++)
            {
                var goal = _s._ways.Length > 0 ? _s._ways[_random.Next(_s._ways.Length)].Goal : new Point2(size.Width / 2, size.Length / 2);
                var (angle, off) = (_random.NextDouble() * 2 * Math.PI, _random.NextDouble() * 9);
                var at = new Point2(Math.Clamp(goal.X + Math.Cos(angle) * off, 1, size.Width - 1), Math.Clamp(goal.Y + Math.Sin(angle) * off, 1, size.Length - 1));
                if (!_s._ground.Open(at)) continue;
                var near = false;
                for (var j = 0; j < _now.Length && !near; j++) near = _s._pieces[j].Mine != _s._pieces[i].Mine && _now[j] is { Off: false, Left: > 0 } && Gap(i, at, j) <= 9;
                if (near) continue;
                (_now[i].Off, _now[i].Late) = (false, true);
                Move(i, at);
                return;
            }
        }

        /// <summary>The round's end: who holds each marker now.</summary>
        void Close()
        {
            for (var k = 0; k < _held.Length; k++)
            {
                var (mine, theirs) = (false, false);
                for (var i = 0; i < _now.Length; i++) if (On(i, k)) { if (_s._pieces[i].Mine) mine = true; else theirs = true; }
                if (mine && theirs) _held[k] = 0; else if (mine) _held[k] = 1; else if (theirs) _held[k] = -1;
                _scored += _s._eachRound ? _held[k] : 0;
            }
        }

        double Result()
        {
            var lead = _s._eachRound ? _scored : _held.Sum();
            var (mine, theirs) = (0.0, 0.0);
            for (var i = 0; i < _now.Length; i++)
                if (Math.Max(0, _now[i].Left) * _s._pieces[i].Points is var stands) { if (_s._pieces[i].Mine) mine += stands; else theirs += stands; }
            return (lead > 0 ? 1 : lead < 0 ? 0 : 0.5) + 0.04 * Math.Clamp(lead, -3, 3) + 0.05 * (mine - theirs) / Math.Max(1, mine + theirs);
        }
    }
}
