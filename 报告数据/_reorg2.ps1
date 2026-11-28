# 最终结构：00_Scenes / 01_Scripts / 02_Art / 03_Audio / 99_Backup 分组；Data 与 Plugins 的内容留在 Assets 根
$ErrorActionPreference = 'Stop'
$A = 'D:\HE\unity\Git\GITUHUB\vivi\Assets'

$map = [ordered]@{
    'Scenes'              = '00_Scenes\Scenes'
    'Scripts'             = '01_Scripts\Scripts'
    'Editor'              = '01_Scripts\Editor'
    'Art'                 = '02_Art\Art'
    'Texture2D'           = '02_Art\Texture2D'
    'GameObject'          = '02_Art\GameObject'
    'Material'            = '02_Art\Material'
    'Materials'           = '02_Art\Materials'
    'Mesh'                = '02_Art\Mesh'
    'Font'                = '02_Art\Font'
    'Shader'              = '02_Art\Shader'
    'Shaders'             = '02_Art\Shaders'
    'VFX'                 = '02_Art\VFX'
    'Timelines'           = '02_Art\Timelines'
    'Prefabs'             = '02_Art\Prefabs'
    'Animations'          = '02_Art\Animations'
    'AnimatorController'  = '02_Art\AnimatorController'
    'character'           = '02_Art\character'
    'PhysicsMaterial'     = '02_Art\PhysicsMaterial'
    'Audio'               = '03_Audio\Audio'
    '_Restored'           = '99_Backup\_Restored'
    '_OriginalEnemy'      = '99_Backup\_OriginalEnemy'
    'deprecated'          = '99_Backup\deprecated'
}

# ---------- 1. 移动目录 ----------
foreach ($old in $map.Keys) {
    $src = Join-Path $A $old
    if (-not (Test-Path $src)) { continue }
    $rel = $map[$old]
    $cat = Join-Path $A (Split-Path $rel -Parent)
    if (-not (Test-Path $cat)) { New-Item -ItemType Directory -Path $cat | Out-Null }
    $dst = Join-Path $A $rel
    if (Test-Path $dst) { "SKIP $old"; continue }
    Move-Item $src $dst
    $smeta = "$src.meta"
    if (Test-Path $smeta) { Move-Item $smeta "$dst.meta" -Force }
    "MOVE $old -> $rel"
}

# ---------- 2. 修脚本里的 Assets/ 路径 ----------
$prefixes = '00_Scenes|01_Scripts|02_Art|03_Audio|04_Data|05_Plugins|99_Backup'
$cs = Get-ChildItem $A -Recurse -Filter *.cs -File
$changed = 0
foreach ($f in $cs) {
    $txt = Get-Content $f.FullName -Raw -Encoding UTF8
    if ($txt -notmatch 'Assets/') { continue }
    $orig = $txt

    # 先用占位符把旧前缀去掉
    $txt = [regex]::Replace($txt, '"Assets/(?:' + $prefixes + ')/', '"Assets/')

    # 再按最终结构加前缀
    foreach ($old in $map.Keys) {
        $rel = $map[$old] -replace '\\', '/'
        if ($rel -eq $old) { continue }
        $txt = $txt.Replace('"Assets/' + $old + '/', '"Assets/' + $rel + '/')
    }

    if ($txt -ne $orig) {
        Set-Content $f.FullName $txt -Encoding UTF8 -NoNewline
        $changed++
    }
}
"patched scripts: $changed"

# ---------- 3. 清理空分类目录 ----------
foreach ($c in Get-ChildItem $A -Directory) {
    if ($c.Name -notmatch '^\d\d_' -and $c.Name -ne '99_Backup') { continue }
    $kids = Get-ChildItem $c.FullName -Directory
    if ($kids.Count -eq 0) { Remove-Item $c.FullName -Recurse -Force; Remove-Item "$($c.FullName).meta" -Force -ErrorAction SilentlyContinue; "REMOVED empty $($c.Name)" }
}
"Assets MB: " + [math]::Round(((Get-ChildItem $A -Recurse -File | Measure-Object Length -Sum).Sum/1MB),0)
