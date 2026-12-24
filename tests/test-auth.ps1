param([switch]$RealDatabase,[switch]$IncludeMovies,[switch]$IncludeCinema)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new()
$root=Split-Path $PSScriptRoot -Parent
function Get-Port {$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$l.Start();try{return $l.LocalEndpoint.Port}finally{$l.Stop()}}
$ap=Get-Port;$gp=Get-Port;$fp=Get-Port;$mp=Get-Port;$cp=Get-Port
$auth="http://127.0.0.1:$ap";$gateway="http://127.0.0.1:$gp";$front="http://127.0.0.1:$fp";$movie="http://127.0.0.1:$mp";$cinema="http://127.0.0.1:$cp"
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:Secrets__Jwt=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Service__Name='auth'
$env:Service__RequireDatabase=if($RealDatabase){'true'}else{'false'}
$env:Auth__UseMemoryForTests=if($RealDatabase){'false'}else{'true'}
# RealDatabase only accepts explicit isolated DB configuration; never run against user data.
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
$procs=@();$passed=0
function Start-App($folder,$dll,$url,$suffix=""){
 $dir=Join-Path $root "RapChieuPhim\$folder"
 $env:ASPNETCORE_URLS=$url
 $p=Start-Process dotnet -ArgumentList @("$dir\bin\Debug\net10.0\$dll") -WorkingDirectory $dir -WindowStyle Hidden -PassThru -RedirectStandardOutput "$PSScriptRoot\test-$folder$suffix.stdout.log" -RedirectStandardError "$PSScriptRoot\test-$folder$suffix.stderr.log"
 return $p
}
function Wait-Ready($url){for($i=0;$i -lt 40;$i++){try{$r=Invoke-WebRequest $url -TimeoutSec 2 -SkipHttpErrorCheck;if($r.StatusCode -eq 200){return}}catch{};Start-Sleep -Milliseconds 500};throw "Không khởi động: $url"}
function Call($method,$path,$expected,$body=$null,$token=$null,$base=$gateway){
 $args=@{Uri="$base$path";Method=$method;SkipHttpErrorCheck=$true;TimeoutSec=15}
 if($token){$args.Headers=@{Authorization="Bearer $token"}}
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
 $procs+=Start-App 'RapChieuPhim' 'RapChieuPhim.dll' $front
 $procs+=Start-App 'Gateway' 'Gateway.dll' $gateway
 Wait-Ready "$auth/health";Wait-Ready "$front/health";Wait-Ready "$gateway/gateway-health"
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
 Write-Host "PASSED $passed HTTP checks. Storage: $(if($RealDatabase){'isolated PostgreSQL'}else{'test memory only'})."
}finally{
 foreach($p in $procs){if(!$p.HasExited){Stop-Process -Id $p.Id -ErrorAction SilentlyContinue}}
}