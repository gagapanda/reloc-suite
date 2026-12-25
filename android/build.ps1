$ErrorActionPreference = 'Stop'

$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$build = Join-Path $root 'build'
New-Item -ItemType Directory -Force -Path $build | Out-Null
New-Item -ItemType Directory -Force -Path (Join-Path $build 'classes') | Out-Null

function Find-Tool([string]$name, [string[]]$candidates) {
    foreach ($c in $candidates) {
        if ($c -and (Test-Path $c)) { return (Resolve-Path $c).Path }
    }
    $cmd = Get-Command $name -ErrorAction SilentlyContinue
    if ($cmd) { return $cmd.Source }
    return $null
}

$jdkHome = $env:JAVA_HOME
$javac = if ($jdkHome) { Join-Path $jdkHome 'bin\javac.exe' } else { $null }
$java = if ($jdkHome) { Join-Path $jdkHome 'bin\java.exe' } else { $null }
if (-not $javac -or -not (Test-Path $javac)) {
    $javac = Find-Tool 'javac' @()
    if ($javac) { $java = Join-Path (Split-Path -Parent $javac) 'java.exe' }
}
if (-not $javac) { throw 'javac not found. Set JAVA_HOME to a JDK 17 installation.' }

$sdkCandidates = New-Object System.Collections.Generic.List[string]
foreach ($v in @($env:ANDROID_HOME, $env:ANDROID_SDK_ROOT)) { if ($v) { $sdkCandidates.Add($v) } }
$sdkCandidates.Add((Join-Path $env:LOCALAPPDATA 'Android\Sdk'))
$sdkCandidates.Add('D:\software\Web2BlueBuilder\android-sdk')

function Find-InSdk([string]$relative) {
    foreach ($sdk in $sdkCandidates) {
        $p = Join-Path $sdk $relative
        if (Test-Path $p) { return (Resolve-Path $p).Path }
    }
    return $null
}

$aapt2 = Find-InSdk 'build-tools\34.0.0\aapt2.exe'
$androidJar = Find-InSdk 'platforms\android-34\android.jar'
$buildTools = $null
if ($aapt2) { $buildTools = Split-Path -Parent $aapt2 }
$d8 = Find-Tool 'd8.bat' @((Join-Path $buildTools 'd8.bat'))
$zipalign = Find-Tool 'zipalign.exe' @((Join-Path $buildTools 'zipalign.exe'))
$apksigner = Find-Tool 'apksigner.bat' @((Join-Path $buildTools 'apksigner.bat'))
$xposedJar = Join-Path $root 'libs\xposed-api.jar'
foreach ($pair in @(@('aapt2', $aapt2), @('android.jar', $androidJar), @('d8.bat', $d8), @('zipalign.exe', $zipalign), @('apksigner.bat', $apksigner))) {
    if (-not $pair[1]) { throw "$($pair[0]) not found. Install Android SDK build-tools 34.0.0 and platform android-34, or set ANDROID_HOME." }
}
Write-Host "JDK:      $javac"
Write-Host "aapt2:    $aapt2"
Write-Host "platform: $androidJar"

if (Test-Path $build) { Get-ChildItem $build -Force | Remove-Item -Recurse -Force -ErrorAction SilentlyContinue }
New-Item -ItemType Directory -Force -Path $build | Out-Null

