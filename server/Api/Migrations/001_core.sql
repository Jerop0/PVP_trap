-- Rune Trap database. Files run once, in order, inside a transaction. Never edit a file that was already used: add a new one.

create table accounts (
    id            uuid primary key default gen_random_uuid(),
    created_at    timestamptz not null default now(),
    last_seen_at  timestamptz not null default now(),
    banned_until  timestamptz,
    ban_reason    text,
    deleted_at    timestamptz
);

create table account_identities (
    id          bigint generated always as identity primary key,
    account_id  uuid not null references accounts(id) on delete cascade,
    provider    text not null check (provider in ('guest', 'password', 'google')),
    subject     text not null,                 -- guest: id, password: lower case user name, google: "sub"
    secret_hash text,                          -- guest and password only
    created_at  timestamptz not null default now(),
    unique (provider, subject),
    unique (account_id, provider)
);

create table sessions (
    token_hash  bytea primary key,             -- sha256; the token itself is never stored
    account_id  uuid not null references accounts(id) on delete cascade,
    created_at  timestamptz not null default now(),
    expires_at  timestamptz not null
);
create index sessions_account on sessions(account_id);
create index sessions_expires on sessions(expires_at);

create table characters (
    id          uuid primary key default gen_random_uuid(),
    account_id  uuid not null unique references accounts(id) on delete cascade,      -- one hero per account
    name        text not null check (char_length(name) between 3 and 16),
    vocation    smallint not null check (vocation between 0 and 3),
    created_at  timestamptz not null default now()
);
create unique index characters_name on characters(lower(name));

create function keep_vocation() returns trigger language plpgsql as $$
begin
    if new.vocation <> old.vocation then raise exception 'the vocation is permanent'; end if;
    return new;
end $$;
create trigger characters_keep_vocation before update on characters for each row execute function keep_vocation();

-- The cloud save. It is the player's own casual progress; ranked modes never read power from it.
create table character_progress (
    character_id uuid primary key references characters(id) on delete cascade,
    revision     bigint not null default 0,
    level        int not null default 1 check (level between 1 and 100),
    xp           int not null default 0,
    gold         bigint not null default 0 check (gold >= 0),
    save         jsonb not null default '{}',
    updated_at   timestamptz not null default now()
);

create table character_stats (
    character_id uuid not null references characters(id) on delete cascade,
    stat         smallint not null,
    value        bigint not null,
    primary key (character_id, stat)
);

create table character_skills (
    character_id uuid not null references characters(id) on delete cascade,
    ability      smallint not null check (ability between 0 and 6),
    rank         smallint not null check (rank between 0 and 5),
    primary key (character_id, ability)
);

create table character_loadouts (
    character_id uuid not null references characters(id) on delete cascade,
    kind         text not null check (kind in ('missions', 'arena')),
    slot1 smallint not null, slot2 smallint not null, slot3 smallint not null, passive smallint not null,
    primary key (character_id, kind),
    check (slot1 <> slot2 and slot2 <> slot3 and slot1 <> slot3)
);

create table inventories (
    character_id uuid not null references characters(id) on delete cascade,
    place        smallint not null,
    item         smallint not null,
    plus         smallint not null check (plus between 0 and 10),
    primary key (character_id, place)
);

create table equipment (
    character_id uuid not null references characters(id) on delete cascade,
    slot         smallint not null check (slot between 0 and 6),
    place        smallint not null,
    primary key (character_id, slot),
    foreign key (character_id, place) references inventories(character_id, place) on delete cascade deferrable initially deferred
);

create table cosmetics (                       -- catalogue, filled from the game rules when the server starts
    id    smallint primary key,
    kind  text not null,
    name  text not null,
    gold  int not null,
    runes int not null
);

create table missions (                        -- catalogue, same idea
    id      text primary key,                  -- 'campaign.0', 'trial.3', 'defense', 'hunt'
    name    text not null,
    kind    text not null,
    enabled boolean not null default true
);

create table mission_progress (
    character_id uuid not null references characters(id) on delete cascade,
    mission_id   text not null references missions(id),
    stars        smallint not null check (stars between 0 and 7),
    primary key (character_id, mission_id)
);

