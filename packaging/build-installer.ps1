















[CmdletBinding()]
param(
    [string]$Version,
    [string]$PublishDir,
    [string]$OutputDir,
    [string]$WixCulture = 'zh-CN',
    [switch]$SkipValidate
)

$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'

$packagingDir = $PSScriptRoot
$repoRoot     = Split-Path -Parent $packagingDir
$objDir       = Join-Path $packagingDir 'obj'



function Invoke-Wix {
    param([string[]]$Arguments)
    $prev = $ErrorActionPreference
    $ErrorActionPreference = 'Continue'
    try {
        $out = & wix @Arguments 2>&1 | Out-String
        $code = $LASTEXITCODE
    } finally { $ErrorActionPreference = $prev }
    [pscustomobject]@{ ExitCode = $code; Output = $out }
}



$AppFilesGuid = '{3F6B9C2E-8D41-4A7B-B0C5-2E9F7D4A1C63}'


if (-not $Version) {
    $Version = if ($env:APP_VERSION) { $env:APP_VERSION } else {
        (Select-Xml -Path (Join-Path $PSScriptRoot '../src/MediaOrganizer.Android/MediaOrganizer.Android.csproj') `
            -XPath '/Project/PropertyGroup/ApplicationDisplayVersion').Node.InnerText
    }
}
if ($Version -notmatch '^\d+(\.\d+){1,3}$') {
    throw "版本号 '$Version' 不符合 MSI 要求（形如 1.4.0 或 1.4.0.1）"
}

if (-not $PublishDir) { $PublishDir = Join-Path $packagingDir 'publish/win-x64' }
if (-not $OutputDir)  { $OutputDir  = Join-Path $packagingDir 'releases' }
$PublishDir = (Resolve-Path -LiteralPath $PublishDir).Path


$wix = Get-Command wix -ErrorAction SilentlyContinue
if (-not $wix) {
    throw "未找到 wix CLI。安装：dotnet tool install --global wix --version 5.0.2（并确保 ~/.dotnet/tools 在 PATH 上）"
}
$wixVersion = ((& wix --version) | Out-String).Trim()
Write-Host "==> $wixVersion"
if ($wixVersion -notmatch '\b([4-9])\.\d+') { throw "需要 WiX v5（当前 $wixVersion）" }



if (-not (Test-Path -LiteralPath (Join-Path $PublishDir 'MediaOrganizer.Desktop.exe') -PathType Leaf)) {
    throw "发布目录缺少 MediaOrganizer.Desktop.exe，请先跑 .\publish.ps1（$PublishDir）"
}
foreach ($managed in 'MediaOrganizer.Core.dll', 'MediaOrganizer.Shared.dll', 'MediaOrganizer.Desktop.dll', 'coreclr.dll') {
    if (Test-Path -LiteralPath (Join-Path $PublishDir $managed) -PathType Leaf) {
        throw "发布目录存在 $managed，Native AOT 编译未生效（请确认 publish.ps1 用了 -p:PublishAot=true）"
    }
}
$files = @(Get-ChildItem -LiteralPath $PublishDir -File -Recurse | Sort-Object FullName)


$AppIcon = Join-Path $repoRoot 'src\MediaOrganizer.Desktop\Assets\app-icon.ico'
if (-not (Test-Path -LiteralPath $AppIcon)) { throw "找不到应用图标：$AppIcon" }


New-Item -ItemType Directory -Force -Path $objDir | Out-Null
New-Item -ItemType Directory -Force -Path $OutputDir | Out-Null

$esc = { param($s) [System.Security.SecurityElement]::Escape($s) }

function Get-HarvestId([string]$RelativePath) {
    $sha = [System.Security.Cryptography.SHA256]::Create()
    try {
        $key = "$AppFilesGuid|$($RelativePath.ToLowerInvariant())"
        $hash = $sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($key))
        return [Guid]::new([byte[]]$hash[0..15]).ToString('N')
    } finally { $sha.Dispose() }
}

$directories = @($PublishDir) + @(Get-ChildItem -LiteralPath $PublishDir -Directory -Recurse |
    Sort-Object FullName | Select-Object -ExpandProperty FullName)
$components = foreach ($directory in $directories) {
    $relative = $directory.Substring($PublishDir.Length).TrimStart('\', '/')
    if ($relative) {
        $id = 'D' + (Get-HarvestId $relative)
        $guid = ([guid]$id.Substring(1)).ToString('B')
        $subdir = " Subdirectory=`"$(& $esc $relative)`""
        $keyName = $id
        $remove = "<RemoveFolder Id=`"Remove$id`" On=`"uninstall`" />"
    } else {
        $id = 'MediaOrganizerFiles'
        $guid = $AppFilesGuid
        $subdir = ''
        $keyName = 'Installed'
        $remove = '<RemoveFolder Id="RemoveApplicationFolder" Directory="APPLICATIONFOLDER" On="uninstall" />
        <RemoveFolder Id="RemoveLocalAppProgramsDir" Directory="LocalAppProgramsDir" On="uninstall" />'
    }
    $entries = foreach ($file in $files) {
        if ($file.DirectoryName -ne $directory) { continue }
        $fileId = 'F' + (Get-HarvestId $file.FullName.Substring($PublishDir.Length))
        "        <File Id=`"$fileId`" Source=`"$(& $esc $file.FullName)`" />"
    }
    @"
      <Component Id="$id" Guid="$guid"$subdir>
        <RegistryValue Root="HKCU" Key="Software\MediaOrganizer" Name="$keyName"
                       Type="integer" Value="1" KeyPath="yes" />
        $remove
$($entries -join [Environment]::NewLine)
      </Component>
"@
}
$harvest = @"
<Wix xmlns="http://wixtoolset.org/schemas/v4/wxs">
  <Fragment>
    <ComponentGroup Id="MediaOrganizerFiles" Directory="APPLICATIONFOLDER">
$($components -join [Environment]::NewLine)
    </ComponentGroup>
  </Fragment>
</Wix>
"@
$harvestPath = Join-Path $objDir 'Harvest.wxs'
[System.IO.File]::WriteAllText($harvestPath, $harvest, (New-Object System.Text.UTF8Encoding($true)))
Write-Host "==> 已生成 $harvestPath（$($files.Count) 个文件）"


$msiPath = Join-Path $OutputDir "MediaOrganizer-windows-x64-$Version.msi"
$buildArgs = @(
    'build'
    (Join-Path $packagingDir 'Product.wxs')
    $harvestPath
    '-ext'; 'WixToolset.UI.wixext'
    '-culture'; $WixCulture
    '-d'; "Version=$Version"
    '-d'; "AppIcon=$AppIcon"
    '-intermediatefolder'; (Join-Path $objDir 'wix')
    '-o'; $msiPath
)
Write-Host "==> wix build -> $msiPath"
$build = Invoke-Wix $buildArgs
Write-Host $build.Output.TrimEnd()
if ($build.ExitCode -ne 0) { throw "wix build 失败（exit=$($build.ExitCode)）" }
if (-not (Test-Path -LiteralPath $msiPath)) { throw "wix build 返回成功但未产出 $msiPath" }



if (-not $SkipValidate) {
    Write-Host "==> wix msi validate"
    $validation = Invoke-Wix @('msi'; 'validate'; $msiPath)
    $lines = @($validation.Output -split "`r?`n" | Where-Object { $_ -match 'WIX\d+' })
    foreach ($line in $lines) { Write-Host "    $line" }
    $errors = @($lines | Where-Object { $_ -match 'error WIX\d+' })
    if ($errors -or $validation.ExitCode -ne 0) {
        throw "MSI ICE 校验未通过（$($errors.Count) 条 error）"
    }
}

$size = (Get-Item -LiteralPath $msiPath).Length
Write-Host ("==> 完成：{0}（{1:N1} MB，内含 {2} 个文件、发布目录 {3:N1} MB）" -f `
    $msiPath, ($size / 1MB), $files.Count, (
        ($files | Measure-Object Length -Sum).Sum / 1MB))
