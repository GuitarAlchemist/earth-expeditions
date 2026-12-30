# Takes the official BRUTAL logo from its owner's repository, at a fixed revision, and checks it.
$ErrorActionPreference = 'Stop'
$sha = '59768c2ab60fc835af29b1d686e5a76604e959fb4e84adf2bfb7fd26e7355d0c'
$to = Join-Path $PSScriptRoot '..\src\EarthExpeditions\branding\LOGO_BRUTAL_WHT.png'
Invoke-WebRequest -UseBasicParsing -OutFile "$to.part" 'https://raw.githubusercontent.com/ahwootech/brutal-branding/5d38373a24fed6f8afcc8bc803c96b6163ddf4b4/LOGO_BRUTAL_WHT.png'
if ((Get-FileHash "$to.part" -Algorithm SHA256).Hash -ne $sha) { Remove-Item "$to.part"; throw 'The logo is not the expected file' }
Move-Item -Force "$to.part" $to
