param([int]$Port,[string]$OutputDir,[switch]$FailFirst)
$ErrorActionPreference='Stop'
New-Item -ItemType Directory -Force -Path $OutputDir|Out-Null
$listener=[Net.Sockets.TcpListener]::new([Net.IPAddress]::Loopback,$Port);$listener.Start()
[IO.File]::WriteAllText((Join-Path $OutputDir 'ready.txt'),'ready')
$sent=0;$failed=$false
try{
 while($true){
  $client=$listener.AcceptTcpClient()
  try{
   $client.ReceiveTimeout=15000;$stream=$client.GetStream();$reader=[IO.StreamReader]::new($stream,[Text.Encoding]::ASCII);$writer=[IO.StreamWriter]::new($stream,[Text.Encoding]::ASCII);$writer.NewLine="`r`n";$writer.AutoFlush=$true
   $writer.WriteLine('220 local-smtp-test ESMTP');$recipient=$false
   while($null -ne ($line=$reader.ReadLine())){
    if($line -match '^(EHLO|HELO) '){$writer.WriteLine('250 local-smtp-test')}
    elseif($line -match '^MAIL FROM:'){$writer.WriteLine('250 OK')}
    elseif($line -match '^RCPT TO:.*@example\.test>\s*$'){$recipient=$true;$writer.WriteLine('250 OK')}
    elseif($line -match '^RCPT TO:'){$writer.WriteLine('550 test recipient only')}
    elseif($line -eq 'DATA'){
     if(!$recipient){$writer.WriteLine('554 no synthetic recipient');continue}
     $writer.WriteLine('354 End data with <CR><LF>.<CR><LF>');$msg=[Text.StringBuilder]::new()
     while($null -ne ($data=$reader.ReadLine()) -and $data -ne '.') {if($data.StartsWith('..')){$data=$data.Substring(1)};[void]$msg.AppendLine($data)}
     if($FailFirst -and !$failed){$failed=$true;$writer.WriteLine('451 temporary test failure')}else{$sent++;[IO.File]::WriteAllText((Join-Path $OutputDir ("mail-$sent.eml")),$msg.ToString());$writer.WriteLine('250 message accepted')}
     $recipient=$false
    }elseif($line -eq 'QUIT'){$writer.WriteLine('221 bye');break}elseif($line -eq 'RSET'){$recipient=$false;$writer.WriteLine('250 OK')}else{$writer.WriteLine('250 OK')}
   }
  }catch{}finally{$client.Dispose()}
 }
}finally{$listener.Stop()}