Push-Location $root
try {
    & $aapt2 compile --dir res -o (Join-Path $build 'res.zip')
    if ($LASTEXITCODE -ne 0) { throw 'aapt2 compile failed' }
    $assetsDir = Join-Path $root 'assets'
    $assetArgs = @()
    if (Test-Path $assetsDir) { $assetArgs = @('-A', $assetsDir) }
    & $aapt2 link -o (Join-Path $build 'base.apk') -I $androidJar --manifest AndroidManifest.xml (Join-Path $build 'res.zip') @assetArgs --java (Join-Path $build 'gen') --min-sdk-version 26 --target-sdk-version 34
    if ($LASTEXITCODE -ne 0) { throw 'aapt2 link failed' }

    $sources = New-Object System.Collections.Generic.List[string]
    Get-ChildItem src -Recurse -Filter *.java | ForEach-Object { $sources.Add($_.FullName) }
    Get-ChildItem (Join-Path $build 'gen') -Recurse -Filter *.java | ForEach-Object { $sources.Add($_.FullName) }
    $classesDir = Join-Path $build 'classes'
    New-Item -ItemType Directory -Force -Path $classesDir | Out-Null
    $argFile = Join-Path $build 'javac.args'
    ($sources | ForEach-Object { '"' + ($_ -replace '\\', '/') + '"' }) -join "`r`n" | Set-Content -Path $argFile -Encoding ASCII
    $compileCp = $androidJar
    if (Test-Path $xposedJar) { $compileCp = "$androidJar;$xposedJar" }
    & $javac -source 8 -target 8 -Xlint:-options -encoding UTF-8 -classpath $compileCp -d $classesDir "@$argFile"
    if ($LASTEXITCODE -ne 0) { throw 'javac failed' }

    $dexDir = Join-Path $build 'dex'
    New-Item -ItemType Directory -Force -Path $dexDir | Out-Null
    $classFiles = Get-ChildItem $classesDir -Recurse -Filter *.class | ForEach-Object { $_.FullName }
    & $d8 --release --lib $androidJar --min-api 26 --output $dexDir $classFiles
    if ($LASTEXITCODE -ne 0) { throw 'd8 failed' }

    # Add classes.dex into the base APK produced by aapt2.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $apkPath = Join-Path $build 'unaligned.apk'
    Copy-Item (Join-Path $build 'base.apk') $apkPath -Force
    $zip = [System.IO.Compression.ZipFile]::Open($apkPath, 'Update')
    try {
        $dex = Join-Path $dexDir 'classes.dex'
        [System.IO.Compression.ZipFileExtensions]::CreateEntryFromFile($zip, $dex, 'classes.dex', [System.IO.Compression.CompressionLevel]::Optimal) | Out-Null
    } finally { $zip.Dispose() }

    $aligned = Join-Path $build 'aligned.apk'
    & $zipalign -f -p 4 $apkPath $aligned
    if ($LASTEXITCODE -ne 0) { throw 'zipalign failed' }

    $keystore = Join-Path $root 'keystore\relocsuite.jks'
    if (-not (Test-Path $keystore)) {
        New-Item -ItemType Directory -Force -Path (Split-Path $keystore) | Out-Null
        $keytool = Join-Path (Split-Path -Parent $javac) 'keytool.exe'
        & $keytool -genkeypair -v -keystore $keystore -storepass android -keypass android -alias relocsuite -keyalg RSA -keysize 2048 -validity 10000 -dname "CN=Reloc Suite, OU=Testing, O=RelocSuite, L=Local, S=Local, C=CN"
        if ($LASTEXITCODE -ne 0) { throw 'keytool failed' }
    }

    $outApk = Join-Path $root 'dist\RelocSuite.apk'
    New-Item -ItemType Directory -Force -Path (Split-Path $outApk) | Out-Null
    & $apksigner sign --ks $keystore --ks-pass pass:android --key-pass pass:android --ks-key-alias relocsuite --out $outApk $aligned
    if ($LASTEXITCODE -ne 0) { throw 'apksigner failed' }
    & $apksigner verify --verbose $outApk
    if ($LASTEXITCODE -ne 0) { throw 'apksigner verify failed' }

    $hash = (Get-FileHash $outApk -Algorithm SHA256).Hash.ToLower()
    Set-Content -Path (Join-Path $root 'dist\RelocSuite.apk.sha256') -Value "$hash  RelocSuite.apk" -Encoding ASCII
    Write-Host "Built: $outApk"
    Write-Host "SHA256: $hash"
} finally {
    Pop-Location
}
