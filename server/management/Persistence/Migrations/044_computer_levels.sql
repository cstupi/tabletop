-- 044_computer_levels.sql: the computer's levels are easy, medium and hard (docs/superpowers/specs/2026-12-27-ai-armies-and-levels-design.md).
-- A seat at the level named normal plays on as medium.
alter table management.participant drop constraint participant_computer_check;
update management.participant set computer = 'medium', name = 'AI · Medium' where computer = 'normal';
alter table management.participant
    add constraint participant_computer_check check (computer is null or (computer in ('easy', 'medium', 'hard') and account_id is null and name is not null));
