$ErrorActionPreference = "Stop"

Write-Host "Publishing standalone BitSync.exe (no terminal window)..." -ForegroundColor Cyan
dotnet publish "$PSScriptRoot\BitSync.csproj" -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -p:EnableCompressionInSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:DebugType=none -p:DebugSymbols=false -o "$PSScriptRoot\dist"

$exePath = Join-Path $PSScriptRoot "dist\BitSync.exe"
if (Test-Path $exePath) {
    Write-Host "`nDone! Standalone app created at:" -ForegroundColor Green
    Write-Host "  $exePath" -ForegroundColor White

    $desktopShortcut = Join-Path ([Environment]::GetFolderPath("Desktop")) "BitSync.lnk"
    $wsh = New-Object -ComObject WScript.Shell
    $shortcut = $wsh.CreateShortcut($desktopShortcut)
    $shortcut.TargetPath = $exePath
    $shortcut.WorkingDirectory = Split-Path $exePath
    $shortcut.Description = "BitSync - Apple Music Automatic Sample Rate & Bit Depth Switcher"
    $shortcut.Save()

    Write-Host "Desktop shortcut created: $desktopShortcut" -ForegroundColor Green
    Write-Host "You can now close PowerShell and double-click BitSync on your Desktop!" -ForegroundColor Cyan
}
