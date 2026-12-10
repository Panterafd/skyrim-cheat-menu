$ErrorActionPreference = "Stop"

$csc = "C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
if (-not (Test-Path $csc)) {
    Write-Error "64-bit C# compiler not found at $csc"
    exit 1
}

Push-Location $PSScriptRoot
try {
    & $csc `
        /nologo `
        /target:winexe `
        /platform:x64 `
        /optimize+ `
        /codepage:65001 `
        /out:SkyrimTrainer_v5.exe `
        /r:System.dll `
        /r:System.Drawing.dll `
        /r:System.Windows.Forms.dll `
        /r:System.Core.dll `
        src\SkyrimData.cs `
        src\SkyrimMemory.cs `
        src\MainThreadHook.cs `
        src\MemoryScanner.cs `
        src\MainForm.cs `
        src\Program.cs

    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }

    Write-Host "Build succeeded: $(Join-Path $PSScriptRoot 'SkyrimTrainer_v5.exe')"
}
finally {
    Pop-Location
}
