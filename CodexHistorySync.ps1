#requires -Version 5.1
[CmdletBinding()]
param(
    [ValidateSet("Status", "Backup", "Restore", "Migrate")]
    [string]$Mode = "Status",

    [string]$CodexHome,
    [string]$BackupDir,
    [string]$BackupPath,

    [switch]$IncludeSkills,
    [switch]$IncludePlugins,
    [switch]$IncludeCaches,
    [switch]$IncludeConfig,
    [switch]$Force,
    [switch]$DryRun,
    [switch]$NoPause
)

$ErrorActionPreference = "Stop"
$ScriptVersion = "1.0.0"

$AlwaysExcludedNames = @(
    "auth.json",
    "cap_sid",
    "installation_id",
    ".sandbox",
    ".sandbox-bin",
    ".sandbox-secrets",
    ".tmp",
    "tmp"
)

function Write-Info {
    param([string]$Message)
    Write-Host "[INFO] $Message" -ForegroundColor Cyan
}

function Write-Ok {
    param([string]$Message)
    Write-Host "[OK]   $Message" -ForegroundColor Green
}

function Write-WarnLine {
    param([string]$Message)
    Write-Host "[WARN] $Message" -ForegroundColor Yellow
}

function Write-ErrLine {
    param([string]$Message)
    Write-Host "[ERR]  $Message" -ForegroundColor Red
}

function Resolve-CodexHome {
    param([string]$InputPath)

    if (-not [string]::IsNullOrWhiteSpace($InputPath)) {
        $resolved = Resolve-Path -LiteralPath $InputPath -ErrorAction SilentlyContinue
        if ($resolved) {
            return [System.IO.Path]::GetFullPath($resolved.ProviderPath)
        }
        return [System.IO.Path]::GetFullPath($InputPath)
    }

    if (-not [string]::IsNullOrWhiteSpace($env:CODEX_HOME)) {
        return [System.IO.Path]::GetFullPath($env:CODEX_HOME)
    }

    return [System.IO.Path]::GetFullPath((Join-Path $env:USERPROFILE ".codex"))
}

function Resolve-BackupDir {
    param([string]$InputPath)

    if (-not [string]::IsNullOrWhiteSpace($InputPath)) {
        return [System.IO.Path]::GetFullPath($InputPath)
    }

    $desktop = [Environment]::GetFolderPath("DesktopDirectory")
    if ([string]::IsNullOrWhiteSpace($desktop)) {
        $desktop = Join-Path $env:USERPROFILE "Desktop"
    }

    return [System.IO.Path]::GetFullPath((Join-Path $desktop "CodexHistoryBackups"))
}

