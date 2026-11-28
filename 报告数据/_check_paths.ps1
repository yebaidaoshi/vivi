# 检查改名后的资产路径引用是否失效
$A = 'D:\HE\unity\Git\GITUHUB\vivi\Assets'
$root = Split-Path $A -Parent

Write-Host '=== 1. 代码里写死的 Assets/ 路径是否还存在 ==='
$bad = @()
Get-ChildItem $A -Recurse -Filter *.cs -File | ForEach-Object {
    $f = $_
    $txt = Get-Content $f.FullName -Raw -Encoding UTF8
    [regex]::Matches($txt, '"Assets/([^"]+)"') | ForEach-Object {
        $rel = $_.Groups[1].Value
        $full = Join-Path $root ('Assets\' + ($rel -replace '/', '\'))
        if (-not (Test-Path $full)) { $bad += [pscustomobject]@{ File = $f.Name; Path = $rel } }
    }
}
"失效引用: " + $bad.Count
$bad | Select-Object -First 20 | ForEach-Object { "  {0}: Assets/{1}" -f $_.File, $_.Path }

Write-Host ''
Write-Host '=== 2. LoadScene 调用 ==='
Get-ChildItem $A -Recurse -Filter *.cs -File | Select-String -Pattern 'LoadScene\s*\(|SceneManager\.' | Select-Object -First 10 | ForEach-Object { "  {0}: {1}" -f $_.Filename, $_.Line.Trim() }

Write-Host ''
Write-Host '=== 3. 关键特殊目录 ==='
foreach ($p in 'Resources\UI\ViviFace', 'Resources\Live2D', 'Resources\Fonts', 'Resources\Story', 'Resources\EnemyFsm', 'StreamingAssets') {
    $full = Join-Path $A $p
    "  {0,-32} {1}" -f $p, (Test-Path $full)
}

Write-Host ''
Write-Host '=== 4. meta 完整性 ==='
$orphanMeta = 0; $noMeta = 0
$files = Get-ChildItem $A -Recurse -File
foreach ($f in $files) {
    if ($f.Extension -eq '.meta') {
        $t = $f.FullName -replace '\.meta$', ''
        if (-not (Test-Path $t)) { $orphanMeta++ }
    }
    elseif (-not (Test-Path ($f.FullName + '.meta'))) { $noMeta++ }
}
"  孤立 meta: $orphanMeta    缺 meta: $noMeta"

Write-Host ''
Write-Host '=== 5. 程序集定义 / Plugins DLL ==='
(Get-ChildItem $A -Recurse -Filter *.asmdef -File | Select-Object -First 5 -ExpandProperty FullName) | ForEach-Object { "  $_" }
"  dll 数量: " + (Get-ChildItem $A -Recurse -Filter *.dll -File | Measure-Object).Count
