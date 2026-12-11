-- 042_slot_upgrade.sql: moving an upgrade to another model (docs/superpowers/specs/2026-12-10-move-upgrade-design.md, issue #103).
-- model_slot.recipe: what the slot holds and where each piece came from (ArmyUpgrades.SlotRecipe), written at import; null for a slot
-- imported before, which then shows no move. weapon.ordinal, slot_property.ordinal: their order within the slot. A move rewrites these
-- rows, so the physical order (ctid) the reads used before stops being their order; the backfill keeps today's.
alter table management.model_slot add column recipe jsonb;
alter table management.weapon add column ordinal int;
alter table management.slot_property add column ordinal int;
update management.weapon w set ordinal = o.n
  from (select id, row_number() over (partition by slot_id order by ctid)::int as n from management.weapon) o where o.id = w.id;
update management.slot_property sp set ordinal = o.n
  from (select slot_id, name, row_number() over (partition by slot_id order by ctid)::int as n from management.slot_property) o
  where o.slot_id = sp.slot_id and o.name = sp.name;
