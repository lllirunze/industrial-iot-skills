# Add complete skill packages to the selected project only; do not overwrite existing skills or change global settings.
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)] [string] $Project,
    [ValidateSet('architecture', 'development', 'quality', 'troubleshooting')]
    [string[]] $Name = @('architecture', 'development', 'quality', 'troubleshooting')
)

$ErrorActionPreference = 'Stop'
$root = Get-Item -LiteralPath $Project -Force
if (!$root.PSIsContainer -or $root.PSProvider.Name -ne 'FileSystem' -or $root.FullName -eq $HOME) {
    throw 'Select a project directory; the user home directory is not allowed.'
}
$source = Join-Path $PSScriptRoot '../skills'
$target = Join-Path $root.FullName '.dsh/skills'
$names = @($Name | ForEach-Object { $_.ToLowerInvariant() } | Sort-Object -Unique)

# Check the whole batch first so a conflicting entry is not discovered halfway through copying.
foreach ($folder in '.dsh', '.dsh/skills', '.agents', '.agents/skills') {
    $path = Join-Path $root.FullName $folder
    if (Test-Path -LiteralPath $path) {
        $item = Get-Item -LiteralPath $path -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "The target is not a regular directory; inspect it manually: $path"
        }
    }
}
foreach ($skill in $names) {
    if (!(Test-Path -LiteralPath (Join-Path $source "$skill/SKILL.md") -PathType Leaf)) {
        throw "Missing skill entry: $skill"
    }
    foreach ($folder in '.dsh/skills', '.agents/skills') {
        $path = Join-Path $root.FullName "$folder/$skill"
        if ((Test-Path -LiteralPath $path) -or (Test-Path -LiteralPath "$path.md")) {
            throw "A skill with the same name already exists; cancelling the whole batch: $path"
        }
    }
}
if ($PSCmdlet.ShouldProcess($target, "Copy $($names -join ', ')") ) {
    [IO.Directory]::CreateDirectory($target) | Out-Null
    foreach ($skill in $names) {
        $destination = Join-Path $target $skill
        New-Item -ItemType Directory -Path $destination | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $source $skill) -Force |
            Copy-Item -Destination $destination -Recurse -Force
        Write-Output $destination
    }
}
