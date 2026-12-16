CREATE TABLE scores (
  id         TEXT PRIMARY KEY,               -- UUID made by the game, so a retried upload never counts twice
  nickname   TEXT    NOT NULL,
  country    TEXT    NOT NULL DEFAULT '',    -- ISO 3166-1 alpha-2, empty when not given
  map        TEXT    NOT NULL,
  difficulty TEXT    NOT NULL,
  score      INTEGER NOT NULL,
  cores      INTEGER NOT NULL,
  played_at  INTEGER NOT NULL,               -- Unix milliseconds
  created_at INTEGER NOT NULL
);

-- Same order as the game: score, then cores, then whoever got there first.
CREATE INDEX scores_rank ON scores (score DESC, cores DESC, played_at ASC);
CREATE INDEX scores_map_rank ON scores (map, score DESC, cores DESC, played_at ASC);

-- Counts uploads per visitor per minute. Holds a hash, never an IP address.
CREATE TABLE rate_limits (
  bucket TEXT    PRIMARY KEY,
  minute INTEGER NOT NULL,
  hits   INTEGER NOT NULL
);
