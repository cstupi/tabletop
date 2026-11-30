-- 040_army_edition_unchecked.sql: an army's edition is any edition of its game system. The import's catalog lookup (RuleSets) is what
-- validates (game_system, edition); a rule set added to the catalog needs no migration. Drops 023's check that edition is '3.5' or '3.6'.
alter table management.army drop constraint if exists army_edition_check;
