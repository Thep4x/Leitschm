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
# Pack 16x16 4-bit indexed BMP icon + manifest into one minimal Win32 .res file (omits empty RT_VERSION).
$pal=@{'.'=0;'k'=1;'b'=2;'w'=3;'c'=4}
$iconMs=New-Object IO.MemoryStream
$iw=New-Object IO.BinaryWriter($iconMs)
$iw.Write([uint32]40);$iw.Write([int32]16);$iw.Write([int32]32);$iw.Write([uint16]1);$iw.Write([uint16]4)
$iw.Write([uint32]0);$iw.Write([uint32]192);$iw.Write([uint32]0);$iw.Write([uint32]0);$iw.Write([uint32]5);$iw.Write([uint32]5)
$rgb=@(@(0,0,0),@(0,0,0),@(128,0,0),@(255,255,255),@(255,255,0)) # BGRA entries for .,k,b,w,c
for($i=0;$i -lt 5;$i++){$iw.Write([byte]$rgb[$i][0]);$iw.Write([byte]$rgb[$i][1]);$iw.Write([byte]$rgb[$i][2]);$iw.Write([byte]0)}
for($y=15;$y -ge 0;$y--){
    $row=$art[$y]
    for($x=0;$x -lt 16;$x+=2){$iw.Write([byte](($pal[[string]$row[$x]] -shl 4) -bor $pal[[string]$row[$x+1]]))}
}
for($y=15;$y -ge 0;$y--){
    $row=$art[$y];[byte]$m0=0;[byte]$m1=0
    for($x=0;$x -lt 8;$x++){if($row[$x] -eq '.'){$m0=$m0 -bor (0x80 -shr $x)}}
    for($x=0;$x -lt 8;$x++){if($row[$x+8] -eq '.'){$m1=$m1 -bor (0x80 -shr $x)}}
    $iw.Write($m0);$iw.Write($m1);$iw.Write([uint16]0)
}
$iw.Flush();$iconBytes=$iconMs.ToArray();$iw.Dispose()

$grpMs=New-Object IO.MemoryStream
$gw=New-Object IO.BinaryWriter($grpMs)
$gw.Write([uint16]0);$gw.Write([uint16]1);$gw.Write([uint16]1)
$gw.Write([byte]16);$gw.Write([byte]16);$gw.Write([byte]5);$gw.Write([byte]0)
$gw.Write([uint16]1);$gw.Write([uint16]4);$gw.Write([uint32]$iconBytes.Length);$gw.Write([uint16]1)
$gw.Flush();$grpBytes=$grpMs.ToArray();$gw.Dispose()