create table achievements (id smallint primary key, name text not null, stat smallint not null, need int not null);
create table player_achievements (
    character_id   uuid not null references characters(id) on delete cascade,
    achievement_id smallint not null references achievements(id),
    claimed_at     timestamptz not null default now(),
    primary key (character_id, achievement_id)
);

-- ---------------- seasons ----------------

create table seasons (
    id           int generated always as identity primary key,
    name         text not null,
    starts_at    timestamptz not null,
    ends_at      timestamptz not null,
    target       bigint not null check (target > 0),
    contribution bigint not null default 0,
    state        text not null default 'active' check (state in ('active', 'finished')),
    outcome      text check (outcome in ('saved', 'fallen')),
    check (ends_at > starts_at)
);
create unique index seasons_one_active on seasons(state) where state = 'active';

create table season_progress (
    season_id   int not null references seasons(id),
    account_id  uuid not null references accounts(id) on delete cascade,
    pass_xp     int not null default 0,
    premium     boolean not null default false,
    primary key (season_id, account_id)
);

-- Best verified result per trial. Playing an easy trial again never adds points.
create table mission_results (
    season_id   int not null references seasons(id),
    account_id  uuid not null references accounts(id) on delete cascade,
    mission_id  text not null references missions(id),
    score       int not null check (score between 0 and 1000),
    stars       smallint not null,
    seconds     real not null,
    run_id      uuid not null unique,
    created_at  timestamptz not null default now(),
    primary key (season_id, account_id, mission_id)
);

create table boss_hunt_results (
    season_id   int not null references seasons(id),
    account_id  uuid not null references accounts(id) on delete cascade,
    week        smallint not null check (week between 1 and 4),
    kills       int not null,
    seconds     real not null,
    run_id      uuid not null unique,
    created_at  timestamptz not null default now(),
    primary key (season_id, account_id, week)
);

create table invasion_events (
    id         bigint generated always as identity primary key,
    season_id  int not null references seasons(id),
    week       smallint not null,
    name       text not null,
    created_at timestamptz not null default now(),
    unique (season_id, week, name)
);

create table invasion_contributions (
    season_id  int not null references seasons(id),
    account_id uuid not null references accounts(id) on delete cascade,
    source     text not null,                  -- 'trial.3' once per season, 'defense.<day>' once per day
    points     int not null,
    created_at timestamptz not null default now(),
    primary key (season_id, account_id, source)
);

create table season_rewards (
    season_id  int not null references seasons(id),
    account_id uuid not null references accounts(id) on delete cascade,
    category   text not null,
    rank       int not null,
    score      int not null,
    primary key (season_id, account_id, category)
);

-- ---------------- duels ----------------

create table matchmaking_queue (
    account_id uuid primary key references accounts(id) on delete cascade,
    mode       text not null,
    rating     int not null,
    joined_at  timestamptz not null default now()
);

create table matches (
    id          uuid primary key,
    season_id   int references seasons(id),
    mode        text not null check (mode in ('ranked', 'casual', 'room')),
    rules       int not null,
    started_at  timestamptz not null,
    finished_at timestamptz not null,
    reason      text not null
);
create index matches_finished on matches(finished_at desc);

create table match_participants (
    match_id   uuid not null references matches(id) on delete cascade,
    side       smallint not null check (side in (0, 1)),
    account_id uuid references accounts(id) on delete set null,
    vocation   smallint not null,
    loadout    text not null,
    primary key (match_id, side)
);
create index match_participants_account on match_participants(account_id);

create table match_results (
    match_id      uuid not null references matches(id) on delete cascade,
    side          smallint not null,
    score         real not null check (score in (0, 0.5, 1)),
    rating_before int,
    rating_change int not null default 0,
    damage        int not null default 0,
    primary key (match_id, side)
);

create table pvp_ratings (
    season_id   int not null references seasons(id),
    account_id  uuid not null references accounts(id) on delete cascade,
    rating      int not null default 1000,
    peak        int not null default 1000,
    wins        int not null default 0,
    losses      int not null default 0,
    draws       int not null default 0,
    streak      int not null default 0,
    best_streak int not null default 0,
    primary key (season_id, account_id)
);

