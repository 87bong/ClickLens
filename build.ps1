# ClickLens 빌드 스크립트
#   사용법:  PowerShell 에서  .\build.ps1
#   결과물:  dist\ClickLens.exe  +  dist\ClickLens_v버전.zip (블로그/깃허브에 올릴 파일)
$ErrorActionPreference = 'Stop'
$ProgressPreference = 'SilentlyContinue'
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
Set-Location $root

# 1) C# 컴파일러 찾기 (vswhere 우선 → 주요 Visual Studio 경로 폴백)
$csc = $null
$vswhere = "${env:ProgramFiles(x86)}\Microsoft Visual Studio\Installer\vswhere.exe"
if (Test-Path $vswhere) {
  $found = & $vswhere -latest -products * -requires Microsoft.Component.MSBuild -find "MSBuild\**\Bin\Roslyn\csc.exe" 2>$null | Select-Object -First 1
  if ($found -and (Test-Path $found)) { $csc = $found }
}
if (-not $csc) {
  $candidates = @(
    "${env:ProgramFiles}\Microsoft Visual Studio\2022\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles}\Microsoft Visual Studio\2022\Professional\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles}\Microsoft Visual Studio\2022\Community\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2022\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles}\Microsoft Visual Studio\2019\Enterprise\MSBuild\Current\Bin\Roslyn\csc.exe",
    "${env:ProgramFiles(x86)}\Microsoft Visual Studio\2019\BuildTools\MSBuild\Current\Bin\Roslyn\csc.exe"
  )
  $csc = $candidates | Where-Object { Test-Path $_ } | Select-Object -First 1
}
if (-not $csc) {
  $csc = Get-ChildItem "${env:ProgramFiles}\Microsoft Visual Studio","${env:ProgramFiles(x86)}\Microsoft Visual Studio" -Recurse -Filter csc.exe -ErrorAction SilentlyContinue |
    Where-Object { $_.FullName -match 'Roslyn\\csc\.exe$' } |
    Sort-Object FullName -Descending |
    Select-Object -First 1 -ExpandProperty FullName
}
if (-not $csc) { throw "C# 컴파일러(csc.exe)를 찾지 못했습니다. Visual Studio Build Tools 를 설치해 주세요." }
$fw = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319"
$refs = @('System.dll','System.Core.dll','System.Drawing.dll','System.Windows.Forms.dll','System.Web.Extensions.dll') | ForEach-Object { "/r:$fw\$_" }

New-Item -ItemType Directory -Force -Path "$root\assets","$root\dist","$root\obj" | Out-Null

# 2) 아이콘 생성 (없을 때만)
if (-not (Test-Path "$root\assets\app.ico")) {
  & $csc /nologo /noconfig /target:exe /out:"$root\obj\IconGen.exe" "/r:$fw\System.Drawing.dll" "$root\tools\IconGen.cs"
  if ($LASTEXITCODE -ne 0) { throw "아이콘 생성기 빌드 실패" }
  & "$root\obj\IconGen.exe" "$root\assets\app.ico"
}

# 3) 버전 읽기
$ver = (Select-String -Path "$root\src\AppInfo.cs" -Pattern 'Version = "([^"]+)"').Matches[0].Groups[1].Value
Write-Host "Building ClickLens v$ver ..." -ForegroundColor Cyan

# 4) 컴파일
$src = Get-ChildItem "$root\src\*.cs" | ForEach-Object { $_.FullName }
& $csc /nologo /noconfig /target:winexe /platform:anycpu /optimize+ /codepage:65001 /langversion:latest /nowarn:1701,1702 `
  /out:"$root\dist\ClickLens.exe" /win32icon:"$root\assets\app.ico" /win32manifest:"$root\app.manifest" `
  /resource:"$root\assets\app.ico,ClickLens.app.ico" @refs @src
if ($LASTEXITCODE -ne 0) { throw "빌드 실패" }

# 5) 배포용 zip
$zip = "$root\dist\ClickLens_v$ver.zip"
if (Test-Path $zip) { Remove-Item $zip }
Compress-Archive -Path "$root\dist\ClickLens.exe" -DestinationPath $zip
Write-Host "완료: dist\ClickLens.exe, $zip" -ForegroundColor Green
