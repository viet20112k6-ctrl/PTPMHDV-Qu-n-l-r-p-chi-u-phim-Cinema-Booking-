-- Database: movie_db.
CREATE TABLE IF NOT EXISTS genres(id uuid PRIMARY KEY DEFAULT gen_random_uuid(), name text NOT NULL UNIQUE);
CREATE TABLE IF NOT EXISTS movies(id uuid PRIMARY KEY DEFAULT gen_random_uuid(), title text NOT NULL, description text NOT NULL DEFAULT '',
 duration_minutes integer NOT NULL CHECK(duration_minutes BETWEEN 30 AND 400), rating text NOT NULL, release_date date,
 poster_url text, status text NOT NULL DEFAULT 'ACTIVE' CHECK(status IN ('ACTIVE','HIDDEN','RETIRED')),
 version integer NOT NULL DEFAULT 0, updated_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS movie_genres(movie_id uuid NOT NULL REFERENCES movies(id), genre_id uuid NOT NULL REFERENCES genres(id), PRIMARY KEY(movie_id,genre_id));
CREATE TABLE IF NOT EXISTS outbox_events (
 event_id uuid PRIMARY KEY, aggregate_id uuid NOT NULL, event_type text NOT NULL,
 version integer NOT NULL CHECK(version>0), payload jsonb NOT NULL,
 correlation_id uuid NOT NULL, occurred_at timestamptz NOT NULL DEFAULT now(),
 published_at timestamptz, attempts integer NOT NULL DEFAULT 0 CHECK(attempts>=0), next_attempt_at timestamptz NOT NULL DEFAULT now()
);
CREATE INDEX IF NOT EXISTS ix_outbox_pending ON outbox_events(next_attempt_at) WHERE published_at IS NULL;
CREATE TABLE IF NOT EXISTS processed_events (
 event_id uuid PRIMARY KEY, processed_at timestamptz NOT NULL DEFAULT now()
);
