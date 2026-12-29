-- 045_computer_large.sql: a computer's seat may bring its large army, 2,000 points of Grimdark Future or 1,500 of Age of Fantasy (issue #211).
-- False is the usual size, which every seat before this has. The points are not kept: they follow the game's rules when the lobby changes them.
alter table management.participant add column computer_large boolean not null default false,
    add constraint participant_computer_large_check check (computer is not null or not computer_large);
