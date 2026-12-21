$ErrorActionPreference = 'Stop'
if ($env:GITHUB_ACTIONS -ne 'true' -or $env:RUNNER_ENVIRONMENT -ne 'github-hosted') { throw 'Test only on disposable hosted Windows runner' }
$msi = (Resolve-Path Flottenlog-1.0.13-Windows-x64.msi).Path
$dir = Join-Path $env:LOCALAPPDATA Flottenlog
$start = Join-Path ([Environment]::GetFolderPath('Programs')) 'Flottenlog.lnk'
$desktop = Join-Path ([Environment]::GetFolderPath('DesktopDirectory')) 'Flottenlog.lnk'
$auto = Join-Path ([Environment]::GetFolderPath('Startup')) 'Flottenlog.lnk'
foreach ($p in @($dir,$start,$desktop,$auto)) { if (Test-Path $p) { throw 'Unexpected prior installation' } }
function Run-Installer([string]$op, [string]$opts, [string]$log) {
    $result = Start-Process msiexec.exe -ArgumentList "$op ""$msi"" /qn /norestart $opts /L*v $log" -Wait -PassThru
    if ($result.ExitCode -ne 0) {
        Get-Content $log | Select-String 'Return value 3|Error [0-9]{4}' -Context 3,1
        throw "Windows Installer $($result.ExitCode)"
    }
}
New-Item $dir -ItemType Directory | Out-Null
foreach ($name in @('settings.json','mini-position.json','mini-enabled.txt')) {
    Set-Content (Join-Path $dir $name) 'preserve' -NoNewline
}
function Check-Settings {
    foreach ($name in @('settings.json','mini-position.json','mini-enabled.txt')) {
        if ((Get-Content (Join-Path $dir $name) -Raw) -ne 'preserve') { throw "Changed $name" }
    }
}
function Check-App {
    if ((Get-FileHash "$dir\Flottenlog.exe").Hash -ne (Get-FileHash payload/Flottenlog.exe).Hash) { throw 'Incorrect executable' }
    if (!(Test-Path $start) -or !(Test-Path "$dir\Anleitung.txt")) { throw 'Missing start shortcut or guide' }
    Check-Settings
}
Run-Installer /i '' basic.log
Check-App
if ((Test-Path $desktop) -or (Test-Path $auto)) { throw 'Optional features defaulted on' }
Run-Installer /i 'ADDLOCAL=Core,Desktop,Autostart' features.log
Check-App
foreach ($link in @($start,$desktop,$auto)) {
    if (!(Test-Path $link)) { throw "Missing $link" }
    if ((New-Object -ComObject WScript.Shell).CreateShortcut($link).TargetPath -ne "$dir\Flottenlog.exe") { throw 'Wrong shortcut target' }
}
Run-Installer /fa '' repair.log
Check-App
Run-Installer /x '' remove.log
Check-Settings
foreach ($p in @($start,$desktop,$auto,"$dir\Flottenlog.exe","$dir\Anleitung.txt")) {
    if (Test-Path $p) { throw "Not removed: $p" }
}
Write-Host "Install, shortcuts, repair, removal and settings OK"
Write-Host "MSI SHA256 $((Get-FileHash $msi).Hash)"
