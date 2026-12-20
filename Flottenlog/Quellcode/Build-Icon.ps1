$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    $kit = (Get-ItemProperty 'HKLM:\SOFTWARE\Microsoft\Windows Kits\Installed Roots').KitsRoot10
    $rc = Get-ChildItem (Join-Path $kit 'bin\*\x64\rc.exe') | Sort-Object FullName -Descending | Select-Object -First 1
    $finder = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    $vs = & $finder -latest -products '*' -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath
    $cvt = Get-ChildItem (Join-Path $vs 'VC\Tools\MSVC\*\bin\Hostx64\x64\cvtres.exe') | Sort-Object FullName -Descending | Select-Object -First 1
    if (!$rc -or !$cvt) { throw 'Windows SDK and C++ build tools required' }
    $temp = Join-Path $env:TEMP ("flottenlog-"+[guid]::NewGuid().ToString('N')+'.res')
    try {
        & $rc.FullName /nologo /fo $temp app.rc
        if ($LASTEXITCODE) { throw 'Resource compilation failed' }
        & $cvt.FullName /NOLOGO /MACHINE:X64 /OUT:flottenlog_windows_amd64.syso $temp
        if ($LASTEXITCODE) { throw 'Resource conversion failed' }
    } finally { if (Test-Path -LiteralPath $temp) { Remove-Item -LiteralPath $temp } }
} finally { Pop-Location }
