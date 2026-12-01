# 一次性脚本：下载原作素材包并把 .nwp 解成 assets\ 与 sound\
# 用法：powershell -ExecutionPolicy Bypass -File setup-assets.ps1

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path

$url = "https://github.com/LIN4RUN/naiwa-desktop-pet/releases/download/v2.5.1/naiwa-pet-v2.5.1-portable.zip"
$zip = Join-Path $env:TEMP "naiwa-portable.zip"
$unz = Join-Path $env:TEMP "naiwa-unzipped"

if ((Test-Path $zip) -and ((Get-Item $zip).Length -gt 150MB)) {
    Write-Host "已存在素材包，跳过下载"
} else {
    Write-Host "下载素材包（约 187MB），可能需要几分钟..."
    Invoke-WebRequest -Uri $url -OutFile $zip -UseBasicParsing
    Write-Host "下载完成"
}

if (Test-Path $unz) { Remove-Item $unz -Recurse -Force }
Write-Host "解压..."
Expand-Archive -Path $zip -DestinationPath $unz -Force

Add-Type -AssemblyName System.IO.Compression.FileSystem

function Unpack-Nwp([string]$nwpPath, [string]$outDir) {
    if (-not (Test-Path $nwpPath)) {
        Write-Host ("  跳过（文件不存在）: " + (Split-Path $nwpPath -Leaf))
        return
    }
    if (Test-Path $outDir) { Remove-Item $outDir -Recurse -Force }
    New-Item -ItemType Directory -Path $outDir -Force | Out-Null

    $tmp = Join-Path $env:TEMP ("nwp_" + [guid]::NewGuid().ToString("N"))
    [System.IO.Compression.ZipFile]::ExtractToDirectory($nwpPath, $tmp)
    $sub = Get-ChildItem $tmp -Directory | Select-Object -First 1
    $srcDir = if ($sub) { $sub.FullName } else { $tmp }

    Copy-Item (Join-Path $srcDir "*.png") $outDir -Force
    $n = (Get-ChildItem $outDir -Filter *.png).Count
    Remove-Item $tmp -Recurse -Force
    Write-Host ("  " + (Split-Path $outDir -Leaf) + ": " + $n + " 帧")
}

Write-Host "解包动画素材..."
Unpack-Nwp (Join-Path $unz "idle_gif.nwp") (Join-Path $root "assets\idle")
Unpack-Nwp (Join-Path $unz "素材.nwp")     (Join-Path $root "assets\laugh")
Unpack-Nwp (Join-Path $unz "rest.nwp")     (Join-Path $root "assets\rest")
Unpack-Nwp (Join-Path $unz "sad.nwp")      (Join-Path $root "assets\sad")
Unpack-Nwp (Join-Path $unz "walk.nwp")     (Join-Path $root "assets\walk")
Unpack-Nwp (Join-Path $unz "dance.nwp")    (Join-Path $root "assets\dance")

Write-Host "复制音频..."
$snd = Join-Path $root "sound"
New-Item -ItemType Directory -Path $snd -Force | Out-Null
Copy-Item (Join-Path $unz "原版笑声.wav") (Join-Path $snd "laugh.wav") -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $unz "cry.wav")      (Join-Path $snd "cry.wav")   -Force -ErrorAction SilentlyContinue
Copy-Item (Join-Path $unz "dance.mp3")    (Join-Path $snd "dance.mp3") -Force -ErrorAction SilentlyContinue

Write-Host ""
Write-Host "素材准备完成。接着运行 build.bat 编译，或直接使用已编译的 naiwa-pet.exe。"
