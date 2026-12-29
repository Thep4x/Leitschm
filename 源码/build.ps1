param([switch]$Check,[switch]$CheckSend)
$ErrorActionPreference='Stop'
Set-Location -LiteralPath $PSScriptRoot
$csc=Join-Path $env:windir 'Microsoft.NET\Framework64\v4.0.30319\csc.exe'
if(!(Test-Path -LiteralPath $csc)){$csc=Join-Path $env:windir 'Microsoft.NET\Framework\v4.0.30319\csc.exe'}
Add-Type -AssemblyName System.Drawing
$art=@(
'...kkkkkkkkkkk..',
'...kwwwwwwwwwkk.',
'...kwbbbbbbbwkk.',
'.kkkkkkkkkkkkkk.',
'.kwwwwwwwwwwkkk.',
'.kwbbbbbbbbwkkk.',
'.kwwwwwwwwwwkkk.',
'.kwkkkkkkwwwkkk.',
'.kwwwwwwwwwwkkk.',
'.kwkkkkwwwbbkkk.',
'.kwwwwwwwwbbkkk.',
'.kwkkwwbbbbbbbb.',
'.kwwwwwbbccccbb.',
'.kkkkkkbbbbbbbk.',
'.........bb.....',
'................')
$colors=@{k='Black';b='Navy';w='White';c='Cyan'}
$bmp=New-Object System.Drawing.Bitmap 16,16
for($y=0;$y -lt 16;$y++){for($x=0;$x -lt 16;$x++){
    $v=[string]$art[$y][$x]
    if($v -ne '.'){$bmp.SetPixel($x,$y,[Drawing.Color]::FromName($colors[$v]))}
}}
$icon=[Drawing.Icon]::FromHandle($bmp.GetHicon())
$ico=Join-Path $PSScriptRoot 'Leitschm.ico'
$fh=[IO.File]::Create($ico)
try{$icon.Save($fh)}finally{$fh.Dispose();$icon.Dispose();$bmp.Dispose()}
$seeds=(Get-ChildItem -Filter '*.txt' -File | Select-Object -First 1).FullName
$packed=Join-Path $PSScriptRoot 'phrases.bin'
$clean=((Get-Content -LiteralPath $seeds -Encoding UTF8) | ForEach-Object {$_.Trim()} | Where-Object {$_ -ne '' -and $_[0] -ne '#'}) -join "`n"
$raw=[Text.Encoding]::UTF8.GetBytes($clean)
$fs=[IO.File]::Create($packed)
try{
    $ds=New-Object IO.Compression.DeflateStream($fs,[IO.Compression.CompressionLevel]::Optimal)
    try{$ds.Write($raw,0,$raw.Length)}finally{$ds.Dispose()}
}finally{$fs.Dispose()}
$options=@('/out:..\Leitschm.exe')
if($Check -or $CheckSend){
    New-Item -ItemType Directory -Path ..\check -Force | Out-Null
    $options=@('/define:CHECK','/out:..\check\test.exe')
}
$icons=Join-Path $PSScriptRoot 'icons.bin'
try{
    # Match ActionIcons.Load: polygon count, then ARGB, point count and integer x/y pairs.
    $writer=New-Object IO.BinaryWriter([IO.File]::Create($icons))
    try{
        foreach($name in 'copy','edit','save','clear','send','new'){
            [xml]$source=Get-Content -LiteralPath "icons\$name.svg" -Raw
            $shapes=@($source.svg.polygon)
            $writer.Write([byte]$shapes.Count)
            foreach($shape in $shapes){
                $writer.Write([Drawing.ColorTranslator]::FromHtml($shape.fill).ToArgb())
                $xy=[byte[]]($shape.points.Trim() -split '[,\s]+')
                $writer.Write([byte]($xy.Length/2))
                $writer.Write($xy)
            }
        }
    }finally{$writer.Dispose()}
    $options+="/resource:$icons,icons"
    & $csc /nologo /target:winexe /platform:anycpu /optimize+ /codepage:65001 /win32manifest:app.manifest /win32icon:Leitschm.ico @options /r:System.Windows.Forms.dll /r:System.Drawing.dll /r:System.Runtime.Serialization.dll "/resource:$packed,phrases" *.cs
    if($LASTEXITCODE -ne 0){throw "Build failed"}
}finally{Remove-Item -LiteralPath $packed,$icons,$ico -Force -ErrorAction SilentlyContinue}
if($Check){
    $p=Start-Process -FilePath '..\check\test.exe' -WorkingDirectory '..\check' -ArgumentList '--test','.' -WindowStyle Hidden -Wait -PassThru
    Get-Content -LiteralPath ..\check\result.txt -Encoding UTF8
    if($p.ExitCode -ne 0){throw 'Tests failed'}
}
if($CheckSend){
    $p=Start-Process -FilePath '..\check\test.exe' -WorkingDirectory '..\check' -ArgumentList '--test-send','.' -PassThru
    if(-not $p.WaitForExit(30000)){
        Stop-Process -Id $p.Id -Force -ErrorAction SilentlyContinue
        throw 'Send E2E tests timed out'
    }
    Get-Content -LiteralPath ..\check\send-result.txt -Encoding UTF8
    if($p.ExitCode -ne 0){throw 'Send E2E tests failed'}
}
if(-not $Check -and -not $CheckSend){Get-Item ..\Leitschm.exe | Select-Object Name,Length}