create table leaderboard_entries (
    season_id     int not null references seasons(id),
    category      text not null check (category in ('pvp', 'missions', 'hunt', 'overall')),
    account_id    uuid not null references accounts(id) on delete cascade,
    vocation      smallint not null,
    score         int not null,
    tiebreak      real not null default 0,     -- smaller is better
    previous_rank int,
    updated_at    timestamptz not null default now(),
    primary key (season_id, category, account_id)
);
create index leaderboard_order on leaderboard_entries(season_id, category, score desc, tiebreak);
create index leaderboard_class on leaderboard_entries(season_id, category, vocation, score desc, tiebreak);

-- ---------------- money ----------------

create table currencies (
    account_id uuid primary key references accounts(id) on delete cascade,
    runes      int not null default 0,         -- may go below zero only after a refund
    updated_at timestamptz not null default now()
);

create table currency_transactions (
    id         bigint generated always as identity primary key,
    account_id uuid not null references accounts(id) on delete cascade,
    amount     int not null,
    balance    int not null,
    reason     text not null,
    reference  text not null unique,           -- the same event can never be booked twice
    created_at timestamptz not null default now()
);
create index currency_transactions_account on currency_transactions(account_id, id desc);

create table shop_products (
    sku     text primary key,                  -- the product id in Google Play
    title   text not null,
    runes   int not null check (runes > 0),
    enabled boolean not null default true,
    sort    int not null default 0
);

create table purchases (
    id          uuid primary key default gen_random_uuid(),
    account_id  uuid references accounts(id) on delete set null,
    sku         text not null references shop_products(sku),
    token_hash  bytea not null unique,         -- one purchase token, one grant, one account
    token       text not null,
    order_id    text,
    state       text not null check (state in ('pending', 'granted', 'refunded', 'rejected')),
    consumed    boolean not null default false,
    created_at  timestamptz not null default now(),
    updated_at  timestamptz not null default now()
);
create index purchases_account on purchases(account_id, created_at desc);
create index purchases_order on purchases(order_id);

create table purchase_verifications (
    id          bigint generated always as identity primary key,
    purchase_id uuid not null references purchases(id) on delete cascade,
    result      text not null,
    created_at  timestamptz not null default now()
);

create table refunds (
    id          bigint generated always as identity primary key,
    purchase_id uuid not null unique references purchases(id) on delete cascade,
    runes       int not null,
    reason      text not null,
    created_at  timestamptz not null default now()
);

create table entitlements (
    account_id  uuid not null references accounts(id) on delete cascade,
    cosmetic_id smallint not null references cosmetics(id),
    source      text not null,
    created_at  timestamptz not null default now(),
    primary key (account_id, cosmetic_id)
);

-- Everything given to a player goes through here. The unique key makes "exactly once" a rule of the database.
create table reward_claims (
    id         bigint generated always as identity primary key,
    account_id uuid not null references accounts(id) on delete cascade,
    key        text not null,                  -- 'pass.1.free.5', 'season.1.pvp', 'gift.<id>'
    rewards    jsonb not null,
    delivered  boolean not null default false, -- the phone confirmed that it saved gold and materials
    created_at timestamptz not null default now(),
    unique (account_id, key)
);

-- ---------------- administration ----------------

create table admins (
    id          int generated always as identity primary key,
    username    text not null unique,
    secret_hash text not null,
    role        text not null check (role in ('viewer', 'support', 'manager', 'owner')),
    created_at  timestamptz not null default now()
);

create table admin_sessions (
    token_hash bytea primary key,
    admin_id   int not null references admins(id) on delete cascade,
    expires_at timestamptz not null
);

create table administrative_logs (
    id         bigint generated always as identity primary key,
    admin      text not null,
    action     text not null,
    target     text not null default '',
    old_value  text not null default '',
    new_value  text not null default '',
    reason     text not null,
    created_at timestamptz not null default now()
);
create index administrative_logs_time on administrative_logs(created_at desc);

create table game_config (key text primary key, value text not null, updated_at timestamptz not null default now());

insert into game_config(key, value) values ('maintenance', 'false'), ('announcement', '');
insert into shop_products(sku, title, runes, sort) values
    ('runes_100', '100 Runes', 100, 1), ('runes_550', '550 Runes', 550, 2), ('runes_1200', '1,200 Runes', 1200, 3),
    ('runes_2600', '2,600 Runes', 2600, 4), ('runes_5500', '5,500 Runes', 5500, 5);