$manifestBytes=[IO.File]::ReadAllBytes((Join-Path $PSScriptRoot 'app.manifest'))
$res=Join-Path $PSScriptRoot 'Leitschm.res'
$packed=Join-Path $PSScriptRoot 'phrases.bin'
$packedEn=Join-Path $PSScriptRoot 'phrases-en.bin'
$packedLang=Join-Path $PSScriptRoot 'en.bin'
$icons=Join-Path $PSScriptRoot 'icons.bin'
$options=@('/out:..\Leitschm.exe')
if($Check -or $CheckSend){
    New-Item -ItemType Directory -Path ..\check -Force | Out-Null
    $options=@('/define:CHECK','/out:..\check\test.exe')
}
try{
    $rw=New-Object IO.BinaryWriter([IO.File]::Create($res))
    try{
        # 32-byte Win32 .res header
        $rw.Write([uint32]0);$rw.Write([uint32]32);$rw.Write([uint16]0xFFFF);$rw.Write([uint16]0);$rw.Write([uint16]0xFFFF);$rw.Write([uint16]0)
        $rw.Write([uint32]0);$rw.Write([uint16]0);$rw.Write([uint16]0);$rw.Write([uint32]0);$rw.Write([uint32]0)
        foreach($entry in @(@(3,1,$iconBytes),@(14,32512,$grpBytes),@(24,1,$manifestBytes))){
            [byte[]]$data=$entry[2]
            $rw.Write([uint32]$data.Length);$rw.Write([uint32]32)
            $rw.Write([uint16]0xFFFF);$rw.Write([uint16]$entry[0])
            $rw.Write([uint16]0xFFFF);$rw.Write([uint16]$entry[1])
            $rw.Write([uint32]0);$rw.Write([uint16]0x1030);$rw.Write([uint16]0);$rw.Write([uint32]0);$rw.Write([uint32]0)
            $rw.Write($data)
            $pad=(4-($data.Length % 4)) % 4
            for($p=0;$p -lt $pad;$p++){$rw.Write([byte]0)}
        }
    }finally{$rw.Dispose()}

    $seeds=Join-Path $PSScriptRoot 'phrases-zh.txt'
    if(!(Test-Path -LiteralPath $seeds -PathType Leaf)){throw "Missing seed file: $seeds"}
    $clean=((Get-Content -LiteralPath $seeds -Encoding UTF8) | ForEach-Object {$_.Trim()} | Where-Object {$_ -ne '' -and $_[0] -ne '#'}) -join "`n"
    [IO.File]::WriteAllBytes($packed,[Text.Encoding]::UTF8.GetBytes($clean))

    $seedsEn=Join-Path $PSScriptRoot 'phrases-en.txt'
    if(!(Test-Path -LiteralPath $seedsEn -PathType Leaf)){throw "Missing seed file: $seedsEn"}
    $cleanEn=((Get-Content -LiteralPath $seedsEn -Encoding UTF8) | ForEach-Object {$_.Trim()} | Where-Object {$_ -ne '' -and $_[0] -ne '#'}) -join "`n"
    [IO.File]::WriteAllBytes($packedEn,[Text.Encoding]::UTF8.GetBytes($cleanEn))

    # Pack en.txt into hash->UTF-8 table and verify zero collisions or missing/unused keys.
    $langFile=Join-Path $PSScriptRoot 'en.txt'
    if(!(Test-Path -LiteralPath $langFile -PathType Leaf)){throw "Missing language file: $langFile"}
    $langMap=New-Object 'Collections.Generic.Dictionary[uint32,string]'
    $langKeys=New-Object 'Collections.Generic.Dictionary[string,uint32]'
    foreach($raw in (Get-Content -LiteralPath $langFile -Encoding UTF8)){
        $line=$raw.TrimEnd("`r","`n")
        $trimmed=$line.Trim()
        if($trimmed -eq '' -or $trimmed[0] -eq '#'){continue}
        $eq=$line.IndexOf('=')
        if($eq -le 0){throw "Invalid en.txt entry: $line"}
        $k=$line.Substring(0,$eq).Replace('\n',"`r`n")
        $v=$line.Substring($eq+1).Replace('\n',"`r`n")
        if($langKeys.ContainsKey($k)){throw "Duplicate en.txt key: $k"}
        [uint32]$h=2166136261
        for($ci=0;$ci -lt $k.Length;$ci++){$h=[uint32]((([uint64]($h -bxor [uint32][char]$k[$ci])) * [uint64]16777619) % [uint64]4294967296)}
        if($langMap.ContainsKey($h)){throw "Hash collision in en.txt for key: $k"}
        $langMap[$h]=$v
        $langKeys[$k]=$h
    }
    $usedKeys=New-Object 'Collections.Generic.HashSet[string]'
    $usedKeys.Add("$([char]0x7EC4)$([char]0x5408)") | Out-Null
    foreach($cs in (Get-ChildItem -LiteralPath $PSScriptRoot -Filter '*.cs' | Where-Object {$_.Name -ne 'Test.cs' -and $_.Name -ne 'Lang.cs'})){
        $src=Get-Content -LiteralPath $cs.FullName -Raw -Encoding UTF8
        foreach($m in [regex]::Matches($src,'T\.(?:S|F)\("((?:[^"\\]|\\.)*)"|T\.N\([^,"]+,"((?:[^"\\]|\\.)*)"')){
            $lit=if($m.Groups[1].Success){$m.Groups[1].Value}else{$m.Groups[2].Value}
            $unesc=$lit.Replace('\r',"`r").Replace('\n',"`n").Replace('\"','"').Replace('\\','\')
            if(-not $langKeys.ContainsKey($unesc)){throw "Missing en.txt key in $($cs.Name): $unesc"}
            $usedKeys.Add($unesc) | Out-Null
        }
        foreach($m in [regex]::Matches($src,'(?:TabsZh|JoinZh)=\{"([^}]+)"\}')){
            foreach($item in ($m.Groups[1].Value -split '","')){
                if(-not $langKeys.ContainsKey($item)){throw "Missing en.txt key in $($cs.Name): $item"}
                $usedKeys.Add($item) | Out-Null
            }
        }
    }
    foreach($k in $langKeys.Keys){
        if(-not $usedKeys.Contains($k)){throw "Unused en.txt key: $k"}
    }
    $lw=New-Object IO.BinaryWriter([IO.File]::Create($packedLang),[Text.Encoding]::UTF8)
    try{
        $lw.Write([uint16]$langMap.Count)
        foreach($kv in $langMap.GetEnumerator()){$lw.Write($kv.Key);$lw.Write($kv.Value)}
    }finally{$lw.Dispose()}

    # Match ActionIcons: palette count + ARGB palette, then per icon: polygon count, color index, point count, x/y bytes.
    $iconNames=@('copy','edit','save','clear','send','new')
    $palette=New-Object 'Collections.Generic.List[int]'
    $paletteIdx=@{}
    $parsed=@()
    foreach($name in $iconNames){
        [xml]$source=Get-Content -LiteralPath "icons\$name.svg" -Raw
        $shapes=@($source.svg.polygon)
        $list=@()
        foreach($shape in $shapes){
            $argb=[Drawing.ColorTranslator]::FromHtml($shape.fill).ToArgb()
            if(-not $paletteIdx.ContainsKey($argb)){
                $paletteIdx[$argb]=$palette.Count
                $palette.Add($argb)
            }
            $xy=[byte[]]($shape.points.Trim() -split '[,\s]+')
            $list+=,@([byte]$paletteIdx[$argb],$xy)
        }
        $parsed+=,$list
    }
    $writer=New-Object IO.BinaryWriter([IO.File]::Create($icons))
    try{
        $writer.Write([byte]$palette.Count)
        foreach($c in $palette){$writer.Write([int]$c)}
        foreach($list in $parsed){
            $writer.Write([byte]$list.Count)
            foreach($poly in $list){
                $writer.Write([byte]$poly[0])
                [byte[]]$xy=$poly[1]
                $writer.Write([byte]($xy.Length/2))
                $writer.Write($xy)
            }
        }
    }finally{$writer.Dispose()}
    $options+="/resource:$icons,icons"
    & $csc /nologo /target:winexe /platform:anycpu32bitpreferred /optimize+ /codepage:65001 "/win32res:$res" @options /r:System.Windows.Forms.dll /r:System.Drawing.dll "/resource:$packed,phrases" "/resource:$packedEn,phrases_en" "/resource:$packedLang,en" *.cs
    if($LASTEXITCODE -ne 0){throw "Build failed"}
}finally{Remove-Item -LiteralPath $packed,$packedEn,$packedLang,$icons,$res -Force -ErrorAction SilentlyContinue}
if($Check){
    $p=Start-Process -FilePath '..\check\test.exe' -WorkingDirectory '..\check' -ArgumentList '--test','.' -WindowStyle Hidden -Wait -PassThru
    Get-Content -LiteralPath ..\check\result.txt -Encoding UTF8 | ForEach-Object {
        if($_ -like "WARN:*"){Write-Warning $_}else{Write-Output $_}
    }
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
