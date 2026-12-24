-- Database: report_db.
CREATE TABLE IF NOT EXISTS revenue_by_movie_daily(movie_id uuid NOT NULL,day date NOT NULL,movie_title text NOT NULL,
 gross numeric(12,0) NOT NULL DEFAULT 0,refunded numeric(12,0) NOT NULL DEFAULT 0,tickets_sold integer NOT NULL DEFAULT 0,
 PRIMARY KEY(movie_id,day));
CREATE TABLE IF NOT EXISTS showtime_stats(showtime_id uuid PRIMARY KEY,movie_id uuid NOT NULL,starts_at timestamptz NOT NULL,
 gross numeric(12,0) NOT NULL DEFAULT 0,refunded numeric(12,0) NOT NULL DEFAULT 0,tickets_sold integer NOT NULL DEFAULT 0,
 seats_total integer NOT NULL DEFAULT 0 CHECK(seats_total>=0));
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
