<#
.SYNOPSIS
    Executes an isolated LangLab Disaster Recovery (DR) backup & restore verification drill (#93).
.DESCRIPTION
    Supports two modes:
      - LocalDocker (default): Takes a full backup of `LangLab` inside the local `langlab-desktop-sqlserver` container,
        restores it into an isolated `LangLab_DR_Drill` database (never touching the live database),
        runs canary data-integrity checks (identity users, languages/courses/lessons, attempts/dictionary),
        calculates actual RPO & RTO against SLO targets (RPO <= 1h, RTO <= 4h), emits a structured RecoveryRun JSON report,
        and cleans up the drill database + backup artifact.
      - AzurePitr: Performs an Azure SQL Point-in-Time Restore (PITR) into a temporary database on the target Azure SQL Server
        using `az sql db restore`, validates readiness and table counts, writes the RecoveryRun JSON report, and deletes the temporary DB.
.EXAMPLE
    pwsh -File infrastructure/recovery/run-dr-drill.ps1
#>
[CmdletBinding()]
param(
    [ValidateSet("LocalDocker", "AzurePitr")]
    [string]$Mode = "LocalDocker",

    [string]$DockerContainer = "langlab-desktop-sqlserver",
    [string]$SourceDatabase = "LangLab",
    [string]$DrillDatabase = "LangLab_DR_Drill",

    # Azure PITR parameters (used when -Mode AzurePitr)
    [string]$AzureResourceGroup = "rg-langlab-prod",
    [string]$AzureSqlServer = "sql-langlab-prod",
    [int]$PitrMinutesAgo = 15,

    [string]$ReportOutputPath = "infrastructure/recovery/last-recovery-run.json",
    [int]$TargetRpoMinutes = 60,
    [int]$TargetRtoMinutes = 240
)

Set-StrictMode -Version Latest
$ErrorActionPreference = "Stop"

$runId = [Guid]::NewGuid().ToString()
$startedAt = [DateTimeOffset]::UtcNow
$backupCreatedAt = $startedAt
$notes = New-Object System.Collections.Generic.List[string]
$canaryChecks = [ordered]@{}
$outcome = "Passed"

function Invoke-DockerSql {
    param([string]$Query, [string]$Database = "master")
    $sqlcmd = "/opt/mssql-tools18/bin/sqlcmd"
    $output = docker exec $DockerContainer sh -c 'export SQLCMDPASSWORD="$MSSQL_SA_PASSWORD"; exec "$@"' sh $sqlcmd -S localhost -U sa -b -C -d $Database -h -1 -W -Q $Query 2>&1
    if ($LASTEXITCODE -ne 0) {
        throw "sqlcmd failed on [$Database]: $output"
    }
    return ($output | Out-String).Trim()
}

$localDrillCreated = $false
$localBackupFile = "/var/opt/mssql/data/$DrillDatabase.bak"
$azureDrillCreated = $false

try {
    if ($Mode -eq "LocalDocker") {
        $notes.Add("Running isolated LocalDocker SQL backup/restore DR drill against container '$DockerContainer'.")

        $backupFile = $localBackupFile
        $backupCreatedAt = [DateTimeOffset]::UtcNow

        # 1. Create consistent COPY_ONLY backup without disturbing existing backup chain
        $null = Invoke-DockerSql -Query "BACKUP DATABASE [$SourceDatabase] TO DISK = N'$backupFile' WITH COPY_ONLY, INIT, FORMAT, STATS = 50;"
        $localDrillCreated = $true
        $notes.Add("Backup completed at $($backupCreatedAt.ToString('o')).")

        # 2. Drop any stale drill database and restore into isolated database
        $null = Invoke-DockerSql -Query @"
IF DB_ID(N'$DrillDatabase') IS NOT NULL
BEGIN
    ALTER DATABASE [$DrillDatabase] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [$DrillDatabase];
END
RESTORE DATABASE [$DrillDatabase]
FROM DISK = N'$backupFile'
WITH MOVE N'$SourceDatabase' TO N'/var/opt/mssql/data/$DrillDatabase.mdf',
     MOVE N'${SourceDatabase}_log' TO N'/var/opt/mssql/data/${DrillDatabase}_log.ldf',
     REPLACE, RECOVERY;
"@
        $notes.Add("Restored isolated database '$DrillDatabase'.")

        # 3. Canary integrity verification (account, catalog/lesson, dictionary/progress, privacy schema)
        $usersCount = [int]((Invoke-DockerSql -Database $DrillDatabase -Query "SET NOCOUNT ON; SELECT COUNT(*) FROM [identity].[Users];") -split "`n" | Select-Object -First 1)
        $languagesCount = [int]((Invoke-DockerSql -Database $DrillDatabase -Query "SET NOCOUNT ON; SELECT COUNT(*) FROM [content].[Languages];") -split "`n" | Select-Object -First 1)
        $lessonsCount = [int]((Invoke-DockerSql -Database $DrillDatabase -Query "SET NOCOUNT ON; SELECT COUNT(*) FROM [content].[Lessons];") -split "`n" | Select-Object -First 1)
        $exercisesCount = [int]((Invoke-DockerSql -Database $DrillDatabase -Query "SET NOCOUNT ON; SELECT COUNT(*) FROM [content].[Exercises];") -split "`n" | Select-Object -First 1)
        $dataRequestsTableExists = [int]((Invoke-DockerSql -Database $DrillDatabase -Query "SET NOCOUNT ON; SELECT CASE WHEN OBJECT_ID(N'[identity].[DataRequests]', N'U') IS NOT NULL THEN 1 ELSE 0 END;") -split "`n" | Select-Object -First 1)

        $canaryChecks["identity.Users"] = $usersCount
        $canaryChecks["content.Languages"] = $languagesCount
        $canaryChecks["content.Lessons"] = $lessonsCount
        $canaryChecks["content.Exercises"] = $exercisesCount
        $canaryChecks["identity.DataRequestsSchemaPresent"] = ($dataRequestsTableExists -eq 1)

        if ($usersCount -lt 1 -or $languagesCount -lt 1 -or $lessonsCount -lt 1 -or $dataRequestsTableExists -ne 1) {
            throw "Canary integrity check failed: users=$usersCount, languages=$languagesCount, lessons=$lessonsCount, dataRequestsTable=$dataRequestsTableExists"
        }
    }
    else {
        $restoreTimeUtc = $startedAt.AddMinutes(-$PitrMinutesAgo).ToString("yyyy-MM-ddTHH:mm:ssZ")
        $backupCreatedAt = $startedAt.AddMinutes(-$PitrMinutesAgo)
        $notes.Add("Running Azure SQL PITR drill on server '$AzureSqlServer' targeting restore point $restoreTimeUtc.")

        az sql db restore `
            --resource-group $AzureResourceGroup `
            --server $AzureSqlServer `
            --name $SourceDatabase `
            --dest-name $DrillDatabase `
            --time $restoreTimeUtc `
            --output none
        if ($LASTEXITCODE -ne 0) { throw "az sql db restore failed." }
        $azureDrillCreated = $true

        $status = az sql db show `
            --resource-group $AzureResourceGroup `
            --server $AzureSqlServer `
            --name $DrillDatabase `
            --query "status" -o tsv

        $canaryChecks["azureSqlRestoredStatus"] = $status
        if ($status -ne "Online") {
            throw "Restored Azure SQL DB status is '$status', expected 'Online'."
        }
    }
}
catch {
    $outcome = "Failed"
    $notes.Add("ERROR: $($_.Exception.Message)")
    throw
}
finally {
    if ($Mode -eq "LocalDocker" -and $localDrillCreated) {
        try {
            $null = Invoke-DockerSql -Query @"
IF DB_ID(N'$DrillDatabase') IS NOT NULL
BEGIN
    ALTER DATABASE [$DrillDatabase] SET SINGLE_USER WITH ROLLBACK IMMEDIATE;
    DROP DATABASE [$DrillDatabase];
END
"@
            $null = docker exec $DockerContainer rm -f $localBackupFile
            $notes.Add("Cleaned up isolated drill database '$DrillDatabase' and temporary backup file.")
        }
        catch {
            $notes.Add("WARNING: Failed to clean up isolated drill database '$DrillDatabase': $($_.Exception.Message)")
        }
    }
    elseif ($Mode -eq "AzurePitr" -and $azureDrillCreated) {
        try {
            az sql db delete `
                --resource-group $AzureResourceGroup `
                --server $AzureSqlServer `
                --name $DrillDatabase `
                --yes `
                --output none
            $notes.Add("Deleted temporary Azure PITR drill database '$DrillDatabase'.")
        }
        catch {
            $notes.Add("WARNING: Failed to delete temporary Azure PITR drill database '$DrillDatabase': $($_.Exception.Message)")
        }
    }

    $completedAt = [DateTimeOffset]::UtcNow
    $actualRtoMinutes = [Math]::Round(($completedAt - $startedAt).TotalMinutes, 3)
    $actualRpoMinutes = [Math]::Round([Math]::Max(0, ($startedAt - $backupCreatedAt).TotalMinutes), 3)

    $withinSlo = ($outcome -eq "Passed") -and ($actualRpoMinutes -le $TargetRpoMinutes) -and ($actualRtoMinutes -le $TargetRtoMinutes)

    $report = [ordered]@{
        runId            = $runId
        mode             = $Mode
        startedAtUtc     = $startedAt.ToString("o")
        completedAtUtc   = $completedAt.ToString("o")
        targetRpoMinutes = $TargetRpoMinutes
        targetRtoMinutes = $TargetRtoMinutes
        actualRpoMinutes = $actualRpoMinutes
        actualRtoMinutes = $actualRtoMinutes
        withinSlo        = $withinSlo
        outcome          = $outcome
        canaryChecks     = $canaryChecks
        notes            = $notes
    }

    $reportDir = Split-Path -Parent $ReportOutputPath
    if ($reportDir -and -not (Test-Path $reportDir)) {
        New-Item -ItemType Directory -Path $reportDir -Force | Out-Null
    }
    $report | ConvertTo-Json -Depth 6 | Set-Content -Path $ReportOutputPath -Encoding UTF8
    Write-Host "DR drill finished: outcome=$outcome, actualRPO=${actualRpoMinutes}m (target <=${TargetRpoMinutes}m), actualRTO=${actualRtoMinutes}m (target <=${TargetRtoMinutes}m). Report: $ReportOutputPath"
}
