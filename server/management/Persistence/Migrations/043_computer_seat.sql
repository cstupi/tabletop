-- 043_computer_seat.sql: a seat the computer plays (docs/superpowers/specs/2026-12-26-ai-opponent-design.md, issue #38).
-- participant.computer is its level; null on a person's seat. Such a row holds no account and has not left, and its name is the one shown
-- ("AI · Normal"). A team holds one at most.
alter table management.participant add column computer text,
    add constraint participant_computer_check check (computer is null or (computer in ('easy', 'normal') and account_id is null and name is not null)),
    drop constraint participant_account_removed_check,
    add constraint participant_account_removed_check check (account_id is not null or computer is not null or (left_at is not null and name is not null));
create unique index participant_computer_key on management.participant (team_id) where computer is not null;