function Get-RelativePathCompat {
    param(
        [string]$Root,
        [string]$Path
    )

    $rootFull = [System.IO.Path]::GetFullPath($Root).TrimEnd("\", "/")
    $pathFull = [System.IO.Path]::GetFullPath($Path)

    if ($pathFull.Equals($rootFull, [System.StringComparison]::OrdinalIgnoreCase)) {
        return ""
    }

    if (-not $pathFull.StartsWith($rootFull + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Path '$pathFull' is not under '$rootFull'."
    }

    return $pathFull.Substring($rootFull.Length).TrimStart("\", "/")
}

function Format-Bytes {
    param([long]$Bytes)

    if ($Bytes -ge 1GB) { return "{0:N2} GB" -f ($Bytes / 1GB) }
    if ($Bytes -ge 1MB) { return "{0:N2} MB" -f ($Bytes / 1MB) }
    if ($Bytes -ge 1KB) { return "{0:N2} KB" -f ($Bytes / 1KB) }
    return "$Bytes B"
}

function Get-CodexProcesses {
    $processes = @()
    foreach ($proc in (Get-Process -ErrorAction SilentlyContinue)) {
        $name = $proc.ProcessName
        $path = $null
        try { $path = $proc.Path } catch { $path = $null }

        if ($name -match "(?i)^codex$|codex" -or ($path -and $path -match "(?i)codex")) {
            $processes += $proc
        }
    }
    return $processes
}

function Get-IncludeSpec {
    $dirs = @("sessions", "archived_sessions", "memories", "automations", "sqlite")
    $files = @(
        "session_index.jsonl",
        ".codex-global-state.json",
        "state_*.sqlite*",
        "logs_*.sqlite*"
    )

    if ($IncludeConfig) {
        $files += "config.toml"
    }

    if ($IncludeSkills) {
        $dirs += "skills"
    }

    if ($IncludePlugins) {
        $dirs += "plugins"
    }

    if ($IncludeCaches) {
        $dirs += "cache"
        $dirs += "vendor_imports"
        $files += "models_cache.json"
    }

    return [ordered]@{
        Directories = $dirs
        FilePatterns = $files
    }
}

function Test-AlwaysExcluded {
    param([string]$RelativePath)

    if ([string]::IsNullOrWhiteSpace($RelativePath)) {
        return $false
    }

    $parts = $RelativePath -split "[\\/]+"
    foreach ($part in $parts) {
        if ($AlwaysExcludedNames -contains $part) {
            return $true
        }
    }

    return $false
}

function Add-BackupItem {
    param(
        [string]$SourceRoot,
        [string]$SourcePath,
        [string]$DataRoot,
        [System.Collections.Generic.List[string]]$Included,
        [System.Collections.Generic.List[string]]$Skipped
    )

    $relative = Get-RelativePathCompat -Root $SourceRoot -Path $SourcePath
    if (Test-AlwaysExcluded -RelativePath $relative) {
        $Skipped.Add($relative)
        return
    }

    $destPath = Join-Path $DataRoot $relative
    $Included.Add($relative)

    if ($DryRun) {
        return
    }

    $destParent = Split-Path -Parent $destPath
    if (-not [string]::IsNullOrWhiteSpace($destParent)) {
        New-Item -ItemType Directory -Path $destParent -Force | Out-Null
    }

    Copy-Item -LiteralPath $SourcePath -Destination $destPath -Recurse -Force -ErrorAction Stop
}

function New-Manifest {
    param(
        [string]$SourceRoot,
        [System.Collections.Generic.List[string]]$Included,
        [System.Collections.Generic.List[string]]$Skipped
    )

    return [ordered]@{
        tool = "codex-history-sync"
        version = $ScriptVersion
        createdAt = (Get-Date).ToUniversalTime().ToString("o")
        sourceCodexHome = $SourceRoot
        computerName = $env:COMPUTERNAME
        windowsUser = $env:USERNAME
        includeSkills = [bool]$IncludeSkills
        includePlugins = [bool]$IncludePlugins
        includeCaches = [bool]$IncludeCaches
        includeConfig = [bool]$IncludeConfig
        included = @($Included | Sort-Object)
        skipped = @($Skipped | Sort-Object)
        alwaysExcluded = $AlwaysExcludedNames
        note = "This backup intentionally excludes login credentials and local secret/sandbox files."
    }
}

function Remove-TempTreeSafe {
    param([string]$Path)

    if ([string]::IsNullOrWhiteSpace($Path) -or -not (Test-Path -LiteralPath $Path)) {
        return
    }

    $tempRoot = [System.IO.Path]::GetFullPath([System.IO.Path]::GetTempPath()).TrimEnd("\", "/")
    $fullPath = [System.IO.Path]::GetFullPath($Path).TrimEnd("\", "/")

    if (-not $fullPath.StartsWith($tempRoot + [System.IO.Path]::DirectorySeparatorChar, [System.StringComparison]::OrdinalIgnoreCase)) {
        throw "Refusing to remove non-temp path '$fullPath'."
    }

    Remove-Item -LiteralPath $fullPath -Recurse -Force
}

function New-CodexHistoryBackup {
    param(
        [string]$SourceRoot,
        [string]$OutputDir,
        [string]$OutputPath,
        [string]$Kind = "backup"
    )

    if (-not (Test-Path -LiteralPath $SourceRoot -PathType Container)) {
        throw "Codex home not found: $SourceRoot"
    }

    if ([string]::IsNullOrWhiteSpace($OutputPath)) {
        if (-not (Test-Path -LiteralPath $OutputDir)) {
            if ($DryRun) {
                Write-Info "Would create backup directory: $OutputDir"
            } else {
                New-Item -ItemType Directory -Path $OutputDir -Force | Out-Null
            }
        }

        $stamp = Get-Date -Format "yyyyMMdd-HHmmss"
        $OutputPath = Join-Path $OutputDir "codex-history-$Kind-$stamp.zip"
    } else {
        $parent = Split-Path -Parent $OutputPath
        if (-not [string]::IsNullOrWhiteSpace($parent) -and -not (Test-Path -LiteralPath $parent)) {
            if ($DryRun) {
                Write-Info "Would create backup directory: $parent"
            } else {
                New-Item -ItemType Directory -Path $parent -Force | Out-Null
            }
        }
    }

    $running = Get-CodexProcesses
    if ($running.Count -gt 0) {
        Write-WarnLine "Codex appears to be running. Backup can continue, but closing Codex first gives the cleanest database snapshot."
    }

    $stageRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("codex-history-sync-" + [guid]::NewGuid().ToString("N"))
    $dataRoot = Join-Path $stageRoot "codex-data"
    $included = New-Object "System.Collections.Generic.List[string]"
    $skipped = New-Object "System.Collections.Generic.List[string]"
    $spec = Get-IncludeSpec

    try {
        if (-not $DryRun) {
            New-Item -ItemType Directory -Path $dataRoot -Force | Out-Null
        }

        foreach ($dir in $spec.Directories) {
            $sourcePath = Join-Path $SourceRoot $dir
            if (Test-Path -LiteralPath $sourcePath) {
                Add-BackupItem -SourceRoot $SourceRoot -SourcePath $sourcePath -DataRoot $dataRoot -Included $included -Skipped $skipped
            }
        }

        foreach ($pattern in $spec.FilePatterns) {
            $matches = Get-ChildItem -Path $SourceRoot -Filter $pattern -File -Force -ErrorAction SilentlyContinue
            foreach ($match in $matches) {
                Add-BackupItem -SourceRoot $SourceRoot -SourcePath $match.FullName -DataRoot $dataRoot -Included $included -Skipped $skipped
            }
        }

        $manifest = New-Manifest -SourceRoot $SourceRoot -Included $included -Skipped $skipped

        if ($DryRun) {
            Write-Info "Dry run only. Backup would be written to:"
            Write-Host "       $OutputPath"
            Write-Info "Items that would be included: $($included.Count)"
            if ($skipped.Count -gt 0) {
                Write-Info "Sensitive/skipped items: $($skipped.Count)"
            }
            return [ordered]@{
                Path = $OutputPath
                IncludedCount = $included.Count
                SkippedCount = $skipped.Count
                DryRun = $true
            }
        }

        $manifestPath = Join-Path $stageRoot "manifest.json"
        $manifest | ConvertTo-Json -Depth 8 | Set-Content -LiteralPath $manifestPath -Encoding UTF8

        if (Test-Path -LiteralPath $OutputPath) {
            Remove-Item -LiteralPath $OutputPath -Force
        }

        Compress-Archive -Path (Join-Path $stageRoot "*") -DestinationPath $OutputPath -CompressionLevel Optimal -Force

        $size = (Get-Item -LiteralPath $OutputPath).Length
        Write-Ok "Backup created: $OutputPath"
        Write-Info "Included $($included.Count) item(s), skipped $($skipped.Count) sensitive item(s), size $(Format-Bytes $size)."

        return [ordered]@{
            Path = $OutputPath
            IncludedCount = $included.Count
            SkippedCount = $skipped.Count
            Size = $size
            DryRun = $false
        }
    }
    finally {
        if (-not $DryRun) {
            Remove-TempTreeSafe -Path $stageRoot
        }
    }
}

function Find-LatestBackup {
    param([string]$SearchDir)

    if (-not (Test-Path -LiteralPath $SearchDir)) {
        return $null
    }

    return Get-ChildItem -LiteralPath $SearchDir -Filter "codex-history-backup-*.zip" -File |
        Sort-Object LastWriteTime -Descending |
        Select-Object -First 1
}

function Restore-CodexHistoryBackup {
    param(
        [string]$TargetRoot,
        [string]$InputPath,
        [string]$SafetyBackupDir
    )

    if (-not (Test-Path -LiteralPath $InputPath -PathType Leaf)) {
        throw "Backup file not found: $InputPath"
    }

    $running = Get-CodexProcesses
    if ($running.Count -gt 0 -and -not $Force) {
        $names = ($running | Select-Object -ExpandProperty ProcessName -Unique) -join ", "
        throw "Codex appears to be running ($names). Close Codex before restore, or rerun with -Force if you accept the risk."
    }

    if ($DryRun) {
        Write-Info "Dry run only. Would restore backup:"
        Write-Host "       $InputPath"
        Write-Info "Target Codex home:"
        Write-Host "       $TargetRoot"
        return
    }

    if (-not (Test-Path -LiteralPath $TargetRoot)) {
        New-Item -ItemType Directory -Path $TargetRoot -Force | Out-Null
    }

    Write-Info "Creating safety backup of current target before restore..."
    $null = New-CodexHistoryBackup -SourceRoot $TargetRoot -OutputDir $SafetyBackupDir -Kind "safety-before-restore"

    $extractRoot = Join-Path ([System.IO.Path]::GetTempPath()) ("codex-history-restore-" + [guid]::NewGuid().ToString("N"))
    try {
        New-Item -ItemType Directory -Path $extractRoot -Force | Out-Null
        Expand-Archive -LiteralPath $InputPath -DestinationPath $extractRoot -Force

        $manifestPath = Join-Path $extractRoot "manifest.json"
        $dataRoot = Join-Path $extractRoot "codex-data"

        if (-not (Test-Path -LiteralPath $manifestPath -PathType Leaf)) {
            throw "Invalid backup: manifest.json is missing."
        }

        if (-not (Test-Path -LiteralPath $dataRoot -PathType Container)) {
            throw "Invalid backup: codex-data folder is missing."
        }

        $manifest = Get-Content -LiteralPath $manifestPath -Raw | ConvertFrom-Json
        if ($manifest.tool -ne "codex-history-sync") {
            throw "Invalid backup: unexpected tool marker '$($manifest.tool)'."
        }

        foreach ($item in (Get-ChildItem -LiteralPath $dataRoot -Force)) {
            if (Test-AlwaysExcluded -RelativePath $item.Name) {
                Write-WarnLine "Skipping excluded top-level item in backup: $($item.Name)"
                continue
            }

            Copy-Item -LiteralPath $item.FullName -Destination $TargetRoot -Recurse -Force -ErrorAction Stop
        }

        Write-Ok "Restore completed into: $TargetRoot"
        Write-Info "Reopen Codex and sign in with the target account. The local history should be available there."
    }
    finally {
        Remove-TempTreeSafe -Path $extractRoot
    }
}

function Show-Status {
    param(
        [string]$SourceRoot,
        [string]$SearchDir
    )

    Write-Host ""
    Write-Host "Codex History Sync $ScriptVersion"
    Write-Host "Codex home : $SourceRoot"
    Write-Host "Backup dir : $SearchDir"
    Write-Host ""

    if (-not (Test-Path -LiteralPath $SourceRoot -PathType Container)) {
        Write-WarnLine "Codex home does not exist yet."
        return
    }

    $sessionDir = Join-Path $SourceRoot "sessions"
    $archiveDir = Join-Path $SourceRoot "archived_sessions"
    $sessionCount = 0
    $archiveCount = 0
    $lastSession = $null

    if (Test-Path -LiteralPath $sessionDir) {
        $sessions = @(Get-ChildItem -LiteralPath $sessionDir -Recurse -File -Filter "*.jsonl" -ErrorAction SilentlyContinue)
        $sessionCount = $sessions.Count
        $lastSession = $sessions | Sort-Object LastWriteTime -Descending | Select-Object -First 1
    }

    if (Test-Path -LiteralPath $archiveDir) {
        $archiveCount = @(Get-ChildItem -LiteralPath $archiveDir -Recurse -File -Filter "*.jsonl" -ErrorAction SilentlyContinue).Count
    }

    Write-Host "Sessions         : $sessionCount"
    Write-Host "Archived sessions: $archiveCount"
    if ($lastSession) {
        Write-Host "Latest session   : $($lastSession.LastWriteTime)  $($lastSession.Name)"
    }

    $dbFiles = @(Get-ChildItem -Path $SourceRoot -Filter "*.sqlite*" -File -Force -ErrorAction SilentlyContinue)
    if ($dbFiles.Count -gt 0) {
        $dbSize = ($dbFiles | Measure-Object -Property Length -Sum).Sum
        Write-Host "SQLite snapshots : $($dbFiles.Count) file(s), $(Format-Bytes $dbSize)"
    }

    $latestBackup = Find-LatestBackup -SearchDir $SearchDir
    if ($latestBackup) {
        Write-Host "Latest backup    : $($latestBackup.FullName)"
        Write-Host "Backup size      : $(Format-Bytes $latestBackup.Length)"
    } else {
        Write-Host "Latest backup    : none"
    }

    Write-Host ""
    Write-Host "Always excluded  : auth.json, cap_sid, installation_id, sandbox secrets, temp folders"
}

$resolvedCodexHome = Resolve-CodexHome -InputPath $CodexHome
$resolvedBackupDir = Resolve-BackupDir -InputPath $BackupDir

try {
    switch ($Mode) {
        "Status" {
            Show-Status -SourceRoot $resolvedCodexHome -SearchDir $resolvedBackupDir
        }

        "Backup" {
            $null = New-CodexHistoryBackup -SourceRoot $resolvedCodexHome -OutputDir $resolvedBackupDir -OutputPath $BackupPath -Kind "backup"
        }

        "Restore" {
            if ([string]::IsNullOrWhiteSpace($BackupPath)) {
                $latest = Find-LatestBackup -SearchDir $resolvedBackupDir
                if (-not $latest) {
                    throw "No backup found in $resolvedBackupDir. Run Backup first or pass -BackupPath."
                }
                $BackupPath = $latest.FullName
                Write-Info "Using latest backup: $BackupPath"
            }

            Restore-CodexHistoryBackup -TargetRoot $resolvedCodexHome -InputPath $BackupPath -SafetyBackupDir $resolvedBackupDir
        }

        "Migrate" {
            $result = New-CodexHistoryBackup -SourceRoot $resolvedCodexHome -OutputDir $resolvedBackupDir -OutputPath $BackupPath -Kind "backup"
            if (-not $DryRun) {
                Write-Host ""
                Write-Host "Next steps:"
                Write-Host "1. Sign out of the old Codex account and sign in with the new account."
                Write-Host "2. Close Codex completely."
                Write-Host "3. Run restore-codex-history-to-new-account.bat, or run:"
                Write-Host "   powershell -NoProfile -ExecutionPolicy Bypass -File `"$PSCommandPath`" -Mode Restore -BackupPath `"$($result.Path)`""
            }
        }
    }
}
catch {
    Write-ErrLine $_.Exception.Message
    exit 1
}
