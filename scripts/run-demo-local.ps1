param([switch]$DemoOnly,[ValidateRange(0,36000)][int]$Seconds=0,[ValidateRange(0,10000)][int]$PortOffset=0)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new()
if(!$DemoOnly){throw 'Chỉ chạy với -DemoOnly; dữ liệu bộ nhớ sẽ mất khi dừng.'}
$root=Split-Path $PSScriptRoot -Parent
$env:ASPNETCORE_ENVIRONMENT='Development';$env:Service__RequireDatabase='false'
$env:Gateway__RequireRedis='false';$env:ConnectionStrings__ServiceDb='';$env:Redis__Connection='';$env:Kafka__BootstrapServers='';$env:Smtp__Enabled='false';$env:Telemetry__Enabled='false'
$env:Saga__UseTestBridge='true';$env:Booking__TestHoldSeconds='600'
foreach($service in @('Auth','Movie','Cinema','Showtime','Booking','Payment','Ticket','Notification','Report')){[Environment]::SetEnvironmentVariable($service+'__UseMemoryForTests','true','Process')}
foreach($key in @('Jwt','InternalService','PaymentCallback','TicketQr','SagaTestBridge')){[Environment]::SetEnvironmentVariable('Secrets__'+$key,[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48)),'Process')}
$env:Auth__BootstrapAdminEmail='admin@example.test'
$env:Auth__BootstrapAdminPassword=if($env:DEMO_ADMIN_PASSWORD){$env:DEMO_ADMIN_PASSWORD}else{[Guid]::NewGuid().ToString('N')}
$services=@('auth','movie','cinema','showtime','booking','payment','ticket','notification','report')
$addresses=@{frontend=("http://127.0.0.1:"+(5080+$PortOffset));gateway=("http://127.0.0.1:"+(5090+$PortOffset))}
for($i=0;$i -lt $services.Count;$i++){$addresses[$services[$i]]='http://127.0.0.1:'+(5101+$i+$PortOffset)}
foreach($name in $addresses.Keys){
 $port=([Uri]$addresses[$name]).Port;$socket=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$port);try{$socket.Start()}catch{throw "Cổng $port đang bận, không dừng tiến trình đang dùng."}finally{$socket.Stop()}
 [Environment]::SetEnvironmentVariable(('ReverseProxy__Clusters__'+$name+'__Destinations__default__Address'),$addresses[$name]+'/','Process')
 [Environment]::SetEnvironmentVariable(('Services__'+$name),$addresses[$name]+'/','Process')
}
$env:SEED_ADMIN_EMAIL=$env:Auth__BootstrapAdminEmail;$env:SEED_ADMIN_PASSWORD=$env:Auth__BootstrapAdminPassword
$env:Logging__LogLevel__System__Net__Http__HttpClient='Warning';$env:Logging__LogLevel__Yarp='Warning'
$log=Join-Path $root ('.local-backup/demo-'+[Guid]::NewGuid().ToString('N'));New-Item -ItemType Directory -Force -Path $log|Out-Null
$window=@{};if($IsWindows){$window.WindowStyle='Hidden'}
$procs=@()
function Start-App($name,$folder,$dll){
 $dir=Join-Path $root "RapChieuPhim/$folder";$file=Join-Path $dir "bin/Debug/net10.0/$dll";if(!(Test-Path $file)){throw 'Cần chạy dotnet build RapChieuPhim/RapChieuPhim.slnx trước.'}
 $env:Service__Name=$name;$env:ASPNETCORE_URLS=$addresses[$name]
 Start-Process dotnet -ArgumentList @("bin/Debug/net10.0/$dll") -WorkingDirectory $dir @window -PassThru -RedirectStandardOutput (Join-Path $log "$name.out.log") -RedirectStandardError (Join-Path $log "$name.err.log")
}
function Wait-Ready($url){for($i=0;$i -lt 80;$i++){try{$r=Invoke-WebRequest $url -TimeoutSec 2 -SkipHttpErrorCheck;if($r.StatusCode -eq 200){return}}catch{};Start-Sleep -Milliseconds 250};throw "Không khởi động: $url"}
$eventTargets=@{
 'payment.succeeded'=@('booking');'payment.failed'=@('booking');'payment.exchange_settled'=@('booking');'payment.refunded'=@('booking')
 'booking.exchange_requested'=@('payment');'booking.exchange_failed'=@('payment','ticket');'booking.exchanged'=@('ticket','report')
 'booking.refund_requested'=@('payment');'booking.refunded'=@('ticket','report');'booking.payment_rejected'=@('payment')
 'booking.confirmed'=@('payment','ticket','report');'ticket.issued'=@('notification')
}
$seen=[Collections.Generic.HashSet[string]]::new();$header=@{'X-Saga-Test-Key'=$env:Secrets__SagaTestBridge}
try{
 foreach($service in $services){$procs+=Start-App $service 'CinemaAPI' 'Clime.dll';Wait-Ready ($addresses[$service]+'/health')}
 $procs+=Start-App 'frontend' 'RapChieuPhim' 'RapChieuPhim.dll';$procs+=Start-App 'gateway' 'Gateway' 'Gateway.dll';Wait-Ready ($addresses.gateway+'/gateway-health')
 & (Join-Path $root 'scripts/seed-demo.ps1') -DemoOnly -BaseUrl $addresses.gateway
 Write-Host "DEMO_READY $($addresses.gateway)"
 Write-Host "ADMIN: $($env:Auth__BootstrapAdminEmail) | Mật khẩu demo: $($env:Auth__BootstrapAdminPassword)"
 Write-Host 'Chỉ dữ liệu bộ nhớ, MOCK/CASH mô phỏng, không gửi email thật. Ctrl+C để dừng.'
 $end=if($Seconds -gt 0){[DateTime]::UtcNow.AddSeconds($Seconds)}else{[DateTime]::MaxValue}
 while([DateTime]::UtcNow -lt $end){
   foreach($source in @('booking','payment','ticket','notification','report')){
    try{$events=Invoke-RestMethod ($addresses[$source]+'/__test/events') -Headers $header -TimeoutSec 3
     foreach($e in $events){if(!$eventTargets.ContainsKey($e.type)){continue};foreach($target in $eventTargets[$e.type]){
      $key="$($e.eventId):$target";if($seen.Contains($key)){continue}
      try{$response=Invoke-WebRequest ($addresses[$target]+'/__test/events/consume') -Method Post -ContentType 'application/json' -Headers $header -Body (ConvertTo-Json $e -Depth 30 -Compress) -TimeoutSec 3 -SkipHttpErrorCheck;if($response.StatusCode -eq 204){$seen.Add($key)|Out-Null;Write-Host "DEMO_EVENT $($e.type) -> $target"}}catch{}
     }}
    }catch{}
   }
   Start-Sleep -Milliseconds 250
 }
}finally{foreach($proc in $procs){if(!$proc.HasExited){Stop-Process -Id $proc.Id -ErrorAction SilentlyContinue}}}