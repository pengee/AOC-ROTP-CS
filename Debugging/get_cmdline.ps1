$ids = @(28960, 13544)
foreach ($id in $ids) {
    $proc = Get-CimInstance Win32_Process -Filter "ProcessId=$id" -ErrorAction SilentlyContinue
    if ($proc) {
        Write-Host ("=== PID " + $proc.ProcessId + " (" + $proc.Name + ") ===")
        Write-Host $proc.CommandLine
        Write-Host ("ParentPID: " + $proc.ParentProcessId)
    } else {
        Write-Host ("PID " + $id + " not found")
    }
}
