




















[CmdletBinding()]
param(
    [string]$Configuration = 'Release',
    [string]$RuntimeIdentifier = 'win-x64',
    [string]$OutputDir
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$repoRoot = Split-Path -Parent $PSScriptRoot
$project  = Join-Path $repoRoot 'src/MediaOrganizer.Desktop/MediaOrganizer.Desktop.csproj'

if (-not $OutputDir) {
    $OutputDir = Join-Path $PSScriptRoot "publish/$RuntimeIdentifier"
}

Write-Host "==> 发布 $Configuration / $RuntimeIdentifier (Native AOT)"



$versionArgs = @()
if ($env:APP_VERSION) {
    $versionArgs += @("-p:Version=$($env:APP_VERSION)", "-p:InformationalVersion=$($env:APP_VERSION)")
    Write-Host "==> 程序集版本 = $($env:APP_VERSION)"
}

dotnet publish $project `
    -c $Configuration `
    -r $RuntimeIdentifier `
    --self-contained true `
    -p:PublishAot=true `
    -p:PublishSingleFile=false `
    @versionArgs `
    -o $OutputDir

if ($LASTEXITCODE -ne 0) { throw "dotnet publish 失败（exit=$LASTEXITCODE）" }



$symbolDir = Join-Path $PSScriptRoot "symbols/$RuntimeIdentifier"
New-Item -ItemType Directory -Force -Path $symbolDir | Out-Null
foreach ($pdb in Get-ChildItem -Path $OutputDir -Filter '*.pdb' -File) {
    Move-Item -Force $pdb.FullName (Join-Path $symbolDir $pdb.Name)
    Write-Host "==> 符号已移出：$($pdb.Name) → $symbolDir"
}



$leftover = Get-ChildItem -Path $OutputDir -Filter '*.pdb' -Recurse -File
if ($leftover) { throw "发布目录仍有 $($leftover.Count) 个 .pdb 未清理" }



if (-not (Test-Path (Join-Path $OutputDir 'MediaOrganizer.Desktop.exe'))) {
    throw "发布目录未找到 MediaOrganizer.Desktop.exe，疑似未按 Native AOT 发布"
}
if (Test-Path (Join-Path $OutputDir 'MediaOrganizer.Core.dll')) {
    throw "发布目录仍存在 MediaOrganizer.Core.dll，AOT 编译未生效"
}

$size = (Get-ChildItem -Path $OutputDir -Recurse -File | Measure-Object Length -Sum).Sum
$count = (Get-ChildItem -Path $OutputDir -Recurse -File).Count
Write-Host "==> 完成：$OutputDir"
Write-Host ("     {0} 个文件，共 {1:N1} MB" -f $count, ($size / 1MB))
