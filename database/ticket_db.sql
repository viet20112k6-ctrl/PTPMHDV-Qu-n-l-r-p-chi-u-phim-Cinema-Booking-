-- Database: ticket_db.
CREATE TABLE IF NOT EXISTS tickets(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),reservation_id uuid NOT NULL,
 reservation_item_id uuid NOT NULL UNIQUE,showtime_id uuid NOT NULL,cinema_id uuid NOT NULL,seat_id uuid NOT NULL,seat_label text NOT NULL,
 owner_id uuid NOT NULL, starts_at timestamptz NOT NULL,ends_at timestamptz NOT NULL,
 qr_signature text NOT NULL,status text NOT NULL CHECK(status IN ('ISSUED','CHECKED_IN','CANCELLED')),
 issued_at timestamptz NOT NULL DEFAULT now(),checked_in_at timestamptz,CHECK(ends_at>starts_at));
CREATE TABLE IF NOT EXISTS checkin_logs(ticket_id uuid PRIMARY KEY REFERENCES tickets(id),staff_id uuid NOT NULL,checked_in_at timestamptz NOT NULL DEFAULT now());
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
