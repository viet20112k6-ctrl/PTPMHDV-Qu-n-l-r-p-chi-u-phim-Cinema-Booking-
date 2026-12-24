param([switch]$RealDatabase)
$ErrorActionPreference='Stop'
[Console]::OutputEncoding=[Text.UTF8Encoding]::new()
$root=Split-Path $PSScriptRoot -Parent
function Get-Port {$l=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,0);$l.Start();try{return $l.LocalEndpoint.Port}finally{$l.Stop()}}
$ap=Get-Port;$gp=Get-Port;$fp=Get-Port
$auth="http://127.0.0.1:$ap";$gateway="http://127.0.0.1:$gp";$front="http://127.0.0.1:$fp"
$env:ASPNETCORE_ENVIRONMENT='Development'
$env:Secrets__Jwt=[Convert]::ToBase64String([Security.Cryptography.RandomNumberGenerator]::GetBytes(48))
$env:Service__Name='auth'
$env:Service__RequireDatabase=if($RealDatabase){'true'}else{'false'}
$env:Auth__UseMemoryForTests=if($RealDatabase){'false'}else{'true'}
# RealDatabase only accepts explicit isolated DB configuration; never run against user data.
if($RealDatabase -and (!$env:ConnectionStrings__ServiceDb -or $env:ConnectionStrings__ServiceDb -notmatch 'Database=csdl_xac_thuc_test(?:;|$)')){throw 'Cần CSDL thử nghiệm csdl_xac_thuc_test riêng đã khởi tạo schema.'}
$tag=[Guid]::NewGuid().ToString('N')
$env:Auth__BootstrapAdminEmail="admin-$tag@example.test"
$env:Auth__BootstrapAdminPassword=[Guid]::NewGuid().ToString('N')
$env:ReverseProxy__Clusters__auth__Destinations__default__Address="$auth/"
$env:ReverseProxy__Clusters__frontend__Destinations__default__Address="$front/"
$procs=@();$passed=0
function Start-App($folder,$dll,$url){
 $dir=Join-Path $root "RapChieuPhim\$folder"
 $env:ASPNETCORE_URLS=$url
 $p=Start-Process dotnet -ArgumentList @("$dir\bin\Debug\net10.0\$dll") -WorkingDirectory $dir -WindowStyle Hidden -PassThru -RedirectStandardOutput "$PSScriptRoot\test-$folder.stdout.log" -RedirectStandardError "$PSScriptRoot\test-$folder.stderr.log"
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
 Write-Host "PASSED $passed HTTP checks. Storage: $(if($RealDatabase){'isolated PostgreSQL'}else{'test memory only'})."
}finally{
 foreach($p in $procs){if(!$p.HasExited){Stop-Process -Id $p.Id -ErrorAction SilentlyContinue}}
}