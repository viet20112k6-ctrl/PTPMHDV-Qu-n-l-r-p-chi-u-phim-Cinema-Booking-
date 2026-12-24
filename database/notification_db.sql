-- Database: notification_db. No real recipients enclosed.
CREATE TABLE IF NOT EXISTS notification_jobs(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),event_id uuid NOT NULL UNIQUE,
 reservation_id uuid NOT NULL,recipient text NOT NULL,template text NOT NULL,payload jsonb NOT NULL,
 status text NOT NULL DEFAULT 'PENDING' CHECK(status IN ('PENDING','SENT','FAILED')),
 created_at timestamptz NOT NULL DEFAULT now(),sent_at timestamptz,attempts integer NOT NULL DEFAULT 0,next_attempt_at timestamptz NOT NULL DEFAULT now());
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
