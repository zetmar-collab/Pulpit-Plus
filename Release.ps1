param([string]$CertificateThumbprint,[string]$TimestampServer)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
$compiler=Join-Path $env:LOCALAPPDATA 'Programs\Inno Setup 6\ISCC.exe'
if(!(Test-Path $compiler)){$compiler=(Get-Command ISCC.exe).Source}
if($CertificateThumbprint){
    $cert=Get-ChildItem Cert:\CurrentUser\My,Cert:\LocalMachine\My -CodeSigningCert |
        Where-Object {$_.Thumbprint -eq $CertificateThumbprint -and $_.HasPrivateKey -and $_.NotAfter -gt (Get-Date)} |
        Select-Object -First 1
    if(!$cert -or !$cert.Verify() -or $cert.Subject -eq $cert.Issuer){throw 'Brak zaufanego certyfikatu wydawcy.'}
}
function Protect-ReleaseFile([string]$File){
    if(!$CertificateThumbprint){return}
    $opts=@{FilePath=$File;Certificate=$cert;HashAlgorithm='SHA256'}
    if($TimestampServer){$opts.TimestampServer=$TimestampServer}
    $signed=Set-AuthenticodeSignature @opts
    if($signed.Status -ne 'Valid' -or (Get-AuthenticodeSignature $File).Status -ne 'Valid'){throw "Podpis nieprawidłowy: $File"}
}
function Test-ReleaseFile([string]$File){
    $folder=[IO.Directory]::CreateTempSubdirectory("PP23-test-").FullName
    $p=Start-Process -FilePath (Resolve-Path $File).Path -WorkingDirectory $folder -ArgumentList '--test' -WindowStyle Hidden -PassThru
    if(!$p.WaitForExit(45000) -or $p.ExitCode -ne 0){throw "Błąd testów w $folder"}
    Get-Content "$folder\result.txt"
}
dotnet publish -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=None -o .\Program -warnaserror
if($LASTEXITCODE){throw 'Błąd kompilacji EXE'}
dotnet publish -c Release -r win-x64 --self-contained true -p:RuntimeFrameworkVersion=8.0.31 -p:DebugType=None -o .\bin\SetupPayload -warnaserror
if($LASTEXITCODE){throw 'Błąd kompilacji pakietu'}
foreach($file in '.\Program\Pulpit Plus.exe','.\bin\SetupPayload\Pulpit Plus.exe'){
    Protect-ReleaseFile $file
    Test-ReleaseFile $file
}
& $compiler /Q PulpitPlus.iss
if($LASTEXITCODE){throw 'Błąd kompilacji instalatora'}
$setup='Pulpit-Plus-2.3.1-Setup-x64.exe'
Protect-ReleaseFile $setup
$zip='Pulpit-Plus-2.3.1-x64.zip'
Copy-Item -LiteralPath '.\Program\Pulpit Plus.exe' -Destination 'Pulpit-Plus-2.3.1-x64.exe' -Force
Compress-Archive -LiteralPath '.\Program\Pulpit Plus.exe','.\Program\Instrukcja.txt' -DestinationPath $zip -Force
Get-FileHash $setup,$zip,'Pulpit-Plus-2.3.1-x64.exe' | ForEach-Object {"$($_.Hash.ToLowerInvariant())  $([IO.Path]::GetFileName($_.Path))"} | Set-Content -Encoding ascii SHA256SUMS-2.3.1.txt
Get-Content SHA256SUMS-2.3.1.txt
