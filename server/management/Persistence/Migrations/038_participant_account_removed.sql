-- 038_participant_account_removed.sql: a seat outlives its account's deletion. The account delete marks the account's seats with an army in play
-- left and copies the account's name onto them; deleting the account row then clears participant.account_id (on delete set null), so in-progress
-- games go on and replays still read the seat. participant.name is null while the account is linked: the account's name is read then.
alter table management.participant add column name text;
alter table management.participant alter column account_id drop not null,
    drop constraint participant_account_id_fkey,
    add constraint participant_account_id_fkey foreign key (account_id) references management.account(id) on delete set null,
    add constraint participant_account_removed_check check (account_id is not null or (left_at is not null and name is not null));
-- One row per (game, account, team) and one teamless row per account, as 018 declared, among seats that hold an account; seats without one
-- (several deleted accounts on one team) are not compared.
alter table management.participant drop constraint participant_seat_key;
create unique index participant_seat_key on management.participant (game_id, account_id, team_id) nulls not distinct where account_id is not null;
