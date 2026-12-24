using System.Diagnostics;
using Confluent.Kafka;
using Confluent.Kafka.Admin;
using DAL;
using Dapper;
using Model;
using Npgsql;
using Testcontainers.PostgreSql;
using Testcontainers.Redis;
using Testcontainers.Kafka;

using var deadline = new CancellationTokenSource(TimeSpan.FromMinutes(15));
var ct = deadline.Token;
var root = Path.GetFullPath(args.Length > 0 ? args[0] : Directory.GetCurrentDirectory());
var schemas = Directory.GetFiles(Path.Combine(root, "database"), "csdl_*.sql");
if (schemas.Length != 9) throw new InvalidOperationException("Cần đủ 9 schema.");
await using var pg = new PostgreSqlBuilder("postgres:16").WithDatabase("postgres")
    .WithUsername("cinema_test").WithPassword(Guid.NewGuid().ToString("N")).Build();
await using var redis = new RedisBuilder("redis:7-alpine").Build();
await using var kafka = new KafkaBuilder("confluentinc/cp-kafka:7.8.0").Build();
await Task.WhenAll(pg.StartAsync(ct), redis.StartAsync(ct), kafka.StartAsync(ct));
int passed = 0;
void Check(bool ok, string message) {
    if (!ok) throw new InvalidOperationException(message);
    Console.WriteLine($"PASS {++passed}: {message}");
}
var strings = new Dictionary<string, string>();
await using (var admin = new NpgsqlConnection(pg.GetConnectionString())) {
    await admin.OpenAsync(ct);
    foreach (string schema in schemas) {
        var db = Path.GetFileNameWithoutExtension(schema) + "_test";
        if (!System.Text.RegularExpressions.Regex.IsMatch(db, "^csdl_[a-z_]+_test$")) throw new InvalidOperationException("Tên CSDL không hợp lệ.");
        await admin.ExecuteAsync(new CommandDefinition($"CREATE DATABASE \"{db}\"", cancellationToken: ct));
        var connection = new NpgsqlConnectionStringBuilder(pg.GetConnectionString()) { Database = db }.ConnectionString;
        strings[db] = connection;
        await using var conn = new NpgsqlConnection(connection);
        await conn.OpenAsync(ct);
        var sql = await File.ReadAllTextAsync(schema, ct);
        await conn.ExecuteAsync(new CommandDefinition(sql, cancellationToken: ct));
        await conn.ExecuteAsync(new CommandDefinition(sql, cancellationToken: ct));
        Check(await conn.ExecuteScalarAsync<int>("SELECT count(*)::int FROM information_schema.tables WHERE table_schema='public'") > 0, $"Schema {db} khởi tạo hai lần");
    }
}
await using (var locks = new RedisSeatLocks(redis.GetConnectionString())) {
    var show = Guid.NewGuid(); var seat = Guid.NewGuid(); var free = Guid.NewGuid();
    var owners = Enumerable.Range(0, 500).Select(_ => Guid.NewGuid()).ToArray();
    var results = await Task.WhenAll(owners.Select(async owner => (owner, ok: await locks.Acquire(show, owner, [seat], TimeSpan.FromSeconds(30)))));
    Check(results.Count(x => x.ok) == 1, "Redis Lua: 1/500 người giữ được ghế");
    var winner = results.Single(x => x.ok).owner;
    var other = Guid.NewGuid();
    await locks.Release(show, other, [seat]);
    Check(!await locks.Acquire(show, other, [seat, free], TimeSpan.FromSeconds(30)), "Không lấy được nhóm ghế nếu một ghế đã giữ");
    Check(await locks.Acquire(show, other, [free], TimeSpan.FromSeconds(30)), "Không để khóa một phần khi thất bại");
    await locks.Release(show, winner, [seat]);
    Check(await locks.Acquire(show, other, [seat], TimeSpan.FromMilliseconds(400)), "Chủ khóa giải phóng ghế");
    await Task.Delay(700, ct);
    Check(await locks.Acquire(show, winner, [seat], TimeSpan.FromSeconds(30)), "Redis tự hết hạn");
}
await using (var gatewayA = new CinemaGateway.RedisGatewayLimiter(redis.GetConnectionString()))
await using (var gatewayB = new CinemaGateway.RedisGatewayLimiter(redis.GetConnectionString())) {
    var identity = Guid.NewGuid().ToString();
    var ttl = TimeSpan.FromSeconds(5);
    await Task.WhenAll(gatewayA.Check("ci-warm-a",identity,3,ttl),gatewayB.Check("ci-warm-b",identity,3,ttl));
    var decisions = await Task.WhenAll(Enumerable.Range(0, 20).Select(i => (i % 2 == 0 ? gatewayA : gatewayB).Check("ci-hold", identity, 3, ttl)));
    Check(decisions.Count(x => x.Allowed) == 3 && decisions.Where(x=>!x.Allowed).All(x=>x.RetryAfter>0), "Redis giới hạn chung 3/20 qua hai Gateway");
    Check((await gatewayB.Check("ci-hold", Guid.NewGuid().ToString(), 3, ttl)).Allowed, "Giới hạn không ảnh hưởng tài khoản khác");
    await Task.Delay(5200, ct);
    Check((await gatewayA.Check("ci-hold", identity, 3, ttl)).Allowed, "Redis giới hạn tự hết hạn");
}
await using (var db = new PostgresDatabase(strings["csdl_dat_ve_test"])) {
    var bookings = new BookingRepository(db);
    var show = Guid.NewGuid(); var seat = Guid.NewGuid();
    Reservation New(Guid s, int secs = 120) => new(Guid.NewGuid(), Guid.NewGuid(), show, "HELD", 75000, DateTimeOffset.UtcNow.AddSeconds(secs), 1, [new(Guid.NewGuid(), s, "A1", 75000)]);
    var candidates = Enumerable.Range(0, 20).Select(_ => New(seat)).ToArray();
    var results = await Task.WhenAll(candidates.Select(async r => {
        try { return await bookings.Hold(r, "ONLINE", r.Id.ToString(), "test"); }
        catch (BusinessException ex) when (ex.Status == 409) { return null; }
    }));
    Check(results.Count(x => x is not null) == 1, "PostgreSQL: 1/20 giao dịch giữ được cùng ghế");
    var winner = results.Single(x => x is not null)!;
    Check((await bookings.Idempotent(winner.UserId, winner.Id.ToString(), "test"))?.Id == winner.Id, "Khóa chống lặp trả đúng đơn");
    Check(await bookings.Find(Guid.NewGuid(), winner.Id) is null, "Không đọc được đơn của người khác");
    Check((await bookings.Cancel(winner.UserId, winner.Id)).Status == "CANCELLED", "Hủy đơn và nhả ghế");
    var expiring = New(seat, -1);
    await bookings.Hold(expiring, "ONLINE", expiring.Id.ToString(), "test");
    Check(await bookings.Expire() == 1 && (await bookings.Find(expiring.UserId, expiring.Id))?.Status == "EXPIRED", "Worker hết hạn PostgreSQL");
    Check((await bookings.Active(show)).Count == 0, "Không còn ghế giữ sau khi hết hạn");
    await using var c = await db.OpenAsync(ct);
    Check(await c.ExecuteScalarAsync<int>("SELECT count(*)::int FROM su_kien_cho_gui WHERE loai_su_kien='booking.expired' AND ma_doi_tuong=@Id", new { expiring.Id }) == 1, "Outbox hết hạn đúng một bản ghi");
}
var bootstrap = kafka.GetBootstrapAddress();
var topic = "cinema.test." + Guid.NewGuid().ToString("N");
using (var admin = new AdminClientBuilder(new AdminClientConfig { BootstrapServers = bootstrap }).Build()) {
    await admin.CreateTopicsAsync([new TopicSpecification { Name = topic, NumPartitions = 1, ReplicationFactor = 1 }]);
}
using (var producer = new ProducerBuilder<string, string>(new ProducerConfig { BootstrapServers = bootstrap, EnableIdempotence = true }).Build())
using (var consumer = new ConsumerBuilder<string, string>(new ConsumerConfig { BootstrapServers = bootstrap, GroupId = topic, AutoOffsetReset = AutoOffsetReset.Earliest, EnableAutoCommit = false }).Build()) {
    var id = Guid.NewGuid().ToString();
    await producer.ProduceAsync(topic, new Message<string, string> { Key = id, Value = "booking.confirmed" }, ct);
    consumer.Subscribe(topic);
    using var consumeDeadline = CancellationTokenSource.CreateLinkedTokenSource(ct);
    consumeDeadline.CancelAfter(TimeSpan.FromSeconds(60));
    var message = consumer.Consume(consumeDeadline.Token);
    Check(message.Message.Key == id && message.Message.Value == "booking.confirmed", "Kafka gửi/nhận đúng sự kiện");
    consumer.Commit(message); consumer.Close();
}
Console.WriteLine($"Tổng {passed} kiểm tra hạ tầng trực tiếp đạt; bắt đầu HTTP end-to-end trên container.");
var start = new ProcessStartInfo("pwsh") { WorkingDirectory = root, UseShellExecute = false };
foreach(var arg in new[] {"-NoProfile", "-File", Path.Combine(root, "tests", "test-auth.ps1"), "-RealDatabase", "-RealExtended"}) start.ArgumentList.Add(arg);
foreach (var pair in new Dictionary<string,string> {
    ["ConnectionStrings__ServiceDb"] = "csdl_xac_thuc_test", ["MovieTestConnectionString"] = "csdl_phim_test", ["CinemaTestConnectionString"] = "csdl_rap_test",
    ["ShowtimeTestConnectionString"] = "csdl_suat_chieu_test", ["BookingTestConnectionString"] = "csdl_dat_ve_test", ["PaymentTestConnectionString"] = "csdl_thanh_toan_test", ["TicketTestConnectionString"] = "csdl_ve_test", ["ReportTestConnectionString"] = "csdl_bao_cao_test", ["NotificationTestConnectionString"] = "csdl_thong_bao_test"
}) start.Environment[pair.Key] = strings[pair.Value];
start.Environment["BookingTestRedis"] = redis.GetConnectionString();
start.Environment["Kafka__BootstrapServers"] = bootstrap;
using var process = Process.Start(start) ?? throw new InvalidOperationException("Không chạy được bộ kiểm thử HTTP.");
try { await process.WaitForExitAsync(ct); } finally { if (!process.HasExited) process.Kill(entireProcessTree: true); }
Check(process.ExitCode == 0, "API, thanh toán, Saga, hóa đơn, vé và soát vé trên hạ tầng thật");
Console.WriteLine($"PASSED {passed} infrastructure checks.");