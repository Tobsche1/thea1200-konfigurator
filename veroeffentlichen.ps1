# Baut die EXE und veröffentlicht sie als GitHub-Release.
param([Parameter(Mandatory)][ValidatePattern('^\d+\.\d+\.\d+$')][string]$Version,[Parameter(Mandatory)][string]$Neues)
$ErrorActionPreference='Stop'
Set-Location $PSScriptRoot
if (git status --porcelain) { throw 'Es gibt noch nicht committete Änderungen.' }
git fetch -q origin; if ((git rev-parse HEAD) -ne (git rev-parse origin/main)) { throw 'Der Stand ist nicht auf GitHub. Zuerst pushen.' }
dotnet build app/Konfigurator.csproj -c Release -v q -nologo -t:Rebuild "-p:Version=$Version"
if ($LASTEXITCODE) { throw 'Bauen fehlgeschlagen.' }
New-Item -ItemType Directory -Force ausgabe | Out-Null
$exe="$PSScriptRoot\ausgabe\THEA1200-Konfigurator.exe"
Copy-Item app/bin/Release/net48/THEA1200-Konfigurator.exe $exe -Force
$j=[ordered]@{version=$Version;sha256=(Get-FileHash $exe -Algorithm SHA256).Hash.ToLower();neues=$Neues}|ConvertTo-Json
[IO.File]::WriteAllText("$PSScriptRoot\ausgabe\version.json",$j)
[IO.File]::WriteAllText("$PSScriptRoot\ausgabe\neues.txt",$Neues)
gh release create "v$Version" $exe ausgabe/version.json --repo Tobsche1/thea1200-konfigurator --target main --title "Version $Version" --notes-file ausgabe/neues.txt
if ($LASTEXITCODE) { throw 'Veröffentlichen fehlgeschlagen.' }
