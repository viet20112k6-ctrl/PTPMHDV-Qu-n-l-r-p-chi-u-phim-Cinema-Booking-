import http from 'k6/http';
import exec from 'k6/execution';
import { check, fail, sleep } from 'k6';
import { Counter } from 'k6/metrics';

const base = __ENV.BASE_URL;
const show = __ENV.SHOWTIME_ID;
const seat = __ENV.SEAT_ID;
const runTag = __ENV.RUN_TAG || 'local';
const tokens = JSON.parse(open(__ENV.TOKEN_FILE));
if (!base || !show || !seat || tokens.length !== 500) throw new Error('Requires isolated test URL, showtime, seat and exactly 500 test JWTs.');

const held = new Counter('seat_held');
const conflicts = new Counter('seat_conflicts');
const unexpected = new Counter('seat_unexpected');
const warmupFailed = new Counter('warmup_failed');
const cold = __ENV.K6_COLD_START === '1';
export const options = {
  scenarios: { contest_same_seat: { executor: 'per-vu-iterations', vus: 500, iterations: 1, maxDuration: '90s' } },
  thresholds: {
    iterations: ['count==500'],
    seat_held: ['count==1'],
    seat_conflicts: ['count==499'],
    seat_unexpected: ['count==0'],
    warmup_failed: ['count==0'],
    checks: ['rate==1'],
  },
  noConnectionReuse: false,
};
http.setResponseCallback(http.expectedStatuses(200, 409));

export function setup() {
  const r = http.get(base + '/api/v1/showtimes/' + show + '/seat-map');
  if (r.status !== 200 || !r.json().some(s => s.seatId === seat && s.status === 'AVAILABLE')) fail('Test seat must be AVAILABLE.');
  return { start: Date.now() + 7000 };
}

export default function (data) {
  const n = exec.vu.idInTest - 1;
  if (!cold) { sleep(n * 0.006); const ready = http.get(base + "/gateway-health"); warmupFailed.add(ready.status === 200 ? 0 : 1); sleep(Math.max(0, (data.start - Date.now()) / 1000)); } else { warmupFailed.add(0); }
  const res = http.post(base + '/api/v1/bookings/hold',
    JSON.stringify({ showtimeId: show, seatIds: [seat], channel: 'ONLINE' }),
    { headers: { Authorization: 'Bearer ' + tokens[n], 'Content-Type': 'application/json', 'Idempotency-Key': 'k6-' + runTag + '-' + n }, timeout: '60s' });
  let success = false, conflict = false;
  try { success = res.status === 200 && res.json('status') === 'HELD' && res.json('items').length === 1; conflict = res.status === 409; } catch (_) {}
  held.add(success ? 1 : 0);
  conflicts.add(conflict ? 1 : 0);
  unexpected.add(success || conflict ? 0 : 1);
  check(res, { 'held or conflict': () => success || conflict });
}