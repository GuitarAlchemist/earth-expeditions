# Cross-platform GitHub Actions CPU gate. No compiler is checked into source.
$ErrorActionPreference = 'Stop'
$PSNativeCommandUseErrorActionPreference = $false
function Invoke-Dotnet {
    param([string[]]$Arguments)
    & dotnet @Arguments
    if ($LASTEXITCODE -ne 0) { throw "dotnet failed ($LASTEXITCODE)" }
}
function Expect-Refusal {
    param([string]$Dll,[string]$Expected,[string[]]$Arguments,[int]$ExpectedExit=2)
    $output = & dotnet $Dll @Arguments 2>&1
    $exit = $LASTEXITCODE
    $output | Write-Host
    if ($exit -ne $ExpectedExit -or ($output -join ' ') -notlike "*$Expected*") {
        throw "Expected refusal ($Expected), received exit $exit"
    }
}
$tag = '2026.12'
if ($IsWindows) {
    $asset = "slang-$tag-windows-x86_64.zip"
    $sha = '6a2f63174bac4edb994b196f18024c27c4900395fd955b876ecd7a0492347dec'
} elseif ($IsLinux) {
    $asset = "slang-$tag-linux-x86_64-glibc-2.28.tar.gz"
    $sha = 'f3a82a89dda3532f57ab424ddae3bb6408d4d051b6daa2de52b056817d5967e1'
} else { throw 'This CI gate provisions Windows and Linux x86-64 only.' }
$root = Join-Path ([IO.Path]::GetTempPath()) ("earth-slang-ci-" + [Guid]::NewGuid().ToString('N'))
$null = New-Item -ItemType Directory -Path $root
$archive = Join-Path $root $asset
Invoke-WebRequest -Uri "https://github.com/shader-slang/slang/releases/download/v$tag/$asset" -OutFile $archive
if ((Get-FileHash -LiteralPath $archive -Algorithm SHA256).Hash.ToLowerInvariant() -ne $sha) { throw 'Official compiler archive SHA-256 mismatch.' }
$tool = Join-Path $root 'compiler'
$null = New-Item -ItemType Directory -Path $tool
if ($IsWindows) { Expand-Archive -LiteralPath $archive -DestinationPath $tool }
else { & tar -xzf $archive -C $tool; if ($LASTEXITCODE -ne 0) { throw 'Compiler extraction failed.' } }
$executables = @(Get-ChildItem -LiteralPath $tool -Recurse -File -Filter $(if($IsWindows){'slangc.exe'}else{'slangc'}))
if ($executables.Count -ne 1) { throw 'Expected exactly one official slangc executable.' }
$slangc = $executables[0].FullName
if ($IsLinux) { & chmod +x $slangc; if ($LASTEXITCODE -ne 0) { throw 'Cannot make slangc executable.' } }
Invoke-Dotnet -Arguments @('run','--project','tools/slang','-c','Release','--','--slangc',$slangc,'--shaders','src/EarthExpeditions/shaders')
Invoke-Dotnet -Arguments @('build','src/EarthExpeditions','-c','Release')
Invoke-Dotnet -Arguments @('run','--project','src/EarthExpeditions','-c','Release','--no-build','--','--shader-runtime-check')
Invoke-Dotnet -Arguments @('run','--project','src/EarthExpeditions','-c','Release','--no-build','--','--shader-check')
Invoke-Dotnet -Arguments @('run','--project','tools/qa','-c','Release','--','--shader-pair-self-check')
Invoke-Dotnet -Arguments @('run','--project','tools/qa','-c','Release','--no-build','--','--weather-pair-self-check')
Invoke-Dotnet -Arguments @('run','--project','src/EarthExpeditions','-c','Release','--no-build','--','--shaders','glsl','--shader-module-receipt',(Join-Path $root 'glsl-modules.json'))
Invoke-Dotnet -Arguments @('run','--project','src/EarthExpeditions','-c','Release','--no-build','--','--shader-module-receipt',(Join-Path $root 'slang-modules.json'))
$gp=Get-Content -LiteralPath (Join-Path $root 'glsl-modules.json') -Raw | ConvertFrom-Json
$sp=Get-Content -LiteralPath (Join-Path $root 'slang-modules.json') -Raw | ConvertFrom-Json
if($gp.Backend -ne 'glsl' -or $sp.Backend -ne 'slang' -or $gp.AssemblySha -ne $sp.AssemblySha -or (($gp.ShaderSha | ConvertTo-Json -Compress) -eq ($sp.ShaderSha | ConvertTo-Json -Compress))){throw 'Independent module pins do not identify distinct backends.'}

Invoke-Dotnet -Arguments @('run','--project','src/EarthExpeditions','-c','Release','--no-build','--','--check')
$publish = Join-Path $root 'publish'
Invoke-Dotnet -Arguments @('publish','src/EarthExpeditions','-c','Release','--no-restore','-o',$publish)
$shaderRoot = Join-Path $publish 'shaders'
$oracle = @(Get-ChildItem -LiteralPath $shaderRoot -File | Where-Object Extension -In '.vert','.frag','.glsl')
if ($oracle.Count -ne 0) { throw 'Clean publish unexpectedly includes GLSL oracle.' }
$dll = Join-Path $publish 'EarthExpeditions.dll'
Invoke-Dotnet -Arguments @($dll,'--shader-runtime-check')
# No default fallback is possible in this clean Slang-only distribution.
Expect-Refusal $dll 'arbre.frag' @('--shader-runtime-check','--shaders','glsl')
$module = Join-Path $shaderRoot 'slang/spv/relief.vert.spv'
$quarantine = Join-Path $root 'quarantined-relief.vert.spv'
Move-Item -LiteralPath $module -Destination $quarantine
Expect-Refusal $dll 'missing or unexpected compiled module' @('--shader-runtime-check')
Move-Item -LiteralPath $quarantine -Destination $module
$source = Join-Path $shaderRoot 'slang/relief.slang'
$before = [IO.File]::ReadAllBytes($source)
[IO.File]::AppendAllText($source,"\n// stale test")
Expect-Refusal $dll 'has changed since the Slang shaders were built' @('--shader-runtime-check')
[IO.File]::WriteAllBytes($source,$before)
Invoke-Dotnet -Arguments @($dll,'--shader-runtime-check')
Write-Host 'PASS: clean Slang-only publish, exact 21 runtime modules, missing module/stale source/explicit absent GLSL refusals. No graphics card or image tested.'
