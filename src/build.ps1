$ErrorActionPreference = "Stop"
Set-Location -LiteralPath (Split-Path $PSScriptRoot)
$net = "$env:windir\Microsoft.NET\Framework64\v4.0.30319"
$csc = "$net\csc.exe"
# Fetch the pinned Windows binary on a clean checkout, without requiring Python.
$ffmpeg = Join-Path (Split-Path $PSScriptRoot) 'tools\ffmpeg.exe'
$expected = '2CE797A0F88D7F067180338FB227F7B1928EA727BD9A4D7A1D022F7C52AF71A3'
if (!(Test-Path -LiteralPath $ffmpeg)) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    [Net.ServicePointManager]::SecurityProtocol = [Net.SecurityProtocolType]::Tls12
    $wheel = [IO.Path]::GetTempFileName()
    $candidate = [IO.Path]::GetTempFileName()
    try {
        $url = 'https://files.pythonhosted.org/packages/2c/c6/fa760e12a2483469e2bf5058c5faff664acf66cadb4df2ad6205b016a73d/imageio_ffmpeg-0.6.0-py3-none-win_amd64.whl'
        Invoke-WebRequest -Uri $url -OutFile $wheel -UseBasicParsing
        if ((Get-FileHash -LiteralPath $wheel).Hash -ne '02fa47c83703c37df6bfe4896aab339013f62bf02c5ebf2dce6da56af04ffc0a') {
            throw 'The downloaded imageio-ffmpeg package failed verification.'
        }
        $zip = [IO.Compression.ZipFile]::OpenRead($wheel)
        try {
            $entry = $zip.GetEntry('imageio_ffmpeg/binaries/ffmpeg-win-x86_64-v7.1.exe')
            [IO.Compression.ZipFileExtensions]::ExtractToFile($entry,$candidate,$true)
        } finally { $zip.Dispose() }
        if ((Get-FileHash -LiteralPath $candidate).Hash -ne $expected) {throw 'Unexpected FFmpeg binary.'}
        [IO.File]::Copy($candidate,$ffmpeg,$false)
    } finally { Remove-Item -LiteralPath $wheel,$candidate }
}
if ((Get-FileHash -LiteralPath $ffmpeg).Hash -ne $expected) {throw 'Unexpected tools\ffmpeg.exe. Check its version.'}
$options = @('/nologo','/codepage:65001','/optimize+',"/lib:$net\WPF",'/r:WindowsBase.dll,PresentationCore.dll,PresentationFramework.dll,System.Xaml.dll,System.Web.Extensions.dll')
& $csc @options /out:src\render.exe src\Render.cs
if ($LASTEXITCODE) {throw 'Render build failed'}
& .\src\render.exe
if ($LASTEXITCODE) {throw 'XAML check failed'}
$packed = 'src\ffmpeg.exe.gz'
try {
    $inputFile = [IO.File]::OpenRead($ffmpeg)
    try {
        $outputFile = [IO.File]::Create((Join-Path $PSScriptRoot 'ffmpeg.exe.gz'))
        try {
            $gzip = [IO.Compression.GZipStream]::new($outputFile,[IO.Compression.CompressionLevel]::Optimal)
            try { $inputFile.CopyTo($gzip) } finally { $gzip.Dispose() }
        } finally { $outputFile.Dispose() }
    } finally { $inputFile.Dispose() }
    $resources = @('/resource:src\Main.xaml,Main.xaml',"/resource:$packed,ffmpeg.exe.gz",
        '/resource:tools\COPYING.GPLv3.txt,COPYING.GPLv3.txt',
        '/resource:tools\imageio-ffmpeg-LICENSE.txt,imageio-ffmpeg-LICENSE.txt',
        '/resource:使用说明.txt,Readme.txt')
    & $csc @options @resources /target:winexe /platform:x64 /win32icon:src\app.ico '/out:X媒体下载器.exe' src\Saver.cs src\App.cs src\Picker.cs
    if ($LASTEXITCODE) {throw 'Application build failed'}
} finally {
    if (Test-Path -LiteralPath $packed) {Remove-Item -LiteralPath $packed}
}
& $csc @options /out:test.exe src\Saver.cs src\Tests.cs
if ($LASTEXITCODE) {throw 'Test build failed'}
& .\test.exe
if ($LASTEXITCODE) {throw 'Test failed'}
Remove-Item -LiteralPath .\test.exe,.\src\render.exe
