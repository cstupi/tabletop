// viewer/src/lib/play/combatLogAttacks.ts
// client/src/Core/CombatLog.Attacks.cs: each frame's parent and sequence, read ahead of the log build, and the attack a roll belongs to.

import type { GameEvent, RollRecord, SequenceContext, SequenceStarted, StepCompleted } from '../protocol/wire.generated';
import type { Names } from './names';
import type { AttackTag } from './rollEntry';

const POOLED_MULTIPLIER = 'wound_multiplier_', POOLED_ROLL = 'ignore_';

/** A Guid written as 32 hex digits ("N"), as frame ids are written: null when it is not one. */
export function guidOfN(hex: string): string | null {
  if (!/^[0-9a-f]{32}$/.test(hex)) return null;
  return `${hex.slice(0, 8)}-${hex.slice(8, 12)}-${hex.slice(12, 16)}-${hex.slice(16, 20)}-${hex.slice(20)}`;
}

/** CombatLog.FrameTree: a frame started while others are open is a child of the innermost one still open; a finish or abandonment closes
 * it and any opened inside it, an undo closes those started after its seq. tag names the attack of a roll in a frame: the parent of the
 * innermost `resolve-hits` frame at or above it, else the frame itself; a roll in the attack frame by a step that pushed no `resolve-hits`
 * frame (Unpredictable Fighter at melee-start, beside Impact's roll) gets a tag of its own. A pooled assign (a shooting's or strike's wounds dealt once) names
 * the attack of each roll it made, `ignore_<roll index>_<attack frame>`, and each Deadly attack's `wound_multiplier_<attack frame>`. */
export class FrameTree {
  private readonly parent = new Map<string, string | null>();
  private readonly started = new Map<string, SequenceStarted>();
  private readonly applied = new Map<string, string>();
  private readonly woundMultiplier = new Map<string, number>();   // by attack frame, from its assign steps' `wound_multiplier`
  private readonly pushers = new Set<string>();   // `${frame}|${step}`: the steps that pushed a `resolve-hits` frame, the last completed in its parent before it

  static of(log: readonly GameEvent[]): FrameTree {
    const t = new FrameTree();
    const open: { frame: string; seq: number }[] = [];
    const lastStep = new Map<string, string>();
    const closeFrom = (i: number): void => { if (i >= 0) open.splice(i); };
    const lastIndex = (frame: string): number => { for (let i = open.length - 1; i >= 0; i--) if (open[i]!.frame === frame) return i; return -1; };
    for (const e of log) {
      const p = e.payload;
      if (p.kind === 'sequence_started') {
        if (!t.started.has(p.frameId)) { t.parent.set(p.frameId, open.length > 0 ? open[open.length - 1]!.frame : null); t.started.set(p.frameId, p); }
        const inner = open.length > 0 ? open[open.length - 1]!.frame : null;
        const pusher = inner !== null ? lastStep.get(inner) : undefined;
        if (p.sequence === 'resolve-hits' && inner !== null && pusher !== undefined) t.pushers.add(`${inner}|${pusher}`);
        open.push({ frame: p.frameId, seq: e.seq });
      } else if (p.kind === 'sequence_finished' || p.kind === 'sequence_abandoned') closeFrom(lastIndex(p.frameId));
      else if (p.kind === 'undone') closeFrom(open.findIndex((x) => x.seq > p.toSeq));
      else if (p.kind === 'step_completed') {
        lastStep.set(p.frameId, p.step);
        const times = p.values?.['wound_multiplier'];
        if (times !== undefined && times > 1) t.woundMultiplier.set(t.attackFrame(p.frameId), times);
        for (const [key, x] of Object.entries(p.values ?? {})) {
          const attack = key.startsWith(POOLED_MULTIPLIER) ? guidOfN(key.slice(POOLED_MULTIPLIER.length)) : null;
          if (x > 1 && attack !== null) t.woundMultiplier.set(attack, x);
        }
      }
    }
    return t;
  }

  /** A roll-less step's first applied rule: the rule that dealt the hits a later block of the frame resolves. */
  see(step: StepCompleted): void {
    if (step.rolls.length === 0 && step.applied !== undefined && step.applied.length > 0) this.applied.set(step.frameId, step.applied[0]!);
  }

  private *up(frame: string): Generator<string> {
    for (let f: string | null | undefined = frame; f != null; f = this.parent.get(f)) yield f;
  }

  private sequence(frame: string): string | undefined { return this.started.get(frame)?.sequence; }

  /** The parent of the innermost `resolve-hits` frame at or above the frame, else the frame itself. */
  private attackFrame(frame: string): string {
    for (const f of this.up(frame)) if (this.sequence(f) === 'resolve-hits') return this.parent.get(f) ?? frame;
    return frame;
  }

  /** The attack a pooled assign's roll ignores wounds of: `ignore_<index>_<frame>` for the roll's index in the step. */
  private static pooledAttack(step: StepCompleted, roll: RollRecord): string | null {
    const prefix = `${POOLED_ROLL}${step.rolls.findIndex((r) => r.id === roll.id)}_`;
    for (const key of Object.keys(step.values ?? {})) {
      const attack = key.startsWith(prefix) ? guidOfN(key.slice(prefix.length)) : null;
      if (attack !== null) return attack;
    }
    return null;
  }

  static profile(c: SequenceContext, n: Names): string {
    const seen = new Set<string>(); const out: string[] = [];
    for (const { weapon } of n.weaponsOf(c.weaponIds)) {
      if (seen.has(weapon.name)) continue;
      seen.add(weapon.name);
      const text = weapon.properties.map((p) => (p.parameter !== undefined ? `${p.name}(${p.parameter})` : p.name)).join(', ');
      if (text.length > 0 && !out.includes(text)) out.push(text);
    }
    return out.join(' / ');
  }

  tag(step: StepCompleted, roll: RollRecord, rollContext: SequenceContext, n: Names): AttackTag {
    const pooled = FrameTree.pooledAttack(step, roll);
    let frame = pooled !== null && this.started.has(pooled) ? pooled : this.attackFrame(step.frameId);
    if (step.frameId === frame && roll.roll !== 'hit' && roll.roll !== 'defense' && this.started.has(frame) && !this.pushers.has(`${frame}|${step.step}`)) frame = roll.id;
    const own = this.started.get(frame)?.context;
    const c = own !== undefined && own.actorUnitId !== undefined ? own : rollContext;
    const melee = [...this.up(frame)].some((f) => this.sequence(f) === 'melee');
    const source = this.sequence(frame) === 'attack-sequence' ? null
      : step.frameId === frame && roll.roll !== 'hit' && roll.roll !== 'defense' && step.applied !== undefined && step.applied.length > 0
        ? (step.applied.includes(roll.roll) ? roll.roll : step.applied[0]!)   // Heavy Impact's roll, not the Impact it grants
        : this.applied.get(frame) ?? null;
    return {
      frame, actor: c.actorUnitId !== undefined ? n.unit(c.actorUnitId) : '', targets: c.targetUnitIds.map((u) => n.unit(u)).join(', '), melee, source,
      weapons: [...new Set(c.weaponIds.map((w) => n.weapon(w)))].join(', '), woundMultiplier: this.woundMultiplier.get(frame) ?? 1,
      profile: source === null ? FrameTree.profile(c, n) : '', actorId: c.actorUnitId ?? null,
    };
  }
}
