$ErrorActionPreference = 'Stop'
Push-Location $PSScriptRoot
try {
    # Go's PE linker accepts GNU windres COFF directly, without Microsoft's absolute feature symbol.
    $compiler = Get-Command windres.exe -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1
    $tool = $compiler.Source
    if (!$tool) {
        $tool = @('C:\mingw64\bin\windres.exe','C:\msys64\mingw64\bin\windres.exe','C:\msys64\ucrt64\bin\windres.exe') |
            Where-Object { Test-Path -LiteralPath $_ } | Select-Object -First 1
    }
    if (!$tool) { throw 'MinGW-w64 windres is required for the Windows icon' }
    $previous = $env:PATH
    try {
        $env:PATH = (Split-Path -Parent $tool) + ';' + $previous
        & $tool -F pe-x86-64 -I . -i app.rc -O coff -o flottenlog_windows_amd64.syso
        if ($LASTEXITCODE) { throw 'Windows icon resource compilation failed' }
    } finally { $env:PATH = $previous }
    Write-Host "Compiled Windows icon using $tool"
} finally { Pop-Location }
