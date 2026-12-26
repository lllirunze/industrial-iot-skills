$ErrorActionPreference = 'Stop'
$copy = Join-Path $PSScriptRoot '../scripts/Copy-Skills.ps1'
$sandbox = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) (New-Guid).Guid)).FullName
try {
    & $copy -Project $sandbox -Name development -WhatIf
    $target = Join-Path $sandbox '.dsh/skills'
    if (Test-Path $target) { throw 'Preview must not write to disk' }
    & $copy -Project $sandbox -Name development
    if (!(Test-Path "$target/development/assets/editorconfig/.editorconfig.example")) { throw 'Template is missing' }
    $entry = "$target/development/SKILL.md"
    Add-Content -LiteralPath $entry -Value 'local edit'
    $before = (Get-FileHash $entry).Hash
    try {
        & $copy -Project $sandbox
        throw 'Conflict with the same name was not blocked'
    } catch {
        if ($_.Exception.Message -notlike 'A skill with the same name already exists*') { throw }
    }
    if ((Get-FileHash $entry).Hash -ne $before -or (Test-Path "$target/architecture")) { throw 'Batch conflict modified the project' }
    $clean = New-Item -ItemType Directory -Path "$sandbox/clean"
    & $copy -Project $clean.FullName
    if (@(Get-ChildItem "$clean/.dsh/skills/*/SKILL.md").Count -ne 4) { throw 'Incorrect number of entrypoints' }
    'PASS: preview, single, conflict, local edit, all'
} finally {
    if ((Resolve-Path -LiteralPath $sandbox).Path -eq $sandbox -and (Split-Path $sandbox -Leaf) -match '^[a-f0-9-]{36}$') {
        Remove-Item -LiteralPath $sandbox -Recurse -Force
    }
}
