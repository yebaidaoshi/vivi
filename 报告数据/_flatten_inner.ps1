# 把双层同名目录（Scenes\Scenes、Scripts\Scripts、Art\Art、Audio\Audio）的内容提到外层
$ErrorActionPreference = 'Stop'
$A = 'D:\HE\unity\Git\GITUHUB\vivi\Assets'

function Merge-Inner($outerPath, $innerPath) {
    foreach ($item in Get-ChildItem $innerPath -Force) {
        if ($item.Extension -eq '.meta') { continue }
        $dst = Join-Path $outerPath $item.Name
        if (Test-Path $dst) {
            # 同名：目录就合并内容，文件就跳过
            if ((Test-Path $dst -PathType Container) -and (Test-Path $item.FullName -PathType Container)) {
                Merge-Inner $dst $item.FullName
            } else {
                "  CONFLICT skip: $($item.Name)"
            }
        } else {
            Move-Item $item.FullName $dst
            $m = "$($item.FullName).meta"
            if (Test-Path $m) { Move-Item $m "$dst.meta" -Force }
        }
    }
}

$pairs = @(
    @{ Outer = 'Scenes'; Inner = 'Scenes' },
    @{ Outer = 'Scripts'; Inner = 'Scripts' },
    @{ Outer = 'Art'; Inner = 'Art' },
    @{ Outer = 'Audio'; Inner = 'Audio' }
)

foreach ($p in $pairs) {
    $outer = Join-Path $A $p.Outer
    $inner = Join-Path $outer $p.Inner
    if (-not (Test-Path $inner)) { "SKIP $($p.Outer)（没有内层）"; continue }
    "MERGE $($p.Outer)\$($p.Inner) -> $($p.Outer)\"
    Merge-Inner $outer $inner
    $left = Get-ChildItem $inner -Force -ErrorAction SilentlyContinue
    if (-not $left -or $left.Count -eq 0) {
        Remove-Item $inner -Recurse -Force
        Remove-Item "$inner.meta" -Force -ErrorAction SilentlyContinue
        "  inner removed"
    } else {
        "  内层还剩 $($left.Count) 项"
    }
}

# 代码里去掉多出来的一层
$repl = @{
    '"Assets/Scenes/Scenes/'  = '"Assets/Scenes/'
    '"Assets/Scripts/Scripts/'= '"Assets/Scripts/'
    '"Assets/Art/Art/'        = '"Assets/Art/'
    '"Assets/Audio/Audio/'    = '"Assets/Audio/'
}
$changed = 0
Get-ChildItem $A -Recurse -Filter *.cs -File | ForEach-Object {
    $txt = Get-Content $_.FullName -Raw -Encoding UTF8
    $new = $txt
    foreach ($k in $repl.Keys) { $new = $new.Replace($k, $repl[$k]) }
    if ($new -ne $txt) { Set-Content $_.FullName $new -Encoding UTF8 -NoNewline; $changed++ }
}
"patched scripts: $changed"
