-- 039_text_only_spells.sql: a spell may be text only. scripts/ArmyBooks writes a spell played false when it cannot translate it (Age of Fantasy
-- 3.6 books carry such spells); PropertySet.SpellsOf leaves it out, so a caster never tries it. Drops 008's check that every spell is played.
alter table management.catalog_entry drop constraint if exists catalog_entry_played_check;
