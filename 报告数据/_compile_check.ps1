param(
    [Parameter(Mandatory = $true)][string]$Source,
    [string]$OutDir = (Join-Path $env:TEMP '_vivi_ccheck')
)
$csc = 'C:\Program Files\dotnet\sdk\10.0.402\Roslyn\bincore\csc.dll'
$unity = 'D:\HE\unity\unity2022.3.62f3\Data'
$proj = 'D:\HE\unity\Git\GITUHUB\vivi'

if (-not (Test-Path -LiteralPath $OutDir)) { New-Item -ItemType Directory -Path $OutDir | Out-Null }
$outDll = Join-Path $OutDir ('_' + [System.IO.Path]::GetFileNameWithoutExtension($Source) + '.dll')

$refs = New-Object System.Collections.Generic.List[string]
Get-ChildItem -LiteralPath "$unity\Managed\UnityEngine" -Filter '*.dll' | ForEach-Object { $refs.Add($_.FullName) }
Get-ChildItem -LiteralPath "$proj\Library\ScriptAssemblies" -Filter '*.dll' |
    Where-Object { $_.Name -notlike 'Assembly-CSharp*' } | ForEach-Object { $refs.Add($_.FullName) }
foreach ($n in 'mscorlib', 'System', 'System.Core') {
    $p = "$unity\NetStandard\compat\2.1.0\shims\netfx\$n.dll"
    if (Test-Path -LiteralPath $p) { $refs.Add($p) }
}
$refs.Add("$unity\NetStandard\ref\2.1.0\netstandard.dll")

$argsList = @('-nologo', '-target:library', '-langversion:9', '-nowarn:0436,0108,0169,0618,0649', ("-out:" + $outDll))
$argsList += $refs | ForEach-Object { ("-r:" + $_) }
$argsList += $Source

Write-Output "compiling: $Source"
$sw = [System.Diagnostics.Stopwatch]::StartNew()
& dotnet $csc @argsList 2>&1 | ForEach-Object { $_ }
$sw.Stop()
Write-Output "exit=$LASTEXITCODE elapsed=$($sw.ElapsedMilliseconds)ms out=$outDll"

