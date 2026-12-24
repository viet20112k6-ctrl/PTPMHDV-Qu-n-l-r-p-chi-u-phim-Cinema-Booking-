param([string]$BaseUrl='http://127.0.0.1:5090',[switch]$DemoOnly)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new()
$uri=[Uri]$BaseUrl
if(!$DemoOnly -or !$uri.IsLoopback){throw 'Chỉ chạy với -DemoOnly và địa chỉ loopback của máy thử nghiệm.'}
if(!$env:SEED_ADMIN_EMAIL -or !$env:SEED_ADMIN_PASSWORD){throw 'Cần SEED_ADMIN_EMAIL và SEED_ADMIN_PASSWORD của tài khoản quản trị thử.'}
$base=$BaseUrl.TrimEnd('/')+'/api/v1'
function Api($method,$path,$body=$null,$auth=$true){
 $args=@{Uri="$base$path";Method=$method;SkipHttpErrorCheck=$true;TimeoutSec=20};if($auth){$args.Headers=@{Authorization="Bearer $script:token"}};if($null -ne $body){$args.ContentType='application/json';$args.Body=ConvertTo-Json $body -Depth 10 -Compress}
 $r=Invoke-WebRequest @args;if($r.StatusCode -notin 200,201,204){throw "$method $path failed: $($r.StatusCode)"};if($r.Content){return $r.Content|ConvertFrom-Json}
}
$session=Api POST '/auth/login' @{email=$env:SEED_ADMIN_EMAIL;password=$env:SEED_ADMIN_PASSWORD} $false
if($session.user.role -ne 'ADMIN'){throw 'Cần tài khoản ADMIN.'};$script:token=$session.accessToken
$genre=Api GET '/genres'|Where-Object name -eq '[DEMO] Phiêu lưu'|Select-Object -First 1
if(!$genre){$genre=Api POST '/genres' @{name='[DEMO] Phiêu lưu'}}
$movie=Api GET '/movies'|Where-Object title -eq '[DEMO] Hành trình ánh sao'|Select-Object -First 1
if(!$movie){$movie=Api POST '/movies' @{title='[DEMO] Hành trình ánh sao';description='Phim hư cấu dùng để thử hệ thống';durationMinutes=120;rating='P';genreIds=@($genre.id)}}
$cinema=Api GET '/cinemas'|Where-Object name -eq '[DEMO] Cinema Việt'|Select-Object -First 1
if(!$cinema){$cinema=Api POST '/cinemas' @{name='[DEMO] Cinema Việt';address='Địa chỉ mô phỏng'}}
$template=Api GET '/seat-templates'|Where-Object name -eq '[DEMO] 3 hàng'|Select-Object -First 1
if(!$template){$template=Api POST '/seat-templates' @{name='[DEMO] 3 hàng';layout=@(@('STANDARD','STANDARD','AISLE','STANDARD','STANDARD'),@('VIP','VIP','AISLE','VIP','VIP'),@('COUPLE','COUPLE','AISLE','COUPLE','COUPLE'))}}
$room=Api GET '/auditoriums'|Where-Object {$_.name -eq '[DEMO] Phòng 1' -and $_.cinemaId -eq $cinema.id}|Select-Object -First 1
if(!$room){$room=Api POST '/auditoriums' @{cinemaId=$cinema.id;templateId=$template.id;name='[DEMO] Phòng 1';format='2D'}}
$rule=Api GET '/price-rules'|Where-Object name -eq '[DEMO] Phụ thu VIP'|Select-Object -First 1
if(!$rule){$rule=Api POST '/price-rules' @{name='[DEMO] Phụ thu VIP';seatType='VIP';dayType='ANY';multiplier=1;surcharge=20000;priority=1;active=$true}}
$show=Api GET '/showtimes'|Where-Object {$_.movieId -eq $movie.id -and $_.auditoriumId -eq $room.id -and $_.status -eq 'OPEN' -and [DateTimeOffset]$_.startsAt -gt [DateTimeOffset]::UtcNow.AddHours(1)}|Select-Object -First 1
if(!$show){$show=Api POST '/showtimes' @{movieId=$movie.id;auditoriumId=$room.id;startsAt=[DateTimeOffset]::UtcNow.AddDays(2).ToString('o');basePrice=80000;format=$room.format}}
Write-Host 'Dữ liệu DEMO đã sẵn sàng (không sửa bản ghi không phải DEMO).'
Write-Host "Phim: $($movie.title); phòng: $($room.name); suất: $($show.id)"