param([string]$Rid = [System.Runtime.InteropServices.RuntimeInformation]::RuntimeIdentifier)
$ErrorActionPreference = 'Stop'
if ($Rid -notmatch '^(win|linux|osx)-(arm64|x64)$') { throw "Unsupported RID" }
$root = Join-Path $PSScriptRoot "artifacts/$Rid"
$client = Join-Path $root 'client'
$server = Join-Path $root 'server'
if ($IsMacOS) { $client = Join-Path $root 'OpenTODO.app/Contents/MacOS' }
dotnet publish "$PSScriptRoot/Desktop" -c Release -r $Rid -p:PublishAot=true -o $client
if ($LASTEXITCODE) { throw 'Native desktop publish failed' }
dotnet publish "$PSScriptRoot/Server" -c Release -r $Rid -p:PublishAot=true -o $server
if ($LASTEXITCODE) { throw 'Native server publish failed' }
foreach ($folder in @($client,$server)) {
    if (Get-ChildItem -LiteralPath $folder -Filter '*.runtimeconfig.json') { throw "Non-native output in $folder" }
}
$archive = Join-Path $PSScriptRoot "artifacts/OpenTODO-$Rid.zip"
if ($IsMacOS) {
    Copy-Item "$PSScriptRoot/Desktop/Info.plist" "$root/OpenTODO.app/Contents/"
    Get-ChildItem -LiteralPath $client -Filter '*.dSYM' | ForEach-Object { Move-Item -LiteralPath $_.FullName -Destination $PSScriptRoot/artifacts -Force }
    codesign --force --deep --sign - "$root/OpenTODO.app"
    if ($LASTEXITCODE) { throw 'Local ad-hoc signing failed' }
}
if ($IsWindows) {
    Compress-Archive -LiteralPath "$client/OpenTODO.exe","$server/OpenTODO.Server.exe","$server/e_sqlite3.dll" -DestinationPath $archive -Force
} else {
    Push-Location $root
    try {
        $app = if ($IsMacOS) { 'OpenTODO.app' } else { 'client' }
        zip -9qr $archive $app server -x '*.pdb' '*.dbg' '*.dSYM/*'
        if ($LASTEXITCODE) { throw 'Packaging failed' }
    } finally { Pop-Location }
}

