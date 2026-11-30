-- 041_closest_target.sql: the grammar the AoF 3.6.1 army books play by (docs/superpowers/specs/2026-11-29-aof-3-6-1-rules-diff.md → Grammar):
-- predicate closest_target ("the closest valid target"); on_fail, a roll's set_condition child that acts on a failure (Reckless Piercing).
alter table management.effect_condition drop constraint if exists effect_condition_kind_check;
alter table management.effect_condition add constraint effect_condition_kind_check check (kind in ('action_taken', 'attack_kind', 'range', 'roll_result',
    'actor_state', 'position_terrain', 'round_number', 'usage_count', 'holds_property', 'most_models', 'at_point', 'weapon_range', 'remaining_size',
    'closest_target'));

alter table management.effect add column on_fail boolean not null default false;
alter table management.effect add constraint effect_on_fail_check check (on_fail = false or kind = 'set_condition');
