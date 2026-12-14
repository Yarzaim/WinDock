# Rebuilds WinDock.exe from WinDock.cs using the .NET Framework compiler.
# Run from this folder:  powershell -ExecutionPolicy Bypass -File build.ps1

$csc = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\csc.exe'
$wrt = 'C:\Windows\Microsoft.NET\Framework64\v4.0.30319\System.Runtime.WindowsRuntime.dll'
Add-Type -AssemblyName UIAutomationClient
Add-Type -AssemblyName UIAutomationTypes
$uiaClient = [System.Windows.Automation.AutomationElement].Assembly.Location
$uiaTypes = [System.Windows.Automation.ControlType].Assembly.Location
$here = Split-Path -Parent $MyInvocation.MyCommand.Path

& $csc /nologo /target:winexe /platform:anycpu /out:"$here\WinDock.exe" `
    /r:System.dll /r:System.Core.dll /r:System.Drawing.dll /r:System.Windows.Forms.dll /r:"$wrt" /r:"$uiaClient" /r:"$uiaTypes" `
    "$here\WinDock.cs"

if ($LASTEXITCODE -eq 0) { "built: $here\WinDock.exe" } else { "build failed ($LASTEXITCODE)" }
