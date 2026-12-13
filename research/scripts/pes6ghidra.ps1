# A persistent Ghidra project of the reference exe (imported once, with Ghidra's full auto-analysis, about 12 min and 8 GB):
# its references are complete, and the functions created and named on the way are saved in it.
# Usage: pes6ghidra.ps1 -Import -Exe "C:\...\PES6.exe.orig"      (once: copies the exe, imports and analyses it, applies the labels)
#        pes6ghidra.ps1 -Labels                                  (after editing research/ghidra-labels.csv)
#        pes6ghidra.ps1 -Decompile 5E1BD0,642A90 -Out out.txt    (the function containing each address: C, then assembly)
#        pes6ghidra.ps1 -Decompile 6134CD -At                    (a function made exactly there: code reached from the protection)
# The project folder must have a short path (Ghidra's decompiler fails above 260 characters): default C:\Users\<you>\gp6t.
param([switch]$Import, [switch]$Labels, [string[]]$Decompile = @(), [switch]$At, [string]$Out = (Join-Path ([IO.Path]::GetTempPath()) 'pes6-decompiled.txt'),
      [string]$Exe, [string]$Project = (Join-Path $env:USERPROFILE 'gp6t'), [string]$Program = 'PES6.orig.exe', [string]$Ghidra = (Join-Path $env:USERPROFILE 'ghidra12'))

$ErrorActionPreference = 'Stop'
$env:GHIDRA_HEADLESS_MAXMEM = '8G'   # the analysed program runs out of memory with the default 2G (MAXMEM is ignored)
$headless = Join-Path $Ghidra 'support\analyzeHeadless.bat'
if (-not (Test-Path $headless)) { throw "Ghidra not found in $Ghidra (use -Ghidra)" }
$labelsFile = Resolve-Path (Join-Path $PSScriptRoot '..\ghidra-labels.csv')
New-Item -ItemType Directory -Force $Project | Out-Null

function Invoke-Ghidra([string[]]$arguments) {
    $log = & $headless @arguments 2>&1
    $log | Where-Object { $_ -match 'ERROR|FAILED|labels applied|Import succeeded|Save succeeded|Exception' } | ForEach-Object { "$_" }
    if ($LASTEXITCODE -ne 0) { throw "analyzeHeadless failed (exit code $LASTEXITCODE)" }
}

if ($Import) {
    if (-not $Exe -or -not (Test-Path $Exe)) { throw '-Import needs -Exe: the unpatched exe (PES6.exe.orig)' }
    $stage = Join-Path ([IO.Path]::GetTempPath()) 'pes6-ghidra-import'
    New-Item -ItemType Directory -Force $stage | Out-Null
    Copy-Item $Exe (Join-Path $stage $Program) -Force
    Invoke-Ghidra @($Project, 'pes6', '-import', (Join-Path $stage $Program), '-overwrite')
    $Labels = $true
}
if ($Labels) {
    Invoke-Ghidra @($Project, 'pes6', '-process', $Program, '-noanalysis', '-scriptPath', $PSScriptRoot, '-postScript', 'ApplyLabels.java', "$labelsFile")
}
if ($Decompile.Count) {
    $addresses = $Decompile | ForEach-Object { $_ -replace '^0x', '' }
    Invoke-Ghidra (@($Project, 'pes6', '-process', $Program, '-noanalysis', '-scriptPath', $PSScriptRoot, '-postScript', $(if ($At) { 'DecompAt.java' } else { 'DecompIn.java' }), $Out) + $addresses)
    "decompiled -> $Out"
}
