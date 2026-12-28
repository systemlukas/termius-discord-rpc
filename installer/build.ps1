# Builds dist\TermiusRPC-Setup.exe. Needs the .NET 10 SDK or newer.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
if (Test-Path "$root\bin\setup") { Remove-Item "$root\bin\setup" -Recurse -Force }
dotnet publish "$root\src\TermiusRPC.csproj" -c Release -r win-x64 --self-contained true -o "$root\bin\setup" -p:DebugType=none
if ($LASTEXITCODE) { throw 'publish failed' }
$inno = "$root\bin\inno"
if (-not (Test-Path "$inno\tools\ISCC.exe")) {
  [Net.ServicePointManager]::SecurityProtocol = 'Tls12'
  Invoke-WebRequest 'https://www.nuget.org/api/v2/package/Tools.InnoSetup/6.4.3' -OutFile "$root\bin\inno.zip" -UseBasicParsing
  Expand-Archive "$root\bin\inno.zip" $inno -Force
}
& "$inno\tools\ISCC.exe" /Qp "$PSScriptRoot\setup.iss"
if ($LASTEXITCODE) { throw 'installer failed' }
