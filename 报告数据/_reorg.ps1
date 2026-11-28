# 资产整理：删除不用的 Live2D 模型 + 顶层目录分类 + 修正硬编码路径
$ErrorActionPreference = 'Stop'
$A = 'D:\HE\unity\Git\GITUHUB\vivi\Assets'
$L2D = Join-Path $A 'Live2D\Cubism\Live2D'
$log = New-Object System.Collections.Generic.List[string]

# ---------- 1. 删除不用的 Live2D 模型（保留 vivi）----------
$kill = @('Alps_Retake','CocoH','RoroH','Vivi_Chimera','Vivi_Slumleader','Invi_Tentacle',
          'alps_1','Alps_Sister','Invi_0','Roro_3','WitchLeader',
          'MonoBehaviour','MonoBehaviour_0','MonoBehaviour_2')
foreach ($n in $kill) {
    $p = Join-Path $L2D $n
    if (Test-Path $p) {
        $full = (Resolve-Path $p).Path
        if ($full -like "$L2D\*") {
            $mb = [math]::Round(((Get-ChildItem $full -Recurse -File | Measure-Object Length -Sum).Sum/1MB),0)
            Remove-Item $full -Recurse -Force
            $log.Add("DEL  $n  ${mb}MB")
        }
    }
}
$samp = Join-Path $A 'Live2D\Cubism\Samples'
if (Test-Path $samp) {
    $full = (Resolve-Path $samp).Path
    if ($full -eq $samp) { Remove-Item $full -Recurse -Force; $log.Add('DEL  Cubism/Samples') }
}
# 残留 meta
Get-ChildItem $L2D -File -Filter '*.meta' -ErrorAction SilentlyContinue | ForEach-Object {
    $base = $_.FullName -replace '\.meta$',''
    if (-not (Test-Path $base)) { Remove-Item $_.FullName -Force }
}

# ---------- 2. 顶层目录分类 ----------
$map = [ordered]@{
    'Scenes'                                     = '00_Scenes'
    'Scripts'                                    = '01_Scripts'
    'Editor'                                     = '01_Scripts'
    'Art'                                        = '02_Art'
    'Texture2D'                                  = '02_Art'
    'GameObject'                                 = '02_Art'
    'Material'                                   = '02_Art'
    'Materials'                                  = '02_Art'
    'Mesh'                                       = '02_Art'
    'Font'                                       = '02_Art'
    'Shader'                                     = '02_Art'
    'Shaders'                                    = '02_Art'
    'VFX'                                        = '02_Art'
    'Timelines'                                  = '02_Art'
    'Prefabs'                                    = '02_Art'
    'Animations'                                 = '02_Art'
    'AnimatorController'                         = '02_Art'
    'character'                                  = '02_Art'
    'PhysicsMaterial'                            = '02_Art'
    'Audio'                                      = '03_Audio'
    'TextAsset'                                  = '04_Data'
    'Resources'                                  = '04_Data'
    'Settings'                                   = '04_Data'
    'MonoBehaviour'                              = '04_Data'
    'Inputs 位置在Settings'                       = '04_Data'
    'Plugins'                                    = '05_Plugins'
    'Live2D'                                     = '05_Plugins'
    'TextMesh Pro'                               = '05_Plugins'
    'Spine Examples'                             = '05_Plugins'
    'com.esotericsoftware.spine.timeline-4.1-2023-09-13' = '05_Plugins'
    'Ludiq'                                      = '05_Plugins'
    'Mirza Beig'                                 = '05_Plugins'
    '_Restored'                                  = '99_Backup'
    '_OriginalEnemy'                             = '99_Backup'
    'deprecated'                                 = '99_Backup'
}
foreach ($old in $map.Keys) {
    $src = Join-Path $A $old
    if (-not (Test-Path $src)) { continue }
    $cat = Join-Path $A $map[$old]
    if (-not (Test-Path $cat)) { New-Item -ItemType Directory -Path $cat | Out-Null }
    $dst = Join-Path $cat $old
    if (Test-Path $dst) { $log.Add("SKIP $old (已存在)"); continue }
    Move-Item $src $dst
    $log.Add("MOVE $old -> $($map[$old])\$old")
}

# ---------- 3. 修正脚本里写死的 "Assets/<旧目录>/..." ----------
$csFiles = Get-ChildItem $A -Recurse -Filter *.cs -File
$patched = @{}
foreach ($f in $csFiles) {
    $txt = Get-Content $f.FullName -Raw -Encoding UTF8
    $new = $txt
    foreach ($old in $map.Keys) {
        $rel = $map[$old] + '/' + $old
        $new = $new -replace ([regex]::Escape('"Assets/' + $old + '/')), ('"Assets/' + $rel + '/')
    }
    if ($new -ne $txt) {
        Set-Content $f.FullName $new -Encoding UTF8 -NoNewline
        $patched[$f.Name] = 1
    }
}

$log.Add('PATCHED scripts: ' + ($patched.Keys -join ', '))
$log | Set-Content 'D:\HE\unity\Git\GITUHUB\vivi\报告数据\资产整理日志.txt' -Encoding UTF8
$log | ForEach-Object { $_ }
$total = [math]::Round(((Get-ChildItem $A -Recurse -File | Measure-Object Length -Sum).Sum/1MB),0)
"Assets 现在: $total MB"
