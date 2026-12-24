param([switch]$RealDatabase,[switch]$RealExtended,[switch]$IncludeMovies,[switch]$IncludeCinema,[switch]$IncludeShowtime,[switch]$IncludeBooking,[switch]$ShortHoldTest,[switch]$LoadTest,[string]$K6Exe="k6",[switch]$IncludePayment,[switch]$IncludeSaga,[switch]$SagaExpiryTest,[switch]$IncludeInvoice,[switch]$IncludeTickets,[switch]$IncludeCheckin,[switch]$IncludeNotifications,[switch]$IncludeRefunds,[switch]$IncludeExchange,[switch]$ExchangeExpiryTest,[switch]$IncludeReport,[switch]$IncludeExport,[switch]$RateTest,[switch]$SeedTest)
$ErrorActionPreference='Stop'
if($RealExtended){if(!$RealDatabase){throw "RealExtended chỉ chạy trên CSDL test được tạo bởi Testcontainers."};$IncludeCheckin=$true;if($env:ReportTestConnectionString -notmatch "Database=csdl_bao_cao_test(?:;|$)" -or $env:NotificationTestConnectionString -notmatch "Database=csdl_thong_bao_test(?:;|$)"){throw "Thiếu CSDL report/notification test riêng."}}
if($SeedTest){$IncludeShowtime=$true;if($RealDatabase){throw "Seed test chỉ chạy trên kho bộ nhớ."}}
if($RateTest){$IncludeBooking=$true}
if($IncludeExport){$IncludeReport=$true}
if($IncludeReport){$IncludeExchange=$true;if($RealDatabase){throw "Kiểm thử báo cáo lượt này dùng bridge bộ nhớ."}}
if($ExchangeExpiryTest){if($RealDatabase){throw "Thử hết hạn đổi vé chỉ dùng bộ nhớ."};$IncludeTickets=$true;$ShortHoldTest=$true}
if($IncludeExchange){$IncludeRefunds=$true}
if($IncludeRefunds){$IncludeCheckin=$true;if($RealDatabase){throw "Kiểm thử hoàn vé tại lượt này dùng bridge bộ nhớ."}}
if($IncludeNotifications){$IncludeTickets=$true;if($RealDatabase){throw "Kiểm thử SMTP cục bộ này dùng bridge bộ nhớ."}}
if($IncludeCheckin){$IncludeTickets=$true}
if($IncludeTickets){$IncludeInvoice=$true}
if($IncludeInvoice){$IncludeSaga=$true}
if($SagaExpiryTest){if($RealDatabase){throw "Kiểm thử Saga hết hạn chỉ dùng kho thử bộ nhớ."};$IncludeSaga=$true;$ShortHoldTest=$true}
if($IncludeSaga){$IncludePayment=$true}
if($IncludePayment){$IncludeBooking=$true;if( $ShortHoldTest -and !$SagaExpiryTest -and !$ExchangeExpiryTest){throw "Không dùng TTL ngắn kiểm thử thanh toán."}}
if($LoadTest){if($ShortHoldTest){throw "Không dùng TTL ngắn cho k6."};$IncludeBooking=$true}
if($ShortHoldTest){if($RealDatabase){throw "Chế độ hết hạn ngắn chỉ dành cho bộ nhớ kiểm thử."};$IncludeBooking=$true}
if($IncludeBooking){$IncludeShowtime=$true}
if($IncludeShowtime){$IncludeCinema=$true;$IncludeMovies=$true}
[Console]::OutputEncoding=[Text.UTF8Encoding]::new()
$root=Split-Path $PSScriptRoot -Parent
function Get-Port {$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$l.Start();try{return $l.LocalEndpoint.Port}finally{$l.Stop()}}
$ap=Get-Port;$gp=Get-Port;$fp=Get-Port;$mp=Get-Port;$cp=Get-Port;$sp=Get-Port;$bp=Get-Port;$pp=Get-Port;$tp=Get-Port;$np=Get-Port;$rp=Get-Port;$smtpPort=Get-Port
$auth="http://127.0.0.1:$ap";$gateway="http://127.0.0.1:$gp";$front="http://127.0.0.1:$fp";$movie="http://127.0.0.1:$mp";$cinema="http://127.0.0.1:$cp";$showtime="http://127.0.0.1:$sp";$booking="http://127.0.0.1:$bp";$payment="http://127.0.0.1:$pp";$ticket="http://127.0.0.1:$tp";$notification="http://127.0.0.1:$np";$report="http://127.0.0.1:$rp"
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:Gateway__HoldPerMinute=if($RateTest){"3"}else{"1000"}
$env:Logging__LogLevel__Yarp="Warning";$env:Logging__LogLevel__System__Net__Http__HttpClient="Warning"
$env:Secrets__Jwt=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Service__Name='auth'
$env:Service__RequireDatabase=if($RealDatabase){'true'}else{'false'}
$env:Gateway__RequireRedis=if($RealDatabase -and $IncludeBooking){"true"}else{"false"};if(!$RealDatabase){$env:Redis__Connection=""}
$env:Auth__UseMemoryForTests=if($RealDatabase){'false'}else{'true'}
# RealDatabase only accepts explicit isolated DB configuration; never run against user data.
if($RealDatabase -and $IncludeTickets -and (!$env:TicketTestConnectionString -or $env:TicketTestConnectionString -notmatch 'Database=csdl_ve_test(?:;|$)')){throw 'Cần TicketTestConnectionString cho CSDL riêng csdl_ve_test.'}
if($RealDatabase -and $IncludePayment -and (!$env:PaymentTestConnectionString -or $env:PaymentTestConnectionString -notmatch 'Database=csdl_thanh_toan_test(?:;|$)')){throw 'Cần PaymentTestConnectionString cho CSDL riêng csdl_thanh_toan_test.'}
if($RealDatabase -and $IncludeBooking -and (!$env:BookingTestConnectionString -or $env:BookingTestConnectionString -notmatch 'Database=csdl_dat_ve_test(?:;|$)' -or !$env:BookingTestRedis)){throw 'Cần BookingTestConnectionString cho CSDL riêng csdl_dat_ve_test và BookingTestRedis cho Redis thử nghiệm riêng.'}
if($RealDatabase -and $IncludeShowtime -and (!$env:ShowtimeTestConnectionString -or $env:ShowtimeTestConnectionString -notmatch 'Database=csdl_suat_chieu_test(?:;|$)')){throw 'Cần ShowtimeTestConnectionString cho CSDL riêng csdl_suat_chieu_test.'}
if($RealDatabase -and $IncludeCinema -and (!$env:CinemaTestConnectionString -or $env:CinemaTestConnectionString -notmatch 'Database=csdl_rap_test(?:;|$)')){throw 'Cần CinemaTestConnectionString cho CSDL riêng csdl_rap_test.'}
if($RealDatabase -and $IncludeMovies -and (!$env:MovieTestConnectionString -or $env:MovieTestConnectionString -notmatch 'Database=csdl_phim_test(?:;|$)')){throw 'Cần MovieTestConnectionString cho CSDL riêng csdl_phim_test.'}
if($RealDatabase -and (!$env:ConnectionStrings__ServiceDb -or $env:ConnectionStrings__ServiceDb -notmatch 'Database=csdl_xac_thuc_test(?:;|$)')){throw 'Cần CSDL thử nghiệm csdl_xac_thuc_test riêng đã khởi tạo schema.'}
$tag=[Guid]::NewGuid().ToString('N')
$env:Auth__BootstrapAdminEmail="admin-$tag@example.test"
$env:Auth__BootstrapAdminPassword=[Guid]::NewGuid().ToString('N')
$env:ReverseProxy__Clusters__auth__Destinations__default__Address="$auth/"
$env:ReverseProxy__Clusters__frontend__Destinations__default__Address="$front/"
$env:ReverseProxy__Clusters__movie__Destinations__default__Address="$movie/"
$env:ReverseProxy__Clusters__cinema__Destinations__default__Address="$cinema/"
$env:ReverseProxy__Clusters__showtime__Destinations__default__Address="$showtime/"
$env:Services__Movie="$movie/";$env:Services__Cinema="$cinema/";$env:Services__Showtime="$showtime/"
$env:ReverseProxy__Clusters__booking__Destinations__default__Address="$booking/"
$env:ReverseProxy__Clusters__payment__Destinations__default__Address="$payment/";$env:ReverseProxy__Clusters__ticket__Destinations__default__Address="$ticket/";$env:ReverseProxy__Clusters__notification__Destinations__default__Address="$notification/";$env:ReverseProxy__Clusters__report__Destinations__default__Address="$report/";$env:Services__Auth="$auth/";$env:Services__Ticket="$ticket/";$env:Services__Payment="$payment/";$env:Secrets__TicketQr=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48));$env:Services__Booking="$booking/";$env:Secrets__PaymentCallback=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48));$env:Secrets__InternalService=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48));$env:Secrets__SagaTestBridge=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48));$env:Saga__UseTestBridge=if($IncludeSaga -and !$RealDatabase){"true"}else{"false"}
$procs=@();$passed=0
$window=@{};if($IsWindows){$window.WindowStyle="Hidden"}
function Start-App($folder,$dll,$url,$suffix=""){
 $dir=Join-Path $root "RapChieuPhim/$folder"
 $env:ASPNETCORE_URLS=$url
 $p=Start-Process dotnet -ArgumentList @((Join-Path $dir "bin/Debug/net10.0/$dll")) -WorkingDirectory $dir @window -PassThru -RedirectStandardOutput "$PSScriptRoot/test-$folder$suffix.stdout.log" -RedirectStandardError "$PSScriptRoot/test-$folder$suffix.stderr.log"
 return $p
}
function Events($address,$type,$correlation){$response=Invoke-WebRequest "$address/__test/events" -Headers @{'X-Saga-Test-Key'=$env:Secrets__SagaTestBridge} -SkipHttpErrorCheck;if($response.StatusCode -ne 200){throw 'Không đọc được Outbox thử.'};return @($response.Content|ConvertFrom-Json|Where-Object {$_.type -eq $type -and $_.correlationId -eq $correlation})}
function Deliver($address,$event){$r=Invoke-WebRequest "$address/__test/events/consume" -Method Post -ContentType 'application/json' -Headers @{'X-Saga-Test-Key'=$env:Secrets__SagaTestBridge} -Body (ConvertTo-Json $event -Depth 30 -Compress) -SkipHttpErrorCheck;if($r.StatusCode -ne 204){throw "Saga test dispatch failed $($r.StatusCode) $($r.Content)"};$script:passed++;Write-Host "PASS consume $($event.type) -> 204"}
function Wait-Order($id,$token,$status){for($i=0;$i -lt 120;$i++){$r=Invoke-WebRequest "$gateway/api/v1/bookings/$id" -Headers @{Authorization="Bearer $token"} -SkipHttpErrorCheck;if($r.StatusCode -eq 200 -and ($r.Content|ConvertFrom-Json).status -eq $status){$script:passed++;Write-Host "PASS order -> $status";return};Start-Sleep -Milliseconds 500};throw "Order did not become $status"}
function Wait-Ready($url){for($i=0;$i -lt 40;$i++){try{$r=Invoke-WebRequest $url -TimeoutSec 2 -SkipHttpErrorCheck;if($r.StatusCode -eq 200){return}}catch{};Start-Sleep -Milliseconds 500};throw "Không khởi động: $url"}
function Wait-Projection($path,$token,$count=1){if(!$RealDatabase){return};for($i=0;$i -lt 120;$i++){$r=Invoke-WebRequest "$gateway$path" -Headers @{Authorization="Bearer $token"} -SkipHttpErrorCheck;if($r.StatusCode -eq 200 -and @($r.Content|ConvertFrom-Json).Count -ge $count){return};Start-Sleep -Milliseconds 500};throw "Projection chưa sẵn sàng: $path"}
function Call($method,$path,$expected,$body=$null,$token=$null,$base=$gateway,$idemKey=$null){
 $args=@{Uri="$base$path";Method=$method;SkipHttpErrorCheck=$true;TimeoutSec=15}
 if($token){$args.Headers=@{Authorization="Bearer $token"}};if($idemKey){if(!$args.Headers){$args.Headers=@{}};$args.Headers["Idempotency-Key"]=$idemKey}
 if($null -ne $body){$args.ContentType='application/json';$args.Body=ConvertTo-Json $body -Compress}
 $r=Invoke-WebRequest @args
 if($r.StatusCode -ne $expected){throw "$method $path - mong đợi $expected, nhận $($r.StatusCode): $($r.Content)"}
 $script:passed++;Write-Host "PASS $method $path -> $expected"
 if($r.Content -and $r.Headers['Content-Type'] -match 'json'){return $r.Content|ConvertFrom-Json}
}
try{
 $procs+=Start-App 'CinemaAPI' 'Clime.dll' $auth
 if($IncludeMovies){$env:Service__Name="movie";$env:Movie__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:MovieTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $movie ".movie";Wait-Ready "$movie/health"}
 if($IncludeCinema){$env:Service__Name="cinema";$env:Cinema__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:CinemaTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $cinema ".cinema";Wait-Ready "$cinema/health"}
 if($IncludeShowtime){$env:Service__Name="showtime";$env:Showtime__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:ShowtimeTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $showtime ".showtime";Wait-Ready "$showtime/health"}
 if($IncludeBooking){$env:Service__Name="booking";$env:Booking__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};$env:Booking__TestHoldSeconds=if($SagaExpiryTest -or $ExchangeExpiryTest){"6"}elseif($ShortHoldTest){"3"}else{"600"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:BookingTestConnectionString;$env:Redis__Connection=$env:BookingTestRedis};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $booking ".booking";Wait-Ready "$booking/health"}
 if($IncludePayment){$env:Service__Name="payment";$env:Payment__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:PaymentTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $payment ".payment";Wait-Ready "$payment/health"}
 if($IncludeTickets){$env:Service__Name="ticket";$env:Ticket__UseMemoryForTests=if($RealDatabase){"false"}else{"true"};if($RealDatabase){$env:ConnectionStrings__ServiceDb=$env:TicketTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $ticket ".ticket";Wait-Ready "$ticket/health"}
 if($IncludeNotifications -or $RealExtended){
  $smtpDir=Join-Path $root (".local-backup/sprint-6.3/smtp-"+$tag)
  $smtpProc=Start-Process pwsh -ArgumentList @('-NoProfile','-File',(Join-Path $PSScriptRoot 'smtp-sink.ps1'),'-Port',$smtpPort,'-OutputDir',$smtpDir,'-FailFirst') @window -PassThru
  $procs+=$smtpProc
  for($i=0;$i -lt 20 -and !(Test-Path (Join-Path $smtpDir 'ready.txt'));$i++){Start-Sleep -Milliseconds 250};if(!(Test-Path (Join-Path $smtpDir 'ready.txt'))){throw 'SMTP sink chưa sẵn sàng.'}
  $env:Service__Name="notification";$env:Notification__UseMemoryForTests=if($RealExtended){"false"}else{"true"};if($RealExtended){$env:ConnectionStrings__ServiceDb=$env:NotificationTestConnectionString};$env:Smtp__Enabled="true";$env:Smtp__Host="127.0.0.1";$env:Smtp__Port="$smtpPort";$env:Smtp__From="cinema@cinema.example"
  $procs+=Start-App 'CinemaAPI' 'Clime.dll' $notification ".notification";Wait-Ready "$notification/health"
 }
 if($IncludeReport -or $RealExtended){$env:Service__Name="report";$env:Report__UseMemoryForTests=if($RealExtended){"false"}else{"true"};if($RealExtended){$env:ConnectionStrings__ServiceDb=$env:ReportTestConnectionString};$procs+=Start-App 'CinemaAPI' 'Clime.dll' $report ".report";Wait-Ready "$report/health"}
 $procs+=Start-App 'RapChieuPhim' 'RapChieuPhim.dll' $front
 $procs+=Start-App 'Gateway' 'Gateway.dll' $gateway
 Wait-Ready "$auth/health";Wait-Ready "$front/health";Wait-Ready "$gateway/gateway-health"
 $open=Call GET "/openapi/v1.json" 200 $null $null $auth; if(!$open.paths."/api/v1/auth/login"){throw "OpenAPI thiếu endpoint đăng nhập."};if($open.info.title -ne "Cinema | v1" -or $open.paths."/api/v1/auth/login".post.tags -notcontains "Cinema" -or $open.paths."/api/v1/auth/login".post.tags -contains "Clime"){throw "Tên Swagger Cinema không đúng."};Call GET "/swagger/index.html" 200 $null $null $auth|Out-Null
 $customer=@{email="customer-$tag@example.test";fullName='Khách thử';password=[Guid]::NewGuid().ToString('N');role='ADMIN'}
 $s=Call POST '/api/v1/auth/register' 201 $customer
 if($s.user.role -ne 'CUSTOMER'){throw 'Tự cấp vai trò trái phép.'}
 Call POST '/api/v1/auth/register' 409 $customer|Out-Null
 Call POST '/api/v1/auth/register' 400 @{email='invalid';fullName='x';password='x'}|Out-Null
 Call POST '/api/v1/auth/login' 401 @{email=$customer.email;password='incorrect'}|Out-Null
 $s=Call POST '/api/v1/auth/login' 200 $customer
 Call GET '/api/v1/users/me' 401|Out-Null
 Call GET '/api/v1/users/me' 401 $null 'forged'|Out-Null
 Call GET '/api/v1/users/me' 200 $null $s.accessToken|Out-Null
 Call GET '/api/v1/users' 403 $null $s.accessToken|Out-Null
 Call GET '/api/v1/users' 403 $null $s.accessToken $auth|Out-Null
 $staff=@{email="staff-$tag@example.test";fullName='Nhân viên thử';password=[Guid]::NewGuid().ToString('N');cinemaId=[Guid]::NewGuid().ToString()}
 Call POST '/api/v1/users/staff' 403 $staff $s.accessToken|Out-Null
 $admin=Call POST '/api/v1/auth/login' 200 @{email=$env:Auth__BootstrapAdminEmail;password=$env:Auth__BootstrapAdminPassword}
 if($admin.user.role -ne 'ADMIN'){throw 'Admin bootstrap sai vai trò.'}
 $created=Call POST '/api/v1/users/staff' 200 $staff $admin.accessToken
 if($created.role -ne 'STAFF' -or $created.cinemaId -ne $staff.cinemaId){throw 'Thông tin nhân viên sai.'}
 $worker=Call POST '/api/v1/auth/login' 200 $staff
 Call GET '/api/v1/users/me' 200 $null $worker.accessToken|Out-Null
 Call GET '/api/v1/users' 403 $null $worker.accessToken|Out-Null
 $list=Call GET '/api/v1/users' 200 $null $admin.accessToken
 if($list.Count -lt 3){throw 'Thiếu tài khoản.'}
 $n=Call POST '/api/v1/auth/refresh' 200 @{refreshToken=$s.refreshToken}
 if($s.refreshToken -eq $n.refreshToken){throw 'Không xoay refresh token.'}
 Call POST '/api/v1/auth/refresh' 401 @{refreshToken=$s.refreshToken}|Out-Null
 Call POST '/api/v1/auth/logout' 204 @{refreshToken=$n.refreshToken} $n.accessToken|Out-Null
 Call POST '/api/v1/auth/refresh' 401 @{refreshToken=$n.refreshToken}|Out-Null
 Call GET '/' 200|Out-Null
 Call GET '/auth.js' 200|Out-Null
 if($IncludeMovies){
  Call GET '/api/v1/movies' 200|Out-Null
  Call GET '/api/v1/genres' 200|Out-Null
  Call POST '/api/v1/genres' 401 @{name='Test'}|Out-Null
  Call POST '/api/v1/genres' 403 @{name='Test'} $s.accessToken|Out-Null
  Call POST '/api/v1/genres' 403 @{name='Test'} $worker.accessToken $movie|Out-Null
  $g=Call POST '/api/v1/genres' 200 @{name="Action-$tag"} $admin.accessToken
  $g2=Call POST '/api/v1/genres' 200 @{name="Comedy-$tag"} $admin.accessToken
  Call POST '/api/v1/genres' 409 @{name=("ACTION-$tag")} $admin.accessToken|Out-Null
  Call POST '/api/v1/genres' 400 @{name=' '} $admin.accessToken|Out-Null
  $payload=@{title="Phim thử $tag";description='Kiểm thử';durationMinutes=120;rating='T13';genreIds=@($g.id)}
  Call POST '/api/v1/movies' 403 $payload $worker.accessToken|Out-Null
  $bad=$payload.Clone();$bad.durationMinutes=20;Call POST '/api/v1/movies' 400 $bad $admin.accessToken|Out-Null
  $bad=$payload.Clone();$bad.genreIds=@([Guid]::NewGuid().ToString());Call POST '/api/v1/movies' 400 $bad $admin.accessToken|Out-Null
  $m=Call POST '/api/v1/movies' 200 $payload $admin.accessToken
  if($m.title -ne $payload.title -or $m.genreIds[0] -ne $g.id){throw 'Không lưu đúng phim.'}
  $match=Call GET "/api/v1/movies/search?keyword=$([Uri]::EscapeDataString($payload.title.ToUpperInvariant()))&genreId=$($g.id)&page=1&pageSize=1" 200
  if($match.totalItems -ne 1 -or $match.page -ne 1 -or $match.pageSize -ne 1 -or $match.data.Count -ne 1 -or $match.data[0].id -ne $m.id){throw 'Tìm kiếm theo tên và thể loại không chính xác.'}
  $empty=Call GET "/api/v1/movies/search?keyword=$([Uri]::EscapeDataString($payload.title))&genreId=$($g2.id)" 200
  if($empty.totalItems -ne 0 -or $empty.data.Count -ne 0){throw 'Lọc sai thể loại.'}
  $page2=Call GET "/api/v1/movies/search?keyword=$([Uri]::EscapeDataString($payload.title))&page=2&pageSize=1" 200
  if($page2.totalItems -ne 1 -or $page2.data.Count -ne 0){throw 'Trang vượt phạm vi không trả dữ liệu rỗng.'}
  Call GET '/api/v1/movies/search?page=0' 400|Out-Null
  Call GET '/api/v1/movies/search?pageSize=101' 400|Out-Null
  Call GET '/api/v1/movies/search?genreId=00000000-0000-0000-0000-000000000000' 400|Out-Null
  $path="/api/v1/movies/$($m.id)"
  Call GET $path 200|Out-Null
  $payload.title="Phim cập nhật $tag";$payload.genreIds=@($g.id,$g2.id)
  Call PUT $path 403 $payload $s.accessToken|Out-Null
  $updated=Call PUT $path 200 $payload $admin.accessToken
  if($updated.title -ne $payload.title -or $updated.genreIds.Count -ne 2){throw 'Sửa phim không chính xác.'}
  Call DELETE $path 403 $null $worker.accessToken|Out-Null
  Call DELETE $path 403 $null $worker.accessToken $movie|Out-Null
  Call DELETE $path 204 $null $admin.accessToken|Out-Null
  Call GET $path 404|Out-Null
  Call DELETE $path 404 $null $admin.accessToken|Out-Null
  $all=Call GET '/api/v1/movies' 200
  if($all|Where-Object id -eq $m.id){throw 'Phim đã ngừng chiếu vẫn hiện công khai.'}
  $retired=Call GET "/api/v1/movies/search?keyword=$([Uri]::EscapeDataString($payload.title))" 200
  if($retired.data|Where-Object id -eq $m.id){throw 'Tìm kiếm không loại phim đã ngừng chiếu.'}
  Call GET '/movie.js' 200|Out-Null
 }
 if($IncludeCinema){
  Call GET '/api/v1/cinemas' 200|Out-Null
  Call GET '/api/v1/auditoriums' 200|Out-Null
  Call GET '/api/v1/seat-templates' 200|Out-Null
  $cinput=@{name="Rạp thử $tag";address='Địa chỉ thử'}
  Call POST '/api/v1/cinemas' 401 $cinput|Out-Null
  Call POST '/api/v1/cinemas' 403 $cinput $worker.accessToken|Out-Null
  Call POST '/api/v1/cinemas' 403 $cinput $worker.accessToken $cinema|Out-Null
  $c=Call POST '/api/v1/cinemas' 200 $cinput $admin.accessToken
  $cinput.address='Địa chỉ sửa';$c2=Call PUT "/api/v1/cinemas/$($c.id)" 200 $cinput $admin.accessToken
  if($c2.address -ne $cinput.address){throw 'Sửa rạp sai.'}
  $bad=@{name='Mẫu không hợp lệ';layout=@(@('COUPLE','AISLE'),@('STANDARD','STANDARD'))}
  Call POST '/api/v1/seat-templates' 400 $bad $admin.accessToken|Out-Null
  $bad=@{name='Hàng không đều';layout=@(@('STANDARD','STANDARD'),@('VIP'))}
  Call POST '/api/v1/seat-templates' 400 $bad $admin.accessToken|Out-Null
  $layout=@(@('STANDARD','VIP','AISLE','STANDARD','STANDARD'),@('COUPLE','COUPLE','AISLE','COUPLE','COUPLE'))
  $tinput=@{name="Mẫu $tag";layout=$layout}
  Call POST '/api/v1/seat-templates' 403 $tinput $s.accessToken|Out-Null
  $template=Call POST '/api/v1/seat-templates' 200 $tinput $admin.accessToken
  $roomInput=@{name='Phòng 01';cinemaId=$c.id;templateId=$template.id;format='2D'}
  $bad=$roomInput.Clone();$bad.templateId=[Guid]::NewGuid().ToString()
  Call POST '/api/v1/auditoriums' 400 $bad $admin.accessToken|Out-Null
  Call POST '/api/v1/auditoriums' 403 $roomInput $worker.accessToken|Out-Null
  $room=Call POST '/api/v1/auditoriums' 200 $roomInput $admin.accessToken
  Call POST '/api/v1/auditoriums' 409 $roomInput $admin.accessToken|Out-Null
  $seats=Call GET "/api/v1/auditoriums/$($room.id)/seats" 200
  if($seats.Count -ne 8 -or ($seats|Where-Object columnNumber -eq 3) -or ($seats.label|Sort-Object -Unique).Count -ne 8){throw 'Sơ đồ ghế sai số lượng/lối đi/trùng nhãn.'}
  $pairs=$seats|Where-Object seatType -eq 'COUPLE'|Group-Object pairId
  if($pairs.Count -ne 2 -or ($pairs|Where-Object Count -ne 2)){throw 'Cặp ghế đôi không hợp lệ.'}
  $roomInput.name='Phòng 01 (sửa)';$roomInput.format='3D';$updated=Call PUT "/api/v1/auditoriums/$($room.id)" 200 $roomInput $admin.accessToken
  if($updated.name -ne $roomInput.name){throw 'Cập nhật phòng sai.'}
  $t2=Call POST '/api/v1/seat-templates' 200 @{name='Mẫu khác';layout=@(@('VIP','VIP'),@('STANDARD','STANDARD'))} $admin.accessToken
  $roomInput.templateId=$t2.id
  Call PUT "/api/v1/auditoriums/$($room.id)" 409 $roomInput $admin.accessToken|Out-Null
  $after=Call GET "/api/v1/auditoriums/$($room.id)/seats" 200
  if(Compare-Object ($seats.id|Sort-Object) ($after.id|Sort-Object)){throw 'Mã ghế đã bị thay đổi.'}
  Call GET "/api/v1/auditoriums/$([Guid]::NewGuid())/seats" 404|Out-Null
  Call GET '/cinema.js' 200|Out-Null
 }
 if($IncludeShowtime){
  $film=Call POST '/api/v1/movies' 200 @{title="Lịch chiếu $tag";description='Kiểm thử';durationMinutes=120;rating='T13';genreIds=@($g.id)} $admin.accessToken
  Call GET '/api/v1/showtimes' 200|Out-Null
  Call GET '/api/v1/price-rules' 200|Out-Null
  Call GET '/api/v1/holidays' 200|Out-Null
  $day=[DateTimeOffset]::UtcNow.ToOffset([TimeSpan]::FromHours(7)).AddDays(2).ToString("yyyy-MM-dd")
  $start=[DateTimeOffset]::Parse($day+'T19:00:00+07:00')
  $i=@{movieId=$film.id;auditoriumId=$room.id;startsAt=$start.ToString('o');basePrice=80000;format=$updated.format}
  Call POST '/api/v1/showtimes' 401 $i|Out-Null
  Call POST '/api/v1/showtimes' 403 $i $worker.accessToken|Out-Null
  Call POST '/api/v1/showtimes' 403 $i $worker.accessToken $showtime|Out-Null
  $bad=$i.Clone();$bad.movieId=[Guid]::NewGuid().ToString();Call POST '/api/v1/showtimes' 400 $bad $admin.accessToken|Out-Null
  $bad=$i.Clone();$bad.auditoriumId=[Guid]::NewGuid().ToString();Call POST '/api/v1/showtimes' 400 $bad $admin.accessToken|Out-Null
  $bad=$i.Clone();$bad.format='invalid';Call POST '/api/v1/showtimes' 400 $bad $admin.accessToken|Out-Null
  $bad=$i.Clone();$bad.startsAt=[DateTimeOffset]::UtcNow.AddHours(-1).ToString('o');Call POST '/api/v1/showtimes' 400 $bad $admin.accessToken|Out-Null
  $show=Call POST '/api/v1/showtimes' 200 $i $admin.accessToken
  if(([DateTimeOffset]$show.endsAt)-([DateTimeOffset]$show.startsAt) -ne [TimeSpan]::FromMinutes(120)){throw 'Thời lượng sai.'}
  Call GET "/api/v1/showtimes/$($show.id)" 200|Out-Null
  $overlap=$i.Clone();$overlap.startsAt=$start.AddMinutes(60).ToString('o');Call POST '/api/v1/showtimes' 409 $overlap $admin.accessToken|Out-Null
  $adjacent=$i.Clone();$adjacent.startsAt=$start.AddMinutes(120).ToString('o');$next=Call POST '/api/v1/showtimes' 200 $adjacent $admin.accessToken
  $rule=@{name="VIP $tag";seatType='VIP';dayType='ANY';multiplier=1.2;surcharge=10000;priority=10;active=$true;timeFrom='18:00';timeTo='22:00';format=$updated.format}
  Call POST '/api/v1/price-rules' 403 $rule $worker.accessToken|Out-Null
  $bad=$rule.Clone();$bad.timeTo='18:00';Call POST '/api/v1/price-rules' 400 $bad $admin.accessToken|Out-Null
  $vip=Call POST '/api/v1/price-rules' 200 $rule $admin.accessToken
  $pairRule=$rule.Clone();$pairRule.name='Ghế đôi';$pairRule.seatType='COUPLE';$pairRule.multiplier=1;$pairRule.surcharge=15000
  Call POST '/api/v1/price-rules' 200 $pairRule $admin.accessToken|Out-Null
  $q=Call GET "/api/v1/showtimes/$($show.id)/price" 200
  if($q.Count -ne 8-or($q|Where-Object {$_.seatType -eq 'VIP' -and $_.price -ne 106000})-or($q|Where-Object {$_.seatType -eq 'COUPLE' -and $_.price -ne 95000})-or($q|Where-Object {$_.seatType -eq 'STANDARD' -and $_.price -ne 80000})){throw 'Giá ghế sai.'}
  Call POST '/api/v1/holidays' 403 @{day=$day;name='Ngày thử'} $worker.accessToken|Out-Null
  Call POST '/api/v1/holidays' 200 @{day=$day;name='Ngày thử'} $admin.accessToken|Out-Null
  $rule.dayType='HOLIDAY';$rule.priority=20;$rule.multiplier=1.5;$rule.surcharge=0
  $vip2=Call PUT "/api/v1/price-rules/$($vip.id)" 200 $rule $admin.accessToken
  $q=Call GET "/api/v1/showtimes/$($show.id)/price" 200
  if($q|Where-Object {$_.seatType -eq 'VIP' -and $_.price -ne 120000}){throw 'Giá ngày lễ sai.'}
  Call POST "/api/v1/showtimes/$($show.id)/cancel" 403 $null $worker.accessToken|Out-Null
  Call POST "/api/v1/showtimes/$($show.id)/cancel" 200 $null $admin.accessToken|Out-Null
  Call GET "/api/v1/showtimes/$($show.id)/price" 409|Out-Null
  $bookable=Call POST '/api/v1/showtimes' 200 $i $admin.accessToken
  Call GET '/showtime.js' 200|Out-Null
 }
 if($IncludeBooking -and !$ShortHoldTest -and !$RateTest){
  $path="/api/v1/showtimes/$($bookable.id)/seat-map"
  $seatMap=Call GET $path 200
  if($seatMap.Count -ne 8 -or ($seatMap|Where-Object status -ne 'AVAILABLE')){throw 'Sơ đồ ban đầu sai.'}
  $standard=@($seatMap|Where-Object type -eq 'STANDARD');$couple=@($seatMap|Where-Object type -eq 'COUPLE')
  $h=@{showtimeId=$bookable.id;seatIds=@($standard[0].seatId);channel='ONLINE'}
  Call POST '/api/v1/bookings/hold' 401 $h $null $gateway 'no-auth'|Out-Null
  Call POST '/api/v1/bookings/hold' 400 $h $s.accessToken|Out-Null
  $bad=$h.Clone();$bad.seatIds=@([Guid]::NewGuid().ToString());Call POST '/api/v1/bookings/hold' 400 $bad $s.accessToken $gateway 'invalid-seat'|Out-Null
  $bad=$h.Clone();$bad.seatIds=@($couple[0].seatId);Call POST '/api/v1/bookings/hold' 400 $bad $s.accessToken $gateway 'one-couple'|Out-Null
  $bad=$h.Clone();$bad.channel='COUNTER';Call POST '/api/v1/bookings/hold' 403 $bad $s.accessToken $gateway 'customer-counter'|Out-Null
  Call POST '/api/v1/bookings/hold' 403 $bad $worker.accessToken $gateway 'wrong-cinema'|Out-Null
  $hold=Call POST '/api/v1/bookings/hold' 200 $h $s.accessToken $gateway 'first-hold'
  $remaining=([DateTimeOffset]$hold.expiresAt-[DateTimeOffset]::UtcNow).TotalSeconds
  if($hold.status -ne 'HELD' -or $hold.items.Count -ne 1 -or $hold.total -ne $standard[0].price -or $remaining -lt 580 -or $remaining -gt 600){throw 'Đơn giữ sai dữ liệu hoặc TTL.'}
  $same=Call POST '/api/v1/bookings/hold' 200 $h $s.accessToken $gateway 'first-hold';if($same.id -ne $hold.id){throw 'Không chống lặp.'}
  $bad=$h.Clone();$bad.seatIds=@($standard[1].seatId)
  Call POST '/api/v1/bookings/hold' 409 $bad $s.accessToken $gateway 'first-hold'|Out-Null
  Call POST '/api/v1/bookings/hold' 409 $h $admin.accessToken $gateway 'other-same-seat'|Out-Null
  Call POST '/api/v1/bookings/hold' 409 $bad $s.accessToken $gateway 'same-user-second-online'|Out-Null
  $map=Call GET $path 200;if(($map|Where-Object seatId -eq $standard[0].seatId).status -ne 'HELD'){throw 'Không hiển thị ghế đã giữ.'}
  Call GET "/api/v1/bookings/$($hold.id)" 404 $null $admin.accessToken|Out-Null
  Call GET "/api/v1/bookings/$($hold.id)" 200 $null $s.accessToken|Out-Null
  $list=Call GET '/api/v1/bookings/me' 200 $null $s.accessToken;if(!($list|Where-Object id -eq $hold.id)){throw 'Không thấy đơn trong danh sách.'}
  Call DELETE "/api/v1/bookings/$($hold.id)/hold" 404 $null $admin.accessToken|Out-Null
  Call DELETE "/api/v1/bookings/$($hold.id)/hold" 204 $null $s.accessToken|Out-Null
  $map=Call GET $path 200;if(($map|Where-Object seatId -eq $standard[0].seatId).status -ne 'AVAILABLE'){throw 'Chưa nhả ghế sau hủy.'}
  $other=Call POST '/api/v1/bookings/hold' 200 $h $admin.accessToken $gateway 'other-after-cancel'
  Call DELETE "/api/v1/bookings/$($hold.id)/hold" 204 $null $s.accessToken|Out-Null
  $map=Call GET $path 200;if(($map|Where-Object seatId -eq $standard[0].seatId).status -ne 'HELD'){throw 'Hủy lặp đã nhả nhầm khóa của người khác.'}
  $pair=@($couple|Where-Object pairId -eq $couple[0].pairId)
  $pairInput=@{showtimeId=$bookable.id;seatIds=@($pair.seatId);channel='ONLINE'}
  $p2=Call POST '/api/v1/bookings/hold' 200 $pairInput $s.accessToken $gateway 'pair-hold';if($p2.items.Count -ne 2){throw 'Thiếu cặp ghế.'}
  Call DELETE "/api/v1/bookings/$($p2.id)/hold" 204 $null $s.accessToken|Out-Null
  Call DELETE "/api/v1/bookings/$($other.id)/hold" 204 $null $admin.accessToken|Out-Null
  $raceSeat=$standard[1].seatId
  $payload=ConvertTo-Json -Compress @{showtimeId=$bookable.id;seatIds=@($raceSeat);channel='ONLINE'}
  $client=[Net.Http.HttpClient]::new()
  try{
   $requests=@();$tasks=@()
   foreach($token in @($s.accessToken,$admin.accessToken)){
    $request=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post,"$gateway/api/v1/bookings/hold")
    $request.Headers.Authorization=[Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$token);$request.Headers.Add('Idempotency-Key',[Guid]::NewGuid().ToString())
    $request.Content=[Net.Http.StringContent]::new($payload,[Text.Encoding]::UTF8,'application/json');$requests+=$request;$tasks+=$client.SendAsync($request)
   }
   $responses=@($tasks|ForEach-Object {$_.GetAwaiter().GetResult()})
   if(@($responses|Where-Object StatusCode -eq 'OK').Count -ne 1 -or @($responses|Where-Object StatusCode -eq 'Conflict').Count -ne 1){throw 'Hai yêu cầu đồng thời không cho đúng một thành công và một xung đột.'}
   $script:passed++;Write-Host 'PASS concurrency two users -> exactly one 200, one 409'
   $winner=$responses|Where-Object StatusCode -eq 'OK';$winnerId=($winner.Content.ReadAsStringAsync().Result|ConvertFrom-Json).id
   $winnerToken=if($responses[0].StatusCode -eq 'OK'){$s.accessToken}else{$admin.accessToken}
   Call DELETE "/api/v1/bookings/$winnerId/hold" 204 $null $winnerToken|Out-Null
  }finally{foreach($req in $requests){$req.Dispose()};$client.Dispose()}
  $streamPath="/api/v1/showtimes/$($bookable.id)/seat-stream"
  Call GET $streamPath 400|Out-Null
  $ws=[Net.WebSockets.ClientWebSocket]::new()
  function Read-SeatStream($socket){
   $ct=[Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(8));$ms=[IO.MemoryStream]::new()
   try{do{$buffer=[byte[]]::new(8192);$segment=[ArraySegment[byte]]::new($buffer);$result=$socket.ReceiveAsync($segment,$ct.Token).GetAwaiter().GetResult();if($result.MessageType -eq [Net.WebSockets.WebSocketMessageType]::Close){throw 'WebSocket đã đóng.'};$ms.Write($buffer,0,$result.Count)}while(!$result.EndOfMessage);return [Text.Encoding]::UTF8.GetString($ms.ToArray())|ConvertFrom-Json}finally{$ct.Dispose();$ms.Dispose()}
  }
  try{
   $uri=[Uri]($gateway.Replace('http://','ws://')+$streamPath)
   $ct=[Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(8));try{$ws.ConnectAsync($uri,$ct.Token).GetAwaiter().GetResult()|Out-Null}finally{$ct.Dispose()}
   $snapshot=Read-SeatStream $ws
   if($snapshot.type -ne 'seat-state' -or $snapshot.showtimeId -ne $bookable.id -or $snapshot.seats.Count -ne 8){throw 'Snapshot WebSocket không hợp lệ.'}
   $script:passed++;Write-Host 'PASS WebSocket initial snapshot through Gateway'
   $targetSeat=$standard[0].seatId
   $wsInput=@{showtimeId=$bookable.id;seatIds=@($targetSeat);channel='ONLINE'}
   $wsHold=Call POST '/api/v1/bookings/hold' 200 $wsInput $s.accessToken $gateway 'ws-hold'
   $message=Read-SeatStream $ws;if(($message.seats|Where-Object seatId -eq $targetSeat).status -ne 'HELD'){throw 'WebSocket không nhận trạng thái đã giữ.'}
   $script:passed++;Write-Host 'PASS WebSocket HELD update'
   Call DELETE "/api/v1/bookings/$($wsHold.id)/hold" 204 $null $s.accessToken|Out-Null
   $message=Read-SeatStream $ws;if(($message.seats|Where-Object seatId -eq $targetSeat).status -ne 'AVAILABLE'){throw 'WebSocket không nhận trạng thái nhả.'}
   $script:passed++;Write-Host 'PASS WebSocket AVAILABLE update'
   $ct=[Threading.CancellationTokenSource]::new([TimeSpan]::FromSeconds(5));try{$ws.CloseAsync([Net.WebSockets.WebSocketCloseStatus]::NormalClosure,'done',$ct.Token).GetAwaiter().GetResult()|Out-Null}finally{$ct.Dispose()}
  }finally{$ws.Dispose()}
  Call GET '/booking.js' 200|Out-Null
 }
 if($ShortHoldTest -and !$SagaExpiryTest -and !$ExchangeExpiryTest){
  $path="/api/v1/showtimes/$($bookable.id)/seat-map";$map=Call GET $path 200
  $seat=($map|Where-Object type -eq 'STANDARD'|Select-Object -First 1).seatId
  $holdInput=@{showtimeId=$bookable.id;seatIds=@($seat);channel='ONLINE'}
  $hold=Call POST '/api/v1/bookings/hold' 200 $holdInput $s.accessToken $gateway 'expiry-1'
  Start-Sleep -Seconds 5
  if(!(Select-String -LiteralPath "$PSScriptRoot/test-CinemaAPI.booking.stdout.log" -Pattern 'Booking expiry worker released 1 expired reservation' -Quiet)){throw 'Chưa xác nhận tiến trình nền tự giải phóng.'}
  $script:passed++;Write-Host 'PASS background expiry worker without any query'
  $r=Call GET "/api/v1/bookings/$($hold.id)" 200 $null $s.accessToken
  if($r.status -ne 'EXPIRED' -or $r.version -ne 1){throw 'Đơn hết hạn chưa cập nhật trạng thái/phiên bản.'}
  $map=Call GET $path 200;if(($map|Where-Object seatId -eq $seat).status -ne 'AVAILABLE'){throw 'Ghế hết hạn chưa được nhả.'}
  Call POST '/api/v1/bookings/hold' 200 $holdInput $admin.accessToken $gateway 'expiry-2'|Out-Null
 }
 if($LoadTest){
  $targetSeat=$standard[0].seatId
  $map=Call GET $path 200
  if(($map|Where-Object seatId -eq $targetSeat).status -ne 'AVAILABLE'){throw 'Ghế kiểm thử k6 không trống.'}
  $tokenFile=Join-Path $root '.local-backup/sprint-4.4/k6-test-tokens.json';New-Item -ItemType Directory -Force -Path (Split-Path $tokenFile)|Out-Null
  function Base64Url([byte[]]$b){return [Convert]::ToBase64String($b).TrimEnd('=').Replace('+','-').Replace('/','_')}
  $h=Base64Url ([Text.Encoding]::UTF8.GetBytes('{"alg":"HS256","typ":"JWT"}'))
  $key=[Text.Encoding]::UTF8.GetBytes($env:Secrets__Jwt)
  $tokens=@(1..500|ForEach-Object{
   $claim=ConvertTo-Json -Compress @{sub=[Guid]::NewGuid().ToString();role='CUSTOMER';email="load-$_@example.test";iss='CinemaBooking';aud='CinemaBooking.Api';exp=[DateTimeOffset]::UtcNow.AddMinutes(10).ToUnixTimeSeconds();jti=[Guid]::NewGuid().ToString()}
   $payload=Base64Url ([Text.Encoding]::UTF8.GetBytes($claim))
   $input="$h.$payload";$mac=[Security.Cryptography.HMACSHA256]::new($key);try{$sig=Base64Url ($mac.ComputeHash([Text.Encoding]::UTF8.GetBytes($input)));"$input.$sig"}finally{$mac.Dispose()}
  })
  try{
   [IO.File]::WriteAllText($tokenFile,(ConvertTo-Json -InputObject $tokens -Compress),[Text.UTF8Encoding]::new($false))
   $env:BASE_URL=$gateway;$env:SHOWTIME_ID=$bookable.id;$env:SEAT_ID=$targetSeat;$env:RUN_TAG=$tag;$env:TOKEN_FILE=$tokenFile;$env:K6_NO_USAGE_REPORT='true'
   & $K6Exe run --quiet --log-output=none (Join-Path $root 'tests-k6\hold-race.js')
   $k6Exit=$LASTEXITCODE;try{$health=Invoke-WebRequest "$gateway/gateway-health" -TimeoutSec 3 -SkipHttpErrorCheck;Write-Host "Gateway after load: HTTP $($health.StatusCode)"}catch{Write-Host "Gateway after load: unreachable"};if($k6Exit -ne 0){throw "K6 load test failed ($k6Exit)."}
   $after=Call GET $path 200;if(($after|Where-Object seatId -eq $targetSeat).status -ne 'HELD'){throw 'Không có đúng ghế giữ thành công sau tải.'}
   $script:passed++;Write-Host 'PASS k6 500 requests: exactly 1 hold / 499 conflicts and no unexpected errors'
  }finally{if(Test-Path -LiteralPath $tokenFile){Remove-Item -LiteralPath $tokenFile -Force}}
 }
 if($IncludePayment -and !$SagaExpiryTest -and !$ExchangeExpiryTest){
  $seatId=$standard[0].seatId;$h=@{showtimeId=$bookable.id;seatIds=@($seatId);channel='ONLINE'}
  $held=Call POST '/api/v1/bookings/hold' 200 $h $s.accessToken $gateway 'payment-hold'
  $pay=@{reservationId=$held.id;method='MOCK'}
  Call POST '/api/v1/payments' 401 $pay $null $gateway 'payment-unauth'|Out-Null
  Call POST '/api/v1/payments' 404 $pay $admin.accessToken $gateway 'payment-not-owned'|Out-Null
  Call POST '/api/v1/payments' 400 $pay $s.accessToken|Out-Null
  Call POST '/api/v1/payments' 400 @{reservationId=$held.id;method='VNPAY'} $s.accessToken $gateway 'payment-real-disabled'|Out-Null
  $payment1=Call POST '/api/v1/payments' 200 $pay $s.accessToken $gateway 'payment-first'
  if($payment1.amount -ne $held.total -or $payment1.status -ne 'PENDING'){throw 'Số tiền thanh toán không lấy từ đơn.'}
  $replay=Call POST '/api/v1/payments' 200 $pay $s.accessToken $gateway 'payment-first'
  if($replay.id -ne $payment1.id){throw 'Tạo giao dịch lặp.'}
  Call POST '/api/v1/payments' 409 $pay $s.accessToken $gateway 'payment-second'|Out-Null
  Call GET "/api/v1/payments/$($payment1.id)" 404 $null $admin.accessToken|Out-Null
  Call POST "/api/v1/payments/$($payment1.id)/mock-complete" 404 @{success=$true} $admin.accessToken|Out-Null
  $failed=Call POST "/api/v1/payments/$($payment1.id)/mock-complete" 200 @{success=$false} $s.accessToken
  if($failed.status -ne 'FAILED'){throw 'Kết quả thất bại sai.'}
  Call POST "/api/v1/payments/$($payment1.id)/mock-complete" 409 @{success=$true} $s.accessToken|Out-Null
  if($IncludeSaga){
   if(!$RealDatabase){$event=@(Events $payment 'payment.failed' $held.id);if($event.Count -ne 1){throw 'Thiếu hoặc trùng payment.failed.'};Deliver $booking $event[0];Deliver $booking $event[0]}
   Wait-Order $held.id $s.accessToken 'CANCELLED'
   $map=Call GET "/api/v1/showtimes/$($bookable.id)/seat-map" 200;if(($map|Where-Object seatId -eq $seatId).status -ne 'AVAILABLE'){throw 'Saga chưa nhả ghế khi thanh toán lỗi.'}
  }
  $held2=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$next.id;seatIds=@($seatId);channel='ONLINE'} $s.accessToken $gateway 'payment-hold2'
  $pay=@{reservationId=$held2.id;method='MOCK'}
  $payment2=Call POST '/api/v1/payments' 200 $pay $s.accessToken $gateway 'payment-retry'
  $cb=@{paymentId=$payment2.id;callbackId='cb-'+$tag;success=$true;signature=('0'*64)}
  Call POST '/api/v1/payments/callback' 401 $cb|Out-Null
  $canonical="$($cb.paymentId)|$($cb.callbackId)|true";$mac=[Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($env:Secrets__PaymentCallback));try{$cb.signature=[Convert]::ToHexString($mac.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical)))}finally{$mac.Dispose()}
  $paid=Call POST '/api/v1/payments/callback' 200 $cb
  if($paid.status -ne 'SUCCESS'){throw 'Callback ký đúng không thành công.'}
  $dup=Call POST '/api/v1/payments/callback' 200 $cb;if($dup.id -ne $paid.id -or $dup.status -ne 'SUCCESS'){throw 'Callback lặp xử lý sai.'}
  Call GET "/api/v1/payments/$($paid.id)" 200 $null $s.accessToken|Out-Null
  Call POST '/api/v1/payments' 409 $pay $s.accessToken $gateway 'payment-after-success'|Out-Null
  if($IncludeSaga){
   if(!$RealDatabase){$event=@(Events $payment 'payment.succeeded' $held2.id);if($event.Count -ne 1){throw 'Thiếu hoặc trùng payment.succeeded.'};Deliver $booking $event[0];Deliver $booking $event[0];if(@(Events $booking 'booking.confirmed' $held2.id).Count -ne 1){throw 'Sự kiện booking.confirmed bị lặp.'}}
   Wait-Order $held2.id $s.accessToken 'CONFIRMED'
   $map=Call GET "/api/v1/showtimes/$($next.id)/seat-map" 200;if(($map|Where-Object seatId -eq $seatId).status -ne 'SOLD'){throw 'Ghế đã xác nhận chưa chuyển SOLD.'}
   Call DELETE "/api/v1/bookings/$($held2.id)/hold" 409 $null $s.accessToken|Out-Null
  }else{
   $still=Call GET "/api/v1/bookings/$($held2.id)" 200 $null $s.accessToken
   if($still.status -ne 'PENDING_PAYMENT'){throw 'Đơn phải chờ Saga xác nhận.'}
  }
 }
 if($SagaExpiryTest){
  $map=Call GET "/api/v1/showtimes/$($bookable.id)/seat-map" 200;$seat=($map|Where-Object type -eq 'STANDARD'|Select-Object -First 1).seatId
  $held=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$bookable.id;seatIds=@($seat);channel='ONLINE'} $s.accessToken $gateway 'saga-expiry-hold'
  $payment1=Call POST '/api/v1/payments' 200 @{reservationId=$held.id;method='MOCK'} $s.accessToken $gateway 'saga-expiry-payment'
  $paid=Call POST "/api/v1/payments/$($payment1.id)/mock-complete" 200 @{success=$true} $s.accessToken
  if($paid.status -ne 'SUCCESS'){throw 'Thanh toán thử chưa thành công trước hết hạn.'}
  Start-Sleep -Seconds 8
  Wait-Order $held.id $s.accessToken 'EXPIRED'
  $e=@(Events $payment 'payment.succeeded' $held.id);if($e.Count -ne 1){throw 'Thiếu payment.succeeded.'};Deliver $booking $e[0];Deliver $booking $e[0]
  $comp=@(Events $booking 'booking.payment_rejected' $held.id);if($comp.Count -ne 1){throw 'Thiếu hoặc trùng bù trừ.'};Deliver $payment $comp[0];Deliver $payment $comp[0]
  $p=Call GET "/api/v1/payments/$($paid.id)" 200 $null $s.accessToken;if($p.status -ne 'REFUNDED'){throw 'Không bù trừ thanh toán mô phỏng.'}
  if(@(Events $payment 'payment.refunded' $held.id).Count -ne 1){throw 'Sự kiện hoàn bị lặp.'}
  $map=Call GET "/api/v1/showtimes/$($bookable.id)/seat-map" 200;if(($map|Where-Object seatId -eq $seat).status -ne 'AVAILABLE'){throw 'Ghế hết hạn chưa trống.'}
 }

 if($IncludeInvoice -and !$ExchangeExpiryTest){
  if(!$RealDatabase){
   $confirmed=@(Events $booking 'booking.confirmed' $held2.id);if($confirmed.Count -ne 1){throw 'Thiếu event xác nhận đơn.'}
   Deliver $payment $confirmed[0];Deliver $payment $confirmed[0]
   if(@(Events $payment 'invoice.issued' $held2.id).Count -ne 1){throw 'Hóa đơn online bị tạo lặp.'}
  }
  Wait-Projection "/api/v1/invoices/by-reservation/$($held2.id)" $s.accessToken
  $inv=Call GET "/api/v1/invoices/by-reservation/$($held2.id)" 200 $null $s.accessToken
  if($inv.paymentId -ne $paid.id -or $inv.total -ne $paid.amount){throw 'Hóa đơn online sai số tiền.'}
  Call GET "/api/v1/invoices/$($inv.id)" 200 $null $s.accessToken|Out-Null
  Call GET "/api/v1/invoices/$($inv.id)" 404 $null $admin.accessToken|Out-Null
  $workerInput=@{email="counter-$tag@example.test";fullName='Nhân viên quầy';password=[Guid]::NewGuid().ToString('N');cinemaId=$c.id}
  Call POST '/api/v1/users/staff' 200 $workerInput $admin.accessToken|Out-Null
  $counter=Call POST '/api/v1/auth/login' 200 $workerInput
  $h=@{showtimeId=$bookable.id;seatIds=@($standard[0].seatId);channel='COUNTER'}
  $counterHold=Call POST '/api/v1/bookings/hold' 200 $h $counter.accessToken $gateway 'cash-hold'
  if($counterHold.channel -ne 'COUNTER'){throw 'Đơn tại quầy sai kênh.'}
  $payInput=@{reservationId=$counterHold.id;method='CASH'}
  Call POST '/api/v1/payments' 403 $payInput $s.accessToken $gateway 'cash-customer'|Out-Null
  Call POST '/api/v1/payments' 404 $payInput $admin.accessToken $gateway 'cash-not-owned'|Out-Null
  $cash=Call POST '/api/v1/payments' 200 $payInput $counter.accessToken $gateway 'cash-create'
  Call POST "/api/v1/payments/$($cash.id)/cash-complete" 403 $null $s.accessToken|Out-Null
  Call POST "/api/v1/payments/$($cash.id)/cash-complete" 404 $null $admin.accessToken|Out-Null
  Call POST "/api/v1/payments/$($cash.id)/mock-complete" 400 @{success=$true} $counter.accessToken|Out-Null
  $cash=Call POST "/api/v1/payments/$($cash.id)/cash-complete" 200 $null $counter.accessToken
  if($cash.status -ne 'SUCCESS' -or $cash.method -ne 'CASH'){throw 'Thu tiền mặt mô phỏng sai.'}
  Call POST "/api/v1/payments/$($cash.id)/cash-complete" 200 $null $counter.accessToken|Out-Null
  if(!$RealDatabase){$event=@(Events $payment 'payment.succeeded' $counterHold.id);if($event.Count -ne 1){throw 'Thu tiền mặt bị lặp.'};Deliver $booking $event[0];$confirmed=@(Events $booking 'booking.confirmed' $counterHold.id);if($confirmed.Count -ne 1){throw 'Thiếu xác nhận đơn tiền mặt.'};Deliver $payment $confirmed[0];Deliver $payment $confirmed[0]}
  Wait-Order $counterHold.id $counter.accessToken 'CONFIRMED'
  Wait-Projection "/api/v1/invoices/by-reservation/$($counterHold.id)" $counter.accessToken
  $invoice=Call GET "/api/v1/invoices/by-reservation/$($counterHold.id)" 200 $null $counter.accessToken
  if($invoice.total -ne $cash.amount -or $invoice.paymentId -ne $cash.id){throw 'Hóa đơn tiền mặt không khớp.'}
  Call GET "/api/v1/invoices/$($invoice.id)" 404 $null $worker.accessToken|Out-Null
  if(!$RealDatabase -and @(Events $payment 'invoice.issued' $counterHold.id).Count -ne 1){throw 'Hóa đơn tiền mặt bị lặp.'}
  $online=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$bookable.id;seatIds=@($standard[1].seatId);channel='ONLINE'} $counter.accessToken $gateway 'staff-online-hold'
  Call POST '/api/v1/payments' 400 @{reservationId=$online.id;method='CASH'} $counter.accessToken $gateway 'cash-online-forbidden'|Out-Null
  Call DELETE "/api/v1/bookings/$($online.id)/hold" 204 $null $counter.accessToken|Out-Null
 }
 if($IncludeTickets -and !$ExchangeExpiryTest){
  if(!$RealDatabase){$event=@(Events $booking 'booking.confirmed' $held2.id);Deliver $ticket $event[0];Deliver $ticket $event[0];if(@(Events $ticket 'ticket.issued' $held2.id).Count -ne $held2.items.Count){throw 'Vé online bị phát lặp.'};$event=@(Events $booking 'booking.confirmed' $counterHold.id);Deliver $ticket $event[0];Deliver $ticket $event[0]}
  Wait-Projection "/api/v1/tickets/by-reservation/$($held2.id)" $s.accessToken $held2.items.Count
  $rows=Call GET "/api/v1/tickets/by-reservation/$($held2.id)" 200 $null $s.accessToken
  if($rows.Count -ne $held2.items.Count -or $rows[0].status -ne 'ISSUED'){throw 'Vé online không đúng số lượng.'}
  $t=$rows[0]
  Call GET "/api/v1/tickets/$($t.id)" 200 $null $s.accessToken|Out-Null
  Call GET "/api/v1/tickets/$($t.id)" 404 $null $admin.accessToken|Out-Null
  $other=Call GET "/api/v1/tickets/by-reservation/$($held2.id)" 200 $null $admin.accessToken;if($other){throw 'Lộ vé của người khác.'}
  $parts=$t.qrToken.Split('.');$canonical="v1|$(([Guid]$t.id).ToString('N'))|$(([Guid]$held2.id).ToString('N'))|$(([Guid]$next.id).ToString('N'))|$(([Guid]$held2.items[0].seatId).ToString('N'))|$(([Guid]$s.user.id).ToString('N'))|$(([Guid]$c.id).ToString('N'))"
  $mac=[Security.Cryptography.HMACSHA256]::new([Text.Encoding]::UTF8.GetBytes($env:Secrets__TicketQr));try{$signature=[Convert]::ToHexString($mac.ComputeHash([Text.Encoding]::UTF8.GetBytes($canonical))).ToLowerInvariant()}finally{$mac.Dispose()}
  if($parts.Count -ne 3 -or $parts[0] -ne 'v1' -or $parts[2] -ne $signature){throw 'Chữ ký HMAC không hợp lệ.'}
  $script:passed++;Write-Host 'PASS verify ticket HMAC independently'
  foreach($format in 'qr','pdf'){
   $url="$gateway/api/v1/tickets/$($t.id)/$format"
   $bad=Invoke-WebRequest $url -Headers @{Authorization="Bearer $($admin.accessToken)"} -SkipHttpErrorCheck;if($bad.StatusCode -ne 404){throw 'Lộ QR/PDF.'};$script:passed++
   $good=Invoke-WebRequest $url -Headers @{Authorization="Bearer $($s.accessToken)"} -SkipHttpErrorCheck
   if($good.StatusCode -ne 200){throw "Không tải được $format."}
   $bytes=$good.RawContentStream.ToArray()
   if($format -eq 'qr'){if($good.Headers['Content-Type'] -notmatch 'image/png' -or [Convert]::ToHexString($bytes[0..7]) -ne '89504E470D0A1A0A'){throw 'PNG QR sai định dạng.'}}
   else{if($good.Headers['Content-Type'] -notmatch 'application/pdf' -or [Text.Encoding]::ASCII.GetString($bytes[0..7]) -ne '%PDF-1.4'){throw 'PDF sai định dạng.'};$txt=[Text.Encoding]::ASCII.GetString($bytes);$x=[regex]::Match($txt,'startxref\s+(\d+)');if(!$x.Success -or $txt.Substring([int]$x.Groups[1].Value,4) -ne 'xref'){throw 'PDF xref sai.'}}
   $script:passed++;Write-Host "PASS $format download authorization and binary validation"
  }
  Wait-Projection "/api/v1/tickets/by-reservation/$($counterHold.id)" $counter.accessToken
  $cashTickets=Call GET "/api/v1/tickets/by-reservation/$($counterHold.id)" 200 $null $counter.accessToken
  if($cashTickets.Count -ne 1){throw 'Không phát vé quầy.'}
  Call GET '/ticket.js' 200|Out-Null
 }
 if($IncludeCheckin){
  $far=$rows[0];$input=@{qrToken=$far.qrToken}
  Call POST '/api/v1/checkin' 401 $input|Out-Null
  Call POST '/api/v1/checkin' 403 $input $s.accessToken|Out-Null
  Call POST '/api/v1/checkin' 403 $input $worker.accessToken|Out-Null
  Call POST '/api/v1/checkin' 409 $input $counter.accessToken|Out-Null
  $tampered=$far.qrToken.Substring(0,$far.qrToken.Length-1)+$(if($far.qrToken.EndsWith('0')){'1'}else{'0'})
  Call POST '/api/v1/checkin' 400 @{qrToken=$tampered} $counter.accessToken|Out-Null
  $near=Call POST '/api/v1/showtimes' 200 @{movieId=$film.id;auditoriumId=$room.id;startsAt=[DateTimeOffset]::UtcNow.AddMinutes(28).ToString('o');basePrice=80000;format=$updated.format} $admin.accessToken
  $h=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$near.id;seatIds=@($standard[0].seatId);channel='ONLINE'} $s.accessToken $gateway 'checkin-hold'
  $p=Call POST '/api/v1/payments' 200 @{reservationId=$h.id;method='MOCK'} $s.accessToken $gateway 'checkin-pay'
  $p=Call POST "/api/v1/payments/$($p.id)/mock-complete" 200 @{success=$true} $s.accessToken
  if(!$RealDatabase){$event=@(Events $payment 'payment.succeeded' $h.id);Deliver $booking $event[0];$event=@(Events $booking 'booking.confirmed' $h.id);Deliver $ticket $event[0]}
  Wait-Order $h.id $s.accessToken 'CONFIRMED'
  Wait-Projection "/api/v1/tickets/by-reservation/$($h.id)" $s.accessToken
  $t=(Call GET "/api/v1/tickets/by-reservation/$($h.id)" 200 $null $s.accessToken)[0]
  $payload=ConvertTo-Json -Compress @{qrToken=$t.qrToken}
  $client=[Net.Http.HttpClient]::new()
  try{
   $reqs=@();$tasks=@()
   foreach($token in @($counter.accessToken,$admin.accessToken)){
    $req=[Net.Http.HttpRequestMessage]::new([Net.Http.HttpMethod]::Post,"$gateway/api/v1/checkin");$req.Headers.Authorization=[Net.Http.Headers.AuthenticationHeaderValue]::new('Bearer',$token);$req.Content=[Net.Http.StringContent]::new($payload,[Text.Encoding]::UTF8,'application/json');$reqs+=$req;$tasks+=$client.SendAsync($req)
   }
   $results=@($tasks|ForEach-Object {$_.GetAwaiter().GetResult()})
   if(@($results|Where-Object StatusCode -eq 'OK').Count -ne 1 -or @($results|Where-Object StatusCode -eq 'Conflict').Count -ne 1){throw 'Hai lượt soát đồng thời không cho đúng 1 lần thành công.'}
   $script:passed++;Write-Host 'PASS concurrent check-in: exactly one success'
  }finally{foreach($r in $reqs){$r.Dispose()};$client.Dispose()}
  Call POST '/api/v1/checkin' 409 @{qrToken=$t.qrToken} $counter.accessToken|Out-Null
  $after=Call GET "/api/v1/tickets/$($t.id)" 200 $null $s.accessToken;if($after.status -ne 'CHECKED_IN' -or !$after.checkedInAt){throw 'Chưa ghi thời điểm soát.'}
  if(!$RealDatabase -and @(Events $ticket 'ticket.checked_in' $h.id).Count -ne 1){throw 'Outbox check-in bị lặp.'}
  $earlyRoom=Call POST '/api/v1/auditoriums' 200 @{cinemaId=$c.id;templateId=$template.id;name="Phòng cutoff $tag";format='2D'} $admin.accessToken
  $earlySeat=(Call GET "/api/v1/auditoriums/$($earlyRoom.id)/seats" 200|Where-Object seatType -eq 'STANDARD'|Select-Object -First 1)
  $cutoff=Call POST '/api/v1/showtimes' 200 @{movieId=$film.id;auditoriumId=$earlyRoom.id;startsAt=[DateTimeOffset]::UtcNow.AddMinutes(20).ToString('o');basePrice=80000;format='2D'} $admin.accessToken
  Call POST '/api/v1/bookings/hold' 409 @{showtimeId=$cutoff.id;seatIds=@($earlySeat.id);channel='ONLINE'} $s.accessToken $gateway 'online-cutoff'|Out-Null
 }
 if($RealExtended){
  function Wait-Property($path,$token,$property,$value){for($i=0;$i -lt 120;$i++){$r=Invoke-WebRequest "$gateway$path" -Headers @{Authorization="Bearer $token"} -SkipHttpErrorCheck;if($r.StatusCode -eq 200){$obj=$r.Content|ConvertFrom-Json;if($obj.$property -eq $value){return $obj}};Start-Sleep -Milliseconds 500};throw "$path không đạt $property=$value."}
  function RealBuy($showId,$seat,$key){$b=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$showId;seatIds=@($seat);channel='ONLINE'} $s.accessToken $gateway "$key-hold";$pay=Call POST '/api/v1/payments' 200 @{reservationId=$b.id;method='MOCK'} $s.accessToken $gateway "$key-pay";Call POST "/api/v1/payments/$($pay.id)/mock-complete" 200 @{success=$true} $s.accessToken|Out-Null;Wait-Order $b.id $s.accessToken 'CONFIRMED';Wait-Projection "/api/v1/tickets/by-reservation/$($b.id)" $s.accessToken;return $b}
  # SMTP sink chỉ loopback; không gửi thư bên ngoài.
  Call GET '/api/v1/notifications' 403 $null $s.accessToken|Out-Null
  $jobs=@();$expected=$held2.items.Count+$counterHold.items.Count+$h.items.Count
  for($i=0;$i -lt 120;$i++){$jobs=@(Call GET '/api/v1/notifications' 200 $null $admin.accessToken);if($jobs.Count -eq $expected -and @($jobs|Where-Object status -ne 'SENT').Count -eq 0){break};Start-Sleep -Milliseconds 500}
  if($jobs.Count -ne $expected -or @($jobs|Where-Object status -ne 'SENT').Count -or ($jobs|Measure-Object attempts -Sum).Sum -le $expected){throw 'SMTP PostgreSQL/Kafka chưa gửi đủ hoặc retry không hoạt động.'}
  $files=@(Get-ChildItem -LiteralPath $smtpDir -Filter 'mail-*.eml');if($files.Count -ne $expected){throw 'SMTP có thư thiếu hoặc lặp.'}
  foreach($file in $files){$mime=Get-Content -LiteralPath $file.FullName -Raw;if($mime -notmatch 'application/pdf' -or $mime -notmatch 'image/png'){throw 'Thiếu QR/PDF trong SMTP.'}}
  $script:passed++;Write-Host "PASS real SMTP: $expected thư, retry và đính kèm"
  # Hoàn toàn bộ MOCK.
  $q=Call GET "/api/v1/bookings/$($held2.id)/refund-quote" 200 $null $s.accessToken;if($q.amount -ne $held2.total){throw 'Báo giá hoàn thật sai.'}
  Call POST "/api/v1/bookings/$($held2.id)/refund" 200 $null $s.accessToken $gateway 'real-refund-1'|Out-Null
  Call POST "/api/v1/bookings/$($held2.id)/refund" 200 $null $s.accessToken $gateway 'real-refund-1'|Out-Null
  Wait-Order $held2.id $s.accessToken 'REFUNDED';Wait-Property "/api/v1/tickets/$($rows[0].id)" $s.accessToken 'status' 'CANCELLED'|Out-Null
  $map=Call GET "/api/v1/showtimes/$($next.id)/seat-map" 200;if(($map|Where-Object seatId -eq $held2.items[0].seatId).status -ne 'AVAILABLE'){throw 'Hoàn thật chưa nhả ghế.'}
  $script:passed++;Write-Host 'PASS real MOCK refund/idempotency, ticket cancelled, seat available'
  # CASH cần xác nhận thủ công.
  $cashQuote=Call GET "/api/v1/bookings/$($counterHold.id)/refund-quote" 200 $null $counter.accessToken
  Call POST "/api/v1/bookings/$($counterHold.id)/refund" 200 $null $counter.accessToken $gateway 'real-refund-cash'|Out-Null
  $refund=Wait-Property "/api/v1/payments/refunds/by-reservation/$($counterHold.id)" $counter.accessToken 'status' 'PENDING'
  if($refund.amount -ne $cashQuote.amount){throw 'Số tiền hoàn CASH không đúng.'}
  Call POST "/api/v1/payments/refunds/$($refund.id)/cash-complete" 403 $null $s.accessToken|Out-Null
  Call POST "/api/v1/payments/refunds/$($refund.id)/cash-complete" 200 $null $counter.accessToken|Out-Null
  Wait-Order $counterHold.id $counter.accessToken 'REFUNDED';Wait-Property "/api/v1/tickets/$($cashTickets[0].id)" $counter.accessToken 'status' 'CANCELLED'|Out-Null
  $script:passed++;Write-Host 'PASS real CASH refund requires authorised staff'
  # Đổi thất bại giữ vé cũ, đổi thành công phát vé mới.
  $partial=Call POST '/api/v1/showtimes' 200 @{movieId=$film.id;auditoriumId=$room.id;startsAt=[DateTimeOffset]::UtcNow.AddHours(3).ToString('o');basePrice=80000;format=$updated.format} $admin.accessToken
  $old=RealBuy $next.id $standard[0].seatId 'real-exchange-old'
  $oldT=(Call GET "/api/v1/tickets/by-reservation/$($old.id)" 200 $null $s.accessToken)[0]
  $path="/api/v1/bookings/$($old.id)/exchange";$input=@{showtimeId=$partial.id;seatIds=@($standard[1].seatId);mockSuccess=$false}
  $bad=Call POST $path 200 $input $s.accessToken $gateway 'real-exchange-fail'
  Wait-Order $bad.id $s.accessToken 'CANCELLED';Wait-Order $old.id $s.accessToken 'CONFIRMED';Wait-Property "/api/v1/tickets/$($oldT.id)" $s.accessToken 'status' 'ISSUED'|Out-Null
  $input.mockSuccess=$true;$new=Call POST $path 200 $input $s.accessToken $gateway 'real-exchange-success'
  Wait-Order $old.id $s.accessToken 'EXCHANGED';Wait-Order $new.id $s.accessToken 'CONFIRMED'
  $exchange=Wait-Property "/api/v1/bookings/$($old.id)/exchange-status" $s.accessToken 'status' 'SUCCESS'
  Wait-Property "/api/v1/tickets/$($oldT.id)" $s.accessToken 'status' 'CANCELLED'|Out-Null
  Wait-Projection "/api/v1/tickets/by-reservation/$($new.id)" $s.accessToken;Wait-Projection "/api/v1/invoices/by-reservation/$($new.id)" $s.accessToken
  $inv=Call GET "/api/v1/invoices/by-reservation/$($new.id)" 200 $null $s.accessToken
  if($inv.total -ne $new.total -or $exchange.difference -ne ($new.total-$old.total+$exchange.fee)){throw 'Đổi thật sai chênh lệch/hóa đơn.'}
  $script:passed++;Write-Host 'PASS real exchange failure and success, old/new tickets and invoice'
  # Hoàn một phần 50%.
  $part=RealBuy $partial.id $standard[0].seatId 'real-partial'
  $partQ=Call GET "/api/v1/bookings/$($part.id)/refund-quote" 200 $null $s.accessToken
  if($partQ.amount -ne $part.total/2){throw 'Hoàn một phần thật sai báo giá.'}
  Call POST "/api/v1/bookings/$($part.id)/refund" 200 $null $s.accessToken $gateway 'real-partial-refund'|Out-Null;Wait-Order $part.id $s.accessToken 'REFUNDED'
  # Báo cáo thật: đối soát từ đơn/quote, không đọc Outbox của service.
  $gross=[decimal]($held2.total+$counterHold.total+$h.total+$old.total+$new.total+$part.total)
  $refunded=[decimal]($q.amount+$cashQuote.amount+$partQ.amount)
  $adj=[decimal]($exchange.fee-$old.total)
  $net=$gross-$refunded+$adj
  $good=$false
  for($i=0;$i -lt 120;$i++){$summary=Call GET '/api/v1/reports/revenue/summary' 200 $null $admin.accessToken;$sums=$summary.movies;if(($sums|Measure-Object gross -Sum).Sum -eq $gross -and ($sums|Measure-Object refunded -Sum).Sum -eq $refunded -and ($sums|Measure-Object adjustment -Sum).Sum -eq $adj -and ($sums|Measure-Object net -Sum).Sum -eq $net -and ($sums|Measure-Object ticketsSold -Sum).Sum -eq 2){$good=$true;break};Start-Sleep -Milliseconds 500}
  if(!$good){throw "Báo cáo thật không đối soát: expected gross=$gross refund=$refunded adj=$adj net=$net."}
  Call GET '/api/v1/reports/revenue/summary' 403 $null $s.accessToken|Out-Null
  $xlsx=Invoke-WebRequest "$gateway/api/v1/reports/revenue/export" -Headers @{Authorization="Bearer $($admin.accessToken)"} -SkipHttpErrorCheck
  if($xlsx.StatusCode -ne 200 -or $xlsx.Headers['Content-Type'] -notmatch 'spreadsheetml.sheet'){throw 'Không xuất được Excel thật.'}
  $zip=[IO.Compression.ZipArchive]::new([IO.MemoryStream]::new($xlsx.RawContentStream.ToArray()))
  try{$reader=[IO.StreamReader]::new($zip.GetEntry('xl/worksheets/sheet1.xml').Open());try{[xml]$sheet=$reader.ReadToEnd()}finally{$reader.Dispose()};$sum=[decimal]0;foreach($row in @($sheet.worksheet.sheetData.row)|Where-Object {[int]$_.r -gt 1}){$cell=$row.c|Where-Object r -match '^F\d+$';$sum+=[decimal]$cell.v};if($sum -ne $net){throw 'Excel thật không khớp báo cáo.'}}finally{$zip.Dispose()}
  $script:passed++;Write-Host "PASS real Report/Kafka/PostgreSQL and Excel: gross=$gross refund=$refunded adjustment=$adj net=$net"
  # Gateway uses Redis for rate limiting; choose distinct synthetic users.
  $g2="http://127.0.0.1:$(Get-Port)";$env:Gateway__HoldPerMinute="3"
  $procs+=Start-App 'Gateway' 'Gateway.dll' $g2 '.redis-rate';Wait-Ready "$g2/gateway-health"
  $limitUser=Call POST '/api/v1/auth/register' 201 @{email="limit-$tag@example.test";fullName='Rate test';password=[Guid]::NewGuid().ToString('N')}
  $otherUser=Call POST '/api/v1/auth/register' 201 @{email="limit-other-$tag@example.test";fullName='Rate test other';password=[Guid]::NewGuid().ToString('N')}
  $badBody=@{showtimeId=[Guid]::Empty;seatIds=@();channel='ONLINE'}
  for($i=0;$i -lt 3;$i++){Call POST '/api/v1/bookings/hold' 400 $badBody $limitUser.accessToken $g2 "real-rate-$i"|Out-Null}
  $rateResponse=Invoke-WebRequest "$g2/api/v1/bookings/hold" -Method Post -ContentType 'application/json' -Headers @{Authorization="Bearer $($limitUser.accessToken)";'Idempotency-Key'='real-rate-block'} -Body (ConvertTo-Json $badBody -Compress) -SkipHttpErrorCheck
  if($rateResponse.StatusCode -ne 429 -or !$rateResponse.Headers['Retry-After']){throw 'Gateway Redis không giới hạn hoặc thiếu Retry-After.'}
  Call POST '/api/v1/bookings/hold' 400 $badBody $otherUser.accessToken $g2 'real-rate-other'|Out-Null
  $script:passed++;Write-Host 'PASS real Gateway Redis per-user rate limiter and Retry-After'
 }
 if($IncludeNotifications){
  Call GET '/api/v1/notifications' 403 $null $s.accessToken|Out-Null
  Call GET '/api/v1/notifications' 200 $null $admin.accessToken|Out-Null
  Call GET "/internal/users/$($s.user.id)" 403 $null $null $auth|Out-Null
  Call GET "/internal/tickets/$($rows[0].id)/pdf" 403 $null $null $ticket|Out-Null
  $e1=@(Events $ticket 'ticket.issued' $held2.id);$e2=@(Events $ticket 'ticket.issued' $counterHold.id)
  Deliver $notification $e1[0];Deliver $notification $e1[0];Deliver $notification $e2[0];Deliver $notification $e2[0]
  $jobs=@()
  for($i=0;$i -lt 30;$i++){$response=Invoke-WebRequest "$gateway/api/v1/notifications" -Headers @{Authorization="Bearer $($admin.accessToken)"} -SkipHttpErrorCheck;$jobs=@($response.Content|ConvertFrom-Json);if($jobs.Count -eq 2 -and @($jobs|Where-Object status -ne 'SENT').Count -eq 0){break};Start-Sleep -Milliseconds 500}
  if($jobs.Count -ne 2 -or @($jobs|Where-Object status -ne 'SENT').Count -ne 0 -or ($jobs|Measure-Object attempts -Sum).Sum -lt 3){throw 'SMTP không gửi thành công sau retry hoặc job bị lặp.'}
  $script:passed++;Write-Host 'PASS SMTP retry + two SENT jobs, one transient failure'
  $files=@(Get-ChildItem -LiteralPath $smtpDir -Filter 'mail-*.eml')
  if($files.Count -ne 2){throw "Nhận $($files.Count) thư thay vì đúng 2."}
  $mime=@($files|ForEach-Object {Get-Content -LiteralPath $_.FullName -Raw})
  foreach($m in $mime){if($m -notmatch 'application/pdf' -or $m -notmatch 'image/png' -or $m -notmatch 'JVBERi0xLjQ' -or $m -notmatch 'iVBORw0KGgo'){throw 'Thiếu đính kèm QR/PDF.'}}
  if(-not ($mime|Where-Object {$_ -match [regex]::Escape($customer.email)}) -or -not ($mime|Where-Object {$_ -match [regex]::Escape($workerInput.email)})){throw 'Email không đúng chủ vé.'}
  $script:passed++;Write-Host 'PASS SMTP MIME includes PDF and PNG for both synthetic recipients, no duplicates'
 }
 if($IncludeRefunds){
  $policy=Call GET '/api/v1/refund-policy' 200
  if($policy.fullHours -ne 24 -or $policy.partialHours -ne 2 -or $policy.partialPercent -ne 50){throw 'Chính sách mặc định sai.'}
  Call PUT '/api/v1/refund-policy' 403 $policy $s.accessToken|Out-Null
  Call PUT '/api/v1/refund-policy' 400 @{fullHours=2;partialHours=24;partialPercent=50;exchangeFee=10000} $admin.accessToken|Out-Null
  Call PUT '/api/v1/refund-policy' 200 $policy $admin.accessToken|Out-Null
  $quote=Call GET "/api/v1/bookings/$($held2.id)/refund-quote" 200 $null $s.accessToken
  if($quote.amount -ne $held2.total){throw 'Hoàn đủ tiền sai.'}
  Call GET "/api/v1/bookings/$($held2.id)/refund-quote" 404 $null $admin.accessToken|Out-Null
  $path="/api/v1/bookings/$($held2.id)/refund"
  Call POST $path 400 $null $s.accessToken|Out-Null
  $pending=Call POST $path 200 $null $s.accessToken $gateway 'refund-full'
  if($pending.status -ne 'REFUND_PENDING'){throw 'Đơn chưa vào trạng thái chờ hoàn.'}
  $same=Call POST $path 200 $null $s.accessToken $gateway 'refund-full'
  if($same.id -ne $pending.id){throw 'Hoàn lặp tạo đơn khác.'}
  $map=Call GET "/api/v1/showtimes/$($next.id)/seat-map" 200
  if(($map|Where-Object seatId -eq $held2.items[0].seatId).status -ne 'SOLD'){throw 'Nhả ghế trước khi hoàn tiền.'}
  $locked=Call GET "/api/v1/tickets/$($rows[0].id)" 200 $null $s.accessToken;if($locked.status -ne 'REFUND_PENDING'){throw 'Vé chưa khóa trước khi hoàn.'}
  $e=@(Events $booking 'booking.refund_requested' $held2.id);if($e.Count -ne 1){throw 'Event yêu cầu hoàn bị lặp.'};Deliver $payment $e[0];Deliver $payment $e[0]
  $f=@(Events $payment 'payment.refunded' $held2.id);if($f.Count -ne 1 -or $f[0].payload.amount -ne $quote.amount){throw 'Hoàn tiền mô phỏng bị lặp/sai số tiền.'};Deliver $booking $f[0];Deliver $booking $f[0]
  Wait-Order $held2.id $s.accessToken 'REFUNDED'
  $b=@(Events $booking 'booking.refunded' $held2.id);if($b.Count -ne 1){throw 'Sự kiện hoàn vé lặp.'};Deliver $ticket $b[0];Deliver $ticket $b[0]
  $after=Call GET "/api/v1/tickets/$($rows[0].id)" 200 $null $s.accessToken;if($after.status -ne 'CANCELLED'){throw 'Vé hoàn chưa hủy.'}
  $map=Call GET "/api/v1/showtimes/$($next.id)/seat-map" 200;if(($map|Where-Object seatId -eq $held2.items[0].seatId).status -ne 'AVAILABLE'){throw 'Hoàn xong chưa nhả ghế.'}
  $late=Call GET "/api/v1/bookings/$($h.id)/refund-quote" 200 $null $s.accessToken
  if($late.amount -ne 0){throw 'Vé quá hạn vẫn được báo hoàn.'}
  Call POST "/api/v1/bookings/$($h.id)/refund" 409 $null $s.accessToken $gateway 'refund-too-late'|Out-Null
  $q=Call GET "/api/v1/bookings/$($counterHold.id)/refund-quote" 200 $null $counter.accessToken
  $p=Call POST "/api/v1/bookings/$($counterHold.id)/refund" 200 $null $counter.accessToken $gateway 'refund-cash'
  $e=@(Events $booking 'booking.refund_requested' $counterHold.id);Deliver $payment $e[0]
  if(@(Events $payment 'payment.refunded' $counterHold.id).Count -ne 0){throw 'Tiền mặt bị đánh dấu hoàn tự động.'}
  $cashRefund=Call GET "/api/v1/payments/refunds/by-reservation/$($counterHold.id)" 200 $null $counter.accessToken;if($cashRefund.status -ne 'PENDING'){throw 'Tiền mặt chưa chờ xác nhận.'}
  Call POST "/api/v1/payments/refunds/$($cashRefund.id)/cash-complete" 403 $null $s.accessToken|Out-Null
  Call POST "/api/v1/payments/refunds/$($cashRefund.id)/cash-complete" 404 $null $admin.accessToken|Out-Null
  Call POST "/api/v1/payments/refunds/$($cashRefund.id)/cash-complete" 200 $null $counter.accessToken|Out-Null
  $f=@(Events $payment 'payment.refunded' $counterHold.id);Deliver $booking $f[0];$b=@(Events $booking 'booking.refunded' $counterHold.id);Deliver $ticket $b[0];Wait-Order $counterHold.id $counter.accessToken 'REFUNDED'
  $partial=Call POST '/api/v1/showtimes' 200 @{movieId=$film.id;auditoriumId=$room.id;startsAt=[DateTimeOffset]::UtcNow.AddHours(3).ToString('o');basePrice=80000;format=$updated.format} $admin.accessToken
  $hold=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$partial.id;seatIds=@($standard[1].seatId);channel='ONLINE'} $s.accessToken $gateway 'partial-hold'
  $payment3=Call POST '/api/v1/payments' 200 @{reservationId=$hold.id;method='MOCK'} $s.accessToken $gateway 'partial-payment'
  Call POST "/api/v1/payments/$($payment3.id)/mock-complete" 200 @{success=$true} $s.accessToken|Out-Null
  $e=@(Events $payment 'payment.succeeded' $hold.id);Deliver $booking $e[0];$e=@(Events $booking 'booking.confirmed' $hold.id);Deliver $ticket $e[0]
  $partialQuote=Call GET "/api/v1/bookings/$($hold.id)/refund-quote" 200 $null $s.accessToken
  if($partialQuote.amount -ne $hold.total/2){throw 'Báo giá hoàn 50% sai.'}
  Call POST "/api/v1/bookings/$($hold.id)/refund" 200 $null $s.accessToken $gateway 'partial-refund'|Out-Null
  $e=@(Events $booking 'booking.refund_requested' $hold.id);Deliver $payment $e[0];$f=@(Events $payment 'payment.refunded' $hold.id);if($f[0].payload.amount -ne $partialQuote.amount){throw 'Hoàn một phần sai số tiền.'};Deliver $booking $f[0];$b=@(Events $booking 'booking.refunded' $hold.id);Deliver $ticket $b[0];Wait-Order $hold.id $s.accessToken 'REFUNDED'
 }
 if($IncludeExchange){
  $oldHold=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$next.id;seatIds=@($standard[0].seatId);channel='ONLINE'} $s.accessToken $gateway 'exchange-old-hold'
  $oldPayment=Call POST '/api/v1/payments' 200 @{reservationId=$oldHold.id;method='MOCK'} $s.accessToken $gateway 'exchange-old-payment'
  Call POST "/api/v1/payments/$($oldPayment.id)/mock-complete" 200 @{success=$true} $s.accessToken|Out-Null
  $event=@(Events $payment 'payment.succeeded' $oldHold.id);Deliver $booking $event[0];$event=@(Events $booking 'booking.confirmed' $oldHold.id);Deliver $ticket $event[0];Deliver $payment $event[0]
  $oldTicket=(Call GET "/api/v1/tickets/by-reservation/$($oldHold.id)" 200 $null $s.accessToken)[0]
  $exInput=@{showtimeId=$partial.id;seatIds=@($standard[1].seatId);mockSuccess=$false}
  $exPath="/api/v1/bookings/$($oldHold.id)/exchange"
  Call POST $exPath 404 $exInput $admin.accessToken $gateway 'exchange-other'|Out-Null
  $new=Call POST $exPath 200 $exInput $s.accessToken $gateway 'exchange-fail'
  $same=Call POST $exPath 200 $exInput $s.accessToken $gateway 'exchange-fail';if($same.id -ne $new.id){throw 'Yêu cầu đổi lặp tạo đơn mới.'}
  $state=Call GET "/api/v1/bookings/$($oldHold.id)/exchange-status" 200 $null $s.accessToken
  if($state.status -ne 'PENDING' -or $state.difference -ne ($state.newTotal-$state.oldTotal+$state.fee)){throw 'Tính chênh lệch đổi vé sai.'}
  $original=Call GET "/api/v1/bookings/$($oldHold.id)" 200 $null $s.accessToken;if($original.status -ne 'EXCHANGE_PENDING'){throw 'Đơn cũ chưa khóa.'}
  $event=@(Events $booking 'booking.exchange_requested' $state.id);Deliver $payment $event[0]
  $event=@(Events $payment 'payment.exchange_settled' $state.id);Deliver $booking $event[0];Deliver $booking $event[0]
  $event=@(Events $booking 'booking.exchange_failed' $state.id);if($event.Count -ne 1){throw 'Thiếu/trùng sự kiện thất bại.'};Deliver $ticket $event[0];Deliver $payment $event[0]
  $original=Call GET "/api/v1/bookings/$($oldHold.id)" 200 $null $s.accessToken;if($original.status -ne 'CONFIRMED'){throw 'Đổi lỗi làm mất đơn cũ.'}
  $oldT=Call GET "/api/v1/tickets/$($oldTicket.id)" 200 $null $s.accessToken;if($oldT.status -ne 'ISSUED'){throw 'Đổi lỗi làm mất vé cũ.'}
  $failedNew=Call GET "/api/v1/bookings/$($new.id)" 200 $null $s.accessToken;if($failedNew.status -ne 'CANCELLED'){throw 'Đổi lỗi không hủy đơn mới.'}
  $exInput.mockSuccess=$true
  $new=Call POST $exPath 200 $exInput $s.accessToken $gateway 'exchange-success'
  $state=Call GET "/api/v1/bookings/$($oldHold.id)/exchange-status" 200 $null $s.accessToken
  $event=@(Events $booking 'booking.exchange_requested' $state.id);Deliver $payment $event[0]
  $event=@(Events $payment 'payment.exchange_settled' $state.id);Deliver $booking $event[0];Deliver $booking $event[0]
  $changed=@(Events $booking 'booking.exchanged' $state.id);if($changed.Count -ne 1){throw 'Đổi thành công bị lặp.'};Deliver $ticket $changed[0]
  $confirmed=@(Events $booking 'booking.confirmed' $new.id);Deliver $ticket $confirmed[0];Deliver $payment $confirmed[0]
  Wait-Order $oldHold.id $s.accessToken 'EXCHANGED';Wait-Order $new.id $s.accessToken 'CONFIRMED'
  $oldT=Call GET "/api/v1/tickets/$($oldTicket.id)" 200 $null $s.accessToken;if($oldT.status -ne 'CANCELLED'){throw 'Đổi thành công chưa hủy vé cũ.'}
  $newT=Call GET "/api/v1/tickets/by-reservation/$($new.id)" 200 $null $s.accessToken;if($newT.Count -ne $new.items.Count){throw 'Đổi chưa phát đúng vé mới.'}
  Wait-Projection "/api/v1/invoices/by-reservation/$($held2.id)" $s.accessToken
  $inv=Call GET "/api/v1/invoices/by-reservation/$($new.id)" 200 $null $s.accessToken;if($inv.total -ne $new.total){throw 'Hóa đơn đơn đổi sai tổng.'}
  $cheap=Call POST '/api/v1/showtimes' 200 @{movieId=$film.id;auditoriumId=$room.id;startsAt=[DateTimeOffset]::UtcNow.AddHours(6).ToString('o');basePrice=30000;format=$updated.format} $admin.accessToken
  $cheaper=Call POST "/api/v1/bookings/$($new.id)/exchange" 200 @{showtimeId=$cheap.id;seatIds=@($standard[0].seatId);mockSuccess=$true} $s.accessToken $gateway 'exchange-negative'
  $state=Call GET "/api/v1/bookings/$($new.id)/exchange-status" 200 $null $s.accessToken;if($state.difference -ge 0){throw 'Không tính đúng chênh lệch âm.'}
  $event=@(Events $booking 'booking.exchange_requested' $state.id);Deliver $payment $event[0];$event=@(Events $payment 'payment.exchange_settled' $state.id);Deliver $booking $event[0];$changed=@(Events $booking 'booking.exchanged' $state.id);Deliver $ticket $changed[0]
  Wait-Order $new.id $s.accessToken 'EXCHANGED';Wait-Order $cheaper.id $s.accessToken 'CONFIRMED'
  Call GET '/exchange.js' 200|Out-Null
 }
 if($ExchangeExpiryTest){
  $map=Call GET "/api/v1/showtimes/$($bookable.id)/seat-map" 200;$seat=($map|Where-Object type -eq 'STANDARD'|Select-Object -First 1).seatId
  $oldHold=Call POST '/api/v1/bookings/hold' 200 @{showtimeId=$bookable.id;seatIds=@($seat);channel='ONLINE'} $s.accessToken $gateway 'expiry-ex-old'
  $oldPay=Call POST '/api/v1/payments' 200 @{reservationId=$oldHold.id;method='MOCK'} $s.accessToken $gateway 'expiry-ex-old-pay'
  Call POST "/api/v1/payments/$($oldPay.id)/mock-complete" 200 @{success=$true} $s.accessToken|Out-Null
  $event=@(Events $payment 'payment.succeeded' $oldHold.id);Deliver $booking $event[0];$event=@(Events $booking 'booking.confirmed' $oldHold.id);Deliver $ticket $event[0]
  $oldT=(Call GET "/api/v1/tickets/by-reservation/$($oldHold.id)" 200 $null $s.accessToken)[0]
  $new=Call POST "/api/v1/bookings/$($oldHold.id)/exchange" 200 @{showtimeId=$next.id;seatIds=@($seat);mockSuccess=$true} $s.accessToken $gateway 'expiry-ex-new'
  $state=Call GET "/api/v1/bookings/$($oldHold.id)/exchange-status" 200 $null $s.accessToken
  $event=@(Events $booking 'booking.exchange_requested' $state.id);Deliver $payment $event[0]
  $paid=@(Events $payment 'payment.exchange_settled' $state.id);if($paid[0].payload.status -ne 'SUCCESS'){throw 'Settlement chưa thành công.'}
  Start-Sleep -Seconds 8
  Wait-Order $oldHold.id $s.accessToken 'CONFIRMED';Wait-Order $new.id $s.accessToken 'EXPIRED'
  $failed=@(Events $booking 'booking.exchange_failed' $state.id);if($failed.Count -ne 1){throw 'Worker chưa hoàn nguyên yêu cầu đổi hết hạn.'};Deliver $ticket $failed[0];Deliver $payment $failed[0]
  Deliver $booking $paid[0]
  $after=Call GET "/api/v1/tickets/$($oldT.id)" 200 $null $s.accessToken;if($after.status -ne 'ISSUED'){throw 'Vé cũ chưa được khôi phục.'}
  $afterPay=Call GET "/api/v1/payments/$($state.newPaymentId)" 200 $null $s.accessToken;if($afterPay.status -ne 'REFUNDED'){throw 'Chênh lệch thanh toán đến muộn chưa bù trừ.'}
  $again=Call GET "/api/v1/bookings/$($new.id)" 200 $null $s.accessToken;if($again.status -ne 'EXPIRED'){throw 'Đơn hết hạn bị xác nhận nhầm.'}
 }
 if($IncludeReport){
  Call GET '/api/v1/reports/revenue/by-movie' 401|Out-Null
  Call GET '/api/v1/reports/revenue/by-movie' 403 $null $s.accessToken|Out-Null
  Call GET '/api/v1/reports/revenue/by-showtime' 403 $null $counter.accessToken|Out-Null
  Call GET '/api/v1/reports/revenue/by-movie?from=2026-12-25T00%3A00%3A00Z&to=2026-12-24T00%3A00%3A00Z' 400 $null $admin.accessToken|Out-Null
  $raw=Invoke-WebRequest "$booking/__test/events" -Headers @{'X-Saga-Test-Key'=$env:Secrets__SagaTestBridge};$events=@($raw.Content|ConvertFrom-Json|Where-Object type -in 'booking.confirmed','booking.refunded','booking.exchanged'|Sort-Object occurredAt)
  $orders=@{};$gross=[decimal]0;$refunded=[decimal]0;$adjustment=[decimal]0;$tickets=0
  foreach($event in $events){
   Deliver $report $event
   switch($event.type){
    'booking.confirmed' {$orders[$event.payload.reservationId]=$event.payload;$gross+=[decimal]$event.payload.total;$tickets+=@($event.payload.items).Count}
    'booking.refunded' {$refunded+=[decimal]$event.payload.amount;$tickets-=@($orders[$event.payload.reservationId].items).Count}
    'booking.exchanged' {$adjustment+=[decimal]$event.payload.fee-[decimal]$event.payload.oldTotal;$tickets-=@($orders[$event.payload.oldReservationId].items).Count}
   }
  }
  Deliver $report $events[0];Deliver $report $events[-1]
  foreach($route in 'by-movie','by-showtime','daily'){
   $list=Call GET "/api/v1/reports/revenue/$route" 200 $null $admin.accessToken
   if(($list|Measure-Object gross -Sum).Sum -ne $gross -or ($list|Measure-Object refunded -Sum).Sum -ne $refunded -or ($list|Measure-Object adjustment -Sum).Sum -ne $adjustment -or ($list|Measure-Object net -Sum).Sum -ne ($gross-$refunded+$adjustment) -or ($list|Measure-Object ticketsSold -Sum).Sum -ne $tickets){throw "Báo cáo $route không khớp sự kiện."}
  }
  $script:passed++;Write-Host "PASS revenue reconciliation gross=$gross refunded=$refunded adjustment=$adjustment net=$($gross-$refunded+$adjustment) tickets=$tickets"
  $empty=Call GET '/api/v1/reports/revenue/daily?from=2000-01-01T00%3A00%3A00Z&to=2000-01-02T00%3A00%3A00Z' 200 $null $admin.accessToken
  if($empty){throw 'Khoảng không có dữ liệu vẫn trả doanh thu.'}
 }
 if($IncludeExport){
  $summary=Call GET '/api/v1/reports/revenue/summary' 200 $null $admin.accessToken
  if(($summary.movies|Measure-Object net -Sum).Sum -ne ($gross-$refunded+$adjustment)){throw 'Dashboard summary sai doanh thu.'}
  $deny=Invoke-WebRequest "$gateway/api/v1/reports/revenue/export" -Headers @{Authorization="Bearer $($s.accessToken)"} -SkipHttpErrorCheck;if($deny.StatusCode -ne 403){throw 'Không chặn xuất báo cáo của khách.'};$script:passed++
  $xlsx=Invoke-WebRequest "$gateway/api/v1/reports/revenue/export" -Headers @{Authorization="Bearer $($admin.accessToken)"} -SkipHttpErrorCheck
  if($xlsx.StatusCode -ne 200 -or $xlsx.Headers['Content-Type'] -notmatch 'spreadsheetml.sheet'){throw 'Không nhận được Excel.'}
  $ms=[IO.MemoryStream]::new($xlsx.RawContentStream.ToArray());$zip=[IO.Compression.ZipArchive]::new($ms)
  try{
   function XRead($name){$entry=$zip.GetEntry($name);if(!$entry){throw "Missing $name"};$reader=[IO.StreamReader]::new($entry.Open());try{[xml]$reader.ReadToEnd()}finally{$reader.Dispose()}}
   $wb=XRead 'xl/workbook.xml';if(@($wb.workbook.sheets.sheet).Count -ne 3){throw 'Excel phải có 3 sheet.'}
   $a=XRead 'xl/worksheets/sheet1.xml';$net=[decimal]0
   foreach($row in @($a.worksheet.sheetData.row)|Where-Object {[int]$_.r -gt 1}){$cell=$row.c|Where-Object r -match '^F\d+$';if($cell.t -eq 's' -or !$cell.v){throw 'Tiền thuần xuất sai kiểu ô.'};$net+=[decimal]$cell.v}
   if($net -ne ($gross-$refunded+$adjustment)){throw "Excel net $net không khớp API."}
   $file=Join-Path $root '.local-backup\sprint-8.2\bao-cao-doanh-thu-test.xlsx';New-Item -ItemType Directory -Force -Path (Split-Path $file)|Out-Null;[IO.File]::WriteAllBytes($file,$xlsx.RawContentStream.ToArray())
   $script:passed++;Write-Host 'PASS workbook 3 worksheets, numeric net reconciles'
  }finally{$zip.Dispose();$ms.Dispose()}
  Call GET '/report.js' 200|Out-Null
 }
 if($RateTest){
  $h=@{showtimeId=$bookable.id;seatIds=@([Guid]::NewGuid().ToString());channel='ONLINE'}
  1..3|ForEach-Object {Call POST '/api/v1/bookings/hold' 400 $h $s.accessToken|Out-Null}
  Call POST '/api/v1/bookings/hold' 429 $h $s.accessToken|Out-Null
  Call POST '/api/v1/bookings/hold' 400 $h $admin.accessToken|Out-Null
  Write-Host 'PASS per-account hold limiter: fourth call 429, other account unaffected'
 }
 if($SeedTest){
  $env:SEED_ADMIN_EMAIL=$env:Auth__BootstrapAdminEmail;$env:SEED_ADMIN_PASSWORD=$env:Auth__BootstrapAdminPassword
  & (Join-Path $root 'scripts\seed-demo.ps1') -BaseUrl $gateway -DemoOnly
  & (Join-Path $root 'scripts\seed-demo.ps1') -BaseUrl $gateway -DemoOnly
  $movies=Call GET '/api/v1/movies' 200;$rooms=Call GET '/api/v1/auditoriums' 200;$shows=Call GET '/api/v1/showtimes' 200
  $m=@($movies|Where-Object title -eq '[DEMO] Hành trình ánh sao');$r=@($rooms|Where-Object name -eq '[DEMO] Phòng 1')
  if($m.Count -ne 1 -or $r.Count -ne 1 -or @($shows|Where-Object {$_.movieId -eq $m[0].id -and $_.auditoriumId -eq $r[0].id}).Count -ne 1){throw 'Seed bị tạo trùng.'}
  $script:passed++;Write-Host 'PASS seed demo idempotent twice'
 }
 Write-Host "PASSED $passed HTTP checks. Storage: $(if($RealDatabase){'isolated PostgreSQL'}else{'test memory only'})."
}finally{
 foreach($p in $procs){if(!$p.HasExited){Stop-Process -Id $p.Id -ErrorAction SilentlyContinue}}
}
