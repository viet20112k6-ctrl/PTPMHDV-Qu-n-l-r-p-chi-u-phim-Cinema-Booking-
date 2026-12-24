-- Database: payment_db.
CREATE TABLE IF NOT EXISTS payments(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),reservation_id uuid NOT NULL,user_id uuid NOT NULL,
 method text NOT NULL CHECK(method IN ('MOCK','VNPAY','CASH')),amount numeric(12,0) NOT NULL CHECK(amount>=0),
 status text NOT NULL CHECK(status IN ('PENDING','SUCCESS','FAILED','EXPIRED','REFUND_PENDING','REFUNDED')),
 provider_reference text UNIQUE,idempotency_key text NOT NULL,created_at timestamptz NOT NULL DEFAULT now(),completed_at timestamptz,
 UNIQUE(user_id,idempotency_key));
CREATE UNIQUE INDEX IF NOT EXISTS ux_payment_pending_success ON payments(reservation_id) WHERE status IN ('PENDING','SUCCESS');
CREATE TABLE IF NOT EXISTS invoices(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),reservation_id uuid NOT NULL UNIQUE,payment_id uuid NOT NULL REFERENCES payments(id),total numeric(12,0) NOT NULL CHECK(total>=0),issued_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS payment_callbacks(provider text NOT NULL,callback_id text NOT NULL,payment_id uuid NOT NULL REFERENCES payments(id),received_at timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(provider,callback_id));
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
