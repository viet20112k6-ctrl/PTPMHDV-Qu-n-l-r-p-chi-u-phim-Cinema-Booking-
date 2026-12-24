-- Database: showtime_db.
CREATE EXTENSION IF NOT EXISTS btree_gist;
CREATE TABLE IF NOT EXISTS showtimes(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),
 movie_id uuid NOT NULL, auditorium_id uuid NOT NULL, starts_at timestamptz NOT NULL, ends_at timestamptz NOT NULL,
 base_price numeric(12,0) NOT NULL CHECK(base_price>=0), format text NOT NULL,
 status text NOT NULL DEFAULT 'OPEN' CHECK(status IN ('OPEN','CANCELLED','ENDED')),
 version integer NOT NULL DEFAULT 0, CHECK(ends_at>starts_at),
 CONSTRAINT ex_showtime_overlap EXCLUDE USING gist(auditorium_id WITH =,tstzrange(starts_at,ends_at,'[)') WITH &&) WHERE(status<>'CANCELLED'));
CREATE TABLE IF NOT EXISTS price_rules(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),name text NOT NULL,
 seat_type text NOT NULL CHECK(seat_type IN ('STANDARD','VIP','COUPLE')),day_type text NOT NULL CHECK(day_type IN ('WEEKDAY','WEEKEND','HOLIDAY','ANY')),
 time_from time,time_to time,format text, multiplier numeric(8,4) NOT NULL CHECK(multiplier>0),
 surcharge numeric(12,0) NOT NULL CHECK(surcharge>=0),priority integer NOT NULL DEFAULT 0,active boolean NOT NULL DEFAULT true,
 CHECK((time_from IS NULL)=(time_to IS NULL)),CHECK(time_from IS NULL OR time_from<>time_to));
CREATE TABLE IF NOT EXISTS holidays(day date PRIMARY KEY,name text NOT NULL);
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
