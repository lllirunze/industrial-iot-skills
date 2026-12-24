# 只向指定项目新增完整包，不覆盖已有技能，不改变全局设置。
[CmdletBinding(SupportsShouldProcess)]
param(
    [Parameter(Mandatory)] [string] $Project,
    [ValidateSet('architecture', 'development', 'quality', 'troubleshooting')]
    [string[]] $Name = @('architecture', 'development', 'quality', 'troubleshooting')
)

$ErrorActionPreference = 'Stop'
$root = Get-Item -LiteralPath $Project -Force
if (!$root.PSIsContainer -or $root.PSProvider.Name -ne 'FileSystem' -or $root.FullName -eq $HOME) {
    throw '请选择项目目录，不能使用用户主目录。'
}
$source = Join-Path $PSScriptRoot '../skills'
$target = Join-Path $root.FullName '.dsh/skills'
$names = @($Name | ForEach-Object { $_.ToLowerInvariant() } | Sort-Object -Unique)

# 先检查整批，避免复制到一半才发现同名入口。
foreach ($folder in '.dsh', '.dsh/skills', '.agents', '.agents/skills') {
    $path = Join-Path $root.FullName $folder
    if (Test-Path -LiteralPath $path) {
        $item = Get-Item -LiteralPath $path -Force
        if (!$item.PSIsContainer -or ($item.Attributes -band [IO.FileAttributes]::ReparsePoint)) {
            throw "目标不是普通目录，请手动核对：$path"
        }
    }
}
foreach ($skill in $names) {
    if (!(Test-Path -LiteralPath (Join-Path $source "$skill/SKILL.md") -PathType Leaf)) {
        throw "缺少技能入口：$skill"
    }
    foreach ($folder in '.dsh/skills', '.agents/skills') {
        $path = Join-Path $root.FullName "$folder/$skill"
        if ((Test-Path -LiteralPath $path) -or (Test-Path -LiteralPath "$path.md")) {
            throw "同名技能已存在，整批取消：$path"
        }
    }
}
if ($PSCmdlet.ShouldProcess($target, "复制 $($names -join ', ')") ) {
    [IO.Directory]::CreateDirectory($target) | Out-Null
    foreach ($skill in $names) {
        $destination = Join-Path $target $skill
        New-Item -ItemType Directory -Path $destination | Out-Null
        Get-ChildItem -LiteralPath (Join-Path $source $skill) -Force |
            Copy-Item -Destination $destination -Recurse -Force
        Write-Output $destination
    }
}
