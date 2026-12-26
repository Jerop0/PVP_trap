-- The game became a shooter: up to twenty real players in a match, one season ladder per mode,
-- and rankings of the day, the week and the month that grow with every match.

-- ---------------- players ----------------
drop trigger characters_keep_vocation on characters;
drop function keep_vocation();
alter table characters drop constraint characters_vocation_check;
alter table characters rename column vocation to man;               -- the soldier shown next to the name
update characters set man = 4;
alter table characters alter column man set default 4;
alter table characters add constraint characters_man_check check (man between 0 and 99);

-- What belonged to the old game only.
drop table equipment, inventories, character_skills, character_loadouts, mission_progress, player_achievements, achievements,
    mission_results, boss_hunt_results, invasion_events, invasion_contributions, missions, leaderboard_entries;
alter table seasons drop column target, drop column contribution, drop column outcome;

-- ---------------- matches ----------------
alter table matches drop constraint matches_mode_check;
alter table matches
    add column rated   boolean not null default false,
    add column friends boolean not null default false,              -- a private room: counts for no ranking
    add column map     text not null default '',
    add column event   text not null default '';
update matches set rated = (mode = 'ranked'), friends = (mode = 'room');
update matches set mode = 'duel';
alter table matches add constraint matches_mode_check check (mode in ('duel', 'squad', 'team', 'war', 'showdown', 'bomb'));

alter table match_participants drop constraint match_participants_side_check;
alter table match_participants rename column side to seat;
alter table match_participants rename column vocation to man;
alter table match_participants add column team smallint not null default 0;
update match_participants set team = seat;

alter table match_results rename column side to seat;
alter table match_results
    add column place       smallint not null default 0,
    add column kills       smallint not null default 0,
    add column deaths      smallint not null default 0,
    add column assists     smallint not null default 0,
    add column headshots   smallint not null default 0,
    add column knife       smallint not null default 0,
    add column nade        smallint not null default 0,
    add column sniper      smallint not null default 0,
    add column pistol      smallint not null default 0,
    add column captures    smallint not null default 0,
    add column bombs       smallint not null default 0,
    add column points      int not null default 0,
    add column seconds     real not null default 0,
    add column rank_points int not null default 0,                  -- what went into the rankings
    add column gone        boolean not null default false;          -- left before the end

-- ---------------- season ladders ----------------
alter table pvp_ratings add column mode text not null default 'duel';
alter table pvp_ratings alter column mode drop default;
alter table pvp_ratings drop constraint pvp_ratings_pkey;
alter table pvp_ratings add primary key (season_id, account_id, mode);
create index pvp_ratings_order on pvp_ratings(season_id, mode, rating desc);
update season_rewards set category = 'duel' where category = 'pvp';

-- ---------------- day, week, month ----------------
create table period_scores (
    period     text not null check (period in ('day', 'week', 'month')),
    starts_on  date not null,                                       -- UTC; weeks start on Monday
    mode       text not null,                                       -- one mode, or 'all'
    account_id uuid not null references accounts(id) on delete cascade,
    points     int not null default 0,
    matches    int not null default 0,
    wins       int not null default 0,
    kills      int not null default 0,
    deaths     int not null default 0,
    headshots  int not null default 0,
    reached_at timestamptz not null default now(),                  -- with equal points the one who was first stands higher
    primary key (period, starts_on, mode, account_id)
);
create index period_scores_order on period_scores(period, starts_on, mode, points desc, reached_at);

-- A finished day, week or month is paid once.
create table period_closed (
    period    text not null,
    starts_on date not null,
    closed_at timestamptz not null default now(),
    primary key (period, starts_on)
);
create table period_results (
    period     text not null,
    starts_on  date not null,
    account_id uuid not null references accounts(id) on delete cascade,
    place      int not null,
    points     int not null,
    primary key (period, starts_on, account_id)
);
