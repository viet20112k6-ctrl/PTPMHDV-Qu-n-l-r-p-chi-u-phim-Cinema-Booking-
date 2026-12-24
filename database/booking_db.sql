-- Database: booking_db.
CREATE TABLE IF NOT EXISTS reservations(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),user_id uuid NOT NULL,showtime_id uuid NOT NULL,
 status text NOT NULL CHECK(status IN ('HELD','PENDING_PAYMENT','CONFIRMED','EXPIRED','CANCELLED','REFUND_PENDING','REFUNDED','EXCHANGE_PENDING','EXCHANGED')),
 channel text NOT NULL CHECK(channel IN ('ONLINE','COUNTER')),total numeric(12,0) NOT NULL CHECK(total>=0),
 created_at timestamptz NOT NULL DEFAULT now(),expires_at timestamptz NOT NULL,version integer NOT NULL DEFAULT 0,
 exchanged_from_id uuid REFERENCES reservations(id));
CREATE UNIQUE INDEX IF NOT EXISTS ux_one_online_hold ON reservations(user_id,showtime_id) WHERE channel='ONLINE' AND status IN ('HELD','PENDING_PAYMENT');
CREATE TABLE IF NOT EXISTS reservation_items(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),reservation_id uuid NOT NULL REFERENCES reservations(id),
 seat_id uuid NOT NULL,label text NOT NULL,locked_price numeric(12,0) NOT NULL CHECK(locked_price>=0),
 UNIQUE(reservation_id,seat_id));
CREATE TABLE IF NOT EXISTS active_seat_claims(showtime_id uuid NOT NULL,seat_id uuid NOT NULL,reservation_id uuid NOT NULL REFERENCES reservations(id),
 status text NOT NULL CHECK(status IN ('HELD','SOLD')),expires_at timestamptz,
 PRIMARY KEY(showtime_id,seat_id),CHECK((status='HELD' AND expires_at IS NOT NULL) OR (status='SOLD' AND expires_at IS NULL)));
CREATE INDEX IF NOT EXISTS ix_held_expiry ON active_seat_claims(expires_at) WHERE status='HELD';
CREATE TABLE IF NOT EXISTS refund_policies(id integer PRIMARY KEY CHECK(id=1),full_hours integer NOT NULL CHECK(full_hours>=0),
 partial_hours integer NOT NULL CHECK(partial_hours>=0),partial_percent numeric(5,2) NOT NULL CHECK(partial_percent BETWEEN 0 AND 100),
 exchange_fee numeric(12,0) NOT NULL CHECK(exchange_fee>=0),CHECK(full_hours>partial_hours));
INSERT INTO refund_policies(id,full_hours,partial_hours,partial_percent,exchange_fee) VALUES(1,24,2,50,10000) ON CONFLICT DO NOTHING;
CREATE TABLE IF NOT EXISTS refund_requests(id uuid PRIMARY KEY DEFAULT gen_random_uuid(),reservation_id uuid NOT NULL REFERENCES reservations(id),
 amount numeric(12,0) NOT NULL CHECK(amount>=0),status text NOT NULL CHECK(status IN ('PENDING','SUCCESS','FAILED')),
 created_at timestamptz NOT NULL DEFAULT now());
CREATE TABLE IF NOT EXISTS idempotency_keys(user_id uuid NOT NULL,operation text NOT NULL,key text NOT NULL,
 request_hash text NOT NULL,result_id uuid NOT NULL,created_at timestamptz NOT NULL DEFAULT now(),PRIMARY KEY(user_id,operation,key));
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
