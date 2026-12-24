-- Database: cinema_db.
CREATE TABLE IF NOT EXISTS cinemas(id uuid PRIMARY KEY DEFAULT gen_random_uuid(), name text NOT NULL, address text NOT NULL);
CREATE TABLE IF NOT EXISTS seat_templates(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),name text NOT NULL, layout jsonb NOT NULL,version integer NOT NULL DEFAULT 0);
CREATE TABLE IF NOT EXISTS auditoriums(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),cinema_id uuid NOT NULL REFERENCES cinemas(id),template_id uuid REFERENCES seat_templates(id),name text NOT NULL,format text NOT NULL DEFAULT '2D',active boolean NOT NULL DEFAULT true, UNIQUE(cinema_id,name));
CREATE TABLE IF NOT EXISTS seats(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),auditorium_id uuid NOT NULL REFERENCES auditoriums(id),
 row_number integer NOT NULL CHECK(row_number>0),column_number integer NOT NULL CHECK(column_number>0),label text NOT NULL,
 seat_type text NOT NULL CHECK(seat_type IN ('STANDARD','VIP','COUPLE')),couple_pair_id uuid,
 UNIQUE(auditorium_id,row_number,column_number),UNIQUE(auditorium_id,label));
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
