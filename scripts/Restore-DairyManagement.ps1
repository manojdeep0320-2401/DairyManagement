$ErrorActionPreference = 'Stop'

$backupPath = Join-Path $PSScriptRoot '..\database-backups\DairyManagement.bak' | Resolve-Path
$databaseDirectory = Join-Path $PSScriptRoot '..\Database'
$dataPath = Join-Path $databaseDirectory 'DairyManagement.mdf'
$logPath = Join-Path $databaseDirectory 'DairyManagement_log.ldf'

if (-not (Get-Command sqlcmd -ErrorAction SilentlyContinue)) {
    throw 'sqlcmd was not found. Install SQL Server Express LocalDB and SQL command-line tools first.'
}

if (-not (Get-Command sqllocaldb -ErrorAction SilentlyContinue)) {
    throw 'sqllocaldb was not found. Install SQL Server Express LocalDB first.'
}

if (-not (Test-Path -LiteralPath $backupPath)) {
    throw "Database backup not found: $backupPath"
}

& sqllocaldb start MSSQLLocalDB | Out-Null
if ($LASTEXITCODE -ne 0) {
    throw 'Could not start the MSSQLLocalDB instance.'
}

$checkDatabase = "IF DB_ID(N'DairyManagement') IS NOT NULL THROW 50000, 'DairyManagement already exists. No database was changed.', 1;"
& sqlcmd -S '(localdb)\MSSQLLocalDB' -E -C -b -Q $checkDatabase
if ($LASTEXITCODE -ne 0) {
    throw 'DairyManagement already exists or LocalDB could not be reached. No restore was performed.'
}

New-Item -ItemType Directory -Path $databaseDirectory -Force | Out-Null

$backupSqlPath = $backupPath.Path.Replace("'", "''")
$dataSqlPath = $dataPath.Replace("'", "''")
$logSqlPath = $logPath.Replace("'", "''")
$restore = @"
RESTORE DATABASE [DairyManagement]
FROM DISK = N'$backupSqlPath'
WITH MOVE N'DairyManagement' TO N'$dataSqlPath',
     MOVE N'DairyManagement_log' TO N'$logSqlPath',
     RECOVERY, CHECKSUM;
"@

& sqlcmd -S '(localdb)\MSSQLLocalDB' -E -C -b -Q $restore
if ($LASTEXITCODE -ne 0) {
    throw 'Database restore failed. Review the sqlcmd error above.'
}

Write-Host "Restored DairyManagement to LocalDB. Data file: $dataPath"
