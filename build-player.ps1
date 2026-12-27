# Run with PowerShell 7 from a clean checkout on Windows x64.
[CmdletBinding()]
param([string]$Out = (Join-Path $PSScriptRoot 'dist'))
$ErrorActionPreference = 'Stop'
$Out = [IO.Path]::GetFullPath($Out)
New-Item -Path $Out -ItemType Directory -Force | Out-Null
$publish = Join-Path $Out ('build-' + [guid]::NewGuid().ToString('N'))
$proj = Join-Path $PSScriptRoot '源码\Panel.csproj'
[xml]$project = [IO.File]::ReadAllText($proj)
$version = $project.Project.PropertyGroup.Version
$zip = Join-Path $Out "GunsPlayer-v$version-win-x64.zip"
dotnet publish $proj -c Release -o $publish --nologo
if ($LASTEXITCODE) { throw "Publish failed ($LASTEXITCODE)." }
$exe = Join-Path $publish 'GunsPlayer.exe'
# The Web SDK may emit extra metadata and an IIS module. The loopback-only player uses Kestrel.
$allowed = @('GunsPlayer.exe','GunsPlayer.staticwebassets.endpoints.json','web.config','aspnetcorev2_inprocess.dll')
if ((Get-ChildItem -LiteralPath $publish -File | Where-Object Name -NotIn $allowed) -or !(Test-Path -LiteralPath $exe)) {
    throw 'Unexpected publish output. Check single-file settings before releasing.'
}
# Export from a new directory so the package always uses defaults, never personal settings.
& $exe --export $zip | Out-Host
if ($LASTEXITCODE -or !(Test-Path -LiteralPath $zip)) { throw 'Player export failed.' }
Add-Type -AssemblyName System.IO.Compression.FileSystem
$archive = [IO.Compression.ZipFile]::OpenRead($zip)
try {
    $wanted = @('GunsPlayer.exe','枪械配置.json','使用说明.txt','LICENSE.txt','THIRD-PARTY-NOTICES.txt') | ForEach-Object { "GUNS配置中心/$_" }
    if ($archive.Entries.Count -ne $wanted.Count -or (Compare-Object $wanted $archive.Entries.FullName -CaseSensitive)) {
        throw "Unexpected file in package."
    }
    $inputStream = $archive.GetEntry('GUNS配置中心/GunsPlayer.exe').Open()
    try {
        if ((Get-FileHash -InputStream $inputStream).Hash -ne (Get-FileHash -LiteralPath $exe).Hash) { throw "Player hash mismatch." }
    } finally { $inputStream.Dispose() }
} finally { $archive.Dispose() }
$hash = (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLowerInvariant()
[IO.File]::WriteAllText("$zip.sha256", "$hash  " + [IO.Path]::GetFileName($zip) + [Environment]::NewLine,[Text.Encoding]::ASCII)
Write-Host "Package $zip"
Write-Host "SHA256  $hash"
