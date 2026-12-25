-- Battles with guns: one ladder per mode, up to twenty places in a match, bots in empty places.

alter table matches drop constraint matches_mode_check;
alter table matches
    add column rated   boolean not null default false,
    add column friends boolean not null default false,       -- a private room: never rated
    add column bots    smallint not null default 0,
    add column map     text not null default '';
update matches set rated = (mode = 'ranked'), friends = (mode = 'room');
update matches set mode = 'duel';
alter table matches add constraint matches_mode_check check (mode in ('duel', 'squad', 'team', 'war', 'showdown', 'raid'));

-- Only real players are stored. "seat" is the place in the battle.
alter table match_participants drop constraint match_participants_side_check;
alter table match_participants rename column side to seat;
alter table match_participants add column team smallint not null default 0;
update match_participants set team = seat;

alter table match_results rename column side to seat;
alter table match_results
    add column place   smallint not null default 0,          -- showdown: 1 = last one standing
    add column kills   smallint not null default 0,
    add column deaths  smallint not null default 0,
    add column assists smallint not null default 0,
    add column traps   smallint not null default 0,
    add column points  int not null default 0,
    add column gone    boolean not null default false;       -- left before the end

alter table pvp_ratings add column mode text not null default 'duel';
alter table pvp_ratings alter column mode drop default;
alter table pvp_ratings drop constraint pvp_ratings_pkey;
alter table pvp_ratings add primary key (season_id, account_id, mode);

alter table leaderboard_entries drop constraint leaderboard_entries_category_check;
update leaderboard_entries set category = 'duel' where category = 'pvp';
update season_rewards set category = 'duel' where category = 'pvp';
alter table leaderboard_entries add constraint leaderboard_entries_category_check
    check (category in ('duel', 'squad', 'team', 'war', 'showdown', 'missions', 'hunt', 'overall'));

alter table character_loadouts
    add column gun  smallint not null default 0,
    add column side smallint not null default 8;
create table character_guns (
    character_id uuid not null references characters(id) on delete cascade,
    gun          smallint not null,
    rank         smallint not null check (rank between 0 and 10),
    primary key (character_id, gun)
);
