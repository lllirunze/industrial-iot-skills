$ErrorActionPreference = 'Stop'
$copy = Join-Path $PSScriptRoot '../scripts/Copy-Skills.ps1'
$sandbox = (New-Item -ItemType Directory -Path (Join-Path ([IO.Path]::GetTempPath()) (New-Guid).Guid)).FullName
try {
    & $copy -Project $sandbox -Name development -WhatIf
    $target = Join-Path $sandbox '.dsh/skills'
    if (Test-Path $target) { throw '预览不应落盘' }
    & $copy -Project $sandbox -Name development
    if (!(Test-Path "$target/development/assets/editorconfig/.editorconfig.example")) { throw '模板丢失' }
    $entry = "$target/development/SKILL.md"
    Add-Content -LiteralPath $entry -Value 'local edit'
    $before = (Get-FileHash $entry).Hash
    try {
        & $copy -Project $sandbox
        throw '同名冲突未阻止'
    } catch {
        if ($_.Exception.Message -notlike '同名技能已存在*') { throw }
    }
    if ((Get-FileHash $entry).Hash -ne $before -or (Test-Path "$target/architecture")) { throw '批次冲突污染项目' }
    $clean = New-Item -ItemType Directory -Path "$sandbox/clean"
    & $copy -Project $clean.FullName
    if (@(Get-ChildItem "$clean/.dsh/skills/*/SKILL.md").Count -ne 4) { throw '入口数量错误' }
    'PASS: preview, single, conflict, local edit, all'
} finally {
    if ((Resolve-Path -LiteralPath $sandbox).Path -eq $sandbox -and (Split-Path $sandbox -Leaf) -match '^[a-f0-9-]{36}$') {
        Remove-Item -LiteralPath $sandbox -Recurse -Force
    }
}
