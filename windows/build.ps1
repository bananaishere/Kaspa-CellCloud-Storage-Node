param(
    [Parameter(Mandatory)] [string]$InnoCompiler,
    [string]$NodeExe = (Get-Command node.exe).Source,
    [string]$CaddyExe = (Get-Command caddy.exe).Source,
    [Parameter(Mandatory)] [string]$NodeLicense,
    [string]$CaddyLicense = (Join-Path (Split-Path $CaddyExe) 'LICENSE'),
    [string]$MailKit
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$build = Join-Path $root '.local/windows-build-repro'
if (Test-Path -LiteralPath $build) { Remove-Item -LiteralPath $build -Recurse -Force }
$payload = (New-Item -ItemType Directory (Join-Path $build 'payload') -Force).FullName
$app = (New-Item -ItemType Directory (Join-Path $payload 'app')).FullName
$runtime = (New-Item -ItemType Directory (Join-Path $payload 'runtime')).FullName

$nodeInfo = "$(& $NodeExe -p 'process.platform') $(& $NodeExe -p 'process.arch') $(& $NodeExe -p 'process.versions.node.split(String.fromCharCode(46))[0]')"
if ($nodeInfo -ne 'win32 x64 24') { throw 'Use Node.js 24 for Windows x64.' }
Copy-Item -LiteralPath $NodeExe -Destination (Join-Path $runtime 'node.exe')
Copy-Item -LiteralPath $CaddyExe -Destination (Join-Path $runtime 'caddy.exe')
Copy-Item -LiteralPath $NodeLicense -Destination (Join-Path $runtime 'node-LICENSE.txt')
Copy-Item -LiteralPath $CaddyLicense -Destination (Join-Path $runtime 'caddy-LICENSE.txt')
foreach ($entry in 'lab','peer','protocol','scripts','src','vendor','viewer','package.json','pnpm-lock.yaml','LICENSE') {
    Copy-Item -LiteralPath (Join-Path $root $entry) -Destination $app -Recurse
}
$helper = (New-Item -ItemType Directory (Join-Path $app 'windows')).FullName
Copy-Item -LiteralPath (Join-Path $PSScriptRoot 'operator.mjs'),(Join-Path $PSScriptRoot 'mail.mjs'),(Join-Path $PSScriptRoot 'public-settings.mjs') -Destination $helper

if (!$MailKit) {
    $MailKit = Join-Path $build 'kasmail-operator-0.1.0.zip'
    Invoke-WebRequest -UseBasicParsing -Uri 'https://github.com/bananaishere/Kaspa-CellCloud-Storage-Node/releases/download/kasmail-operator-v0.1.0/kasmail-operator-0.1.0.zip' -OutFile $MailKit
}
$mailHash = '398f76207a82c62d081653ad0ed08e76501c0421d7458a9e0ade2b709d6d7bf9'
if ((Get-FileHash -LiteralPath $MailKit).Hash -ne $mailHash) { throw 'The k@sMail kit does not match the reviewed Testnet package.' }
$mailStage = Join-Path $build 'mail-kit-source'
$mailDirectory = Join-Path $app 'mail-kit'
Expand-Archive -LiteralPath $MailKit -DestinationPath $mailStage
Copy-Item -LiteralPath (Join-Path $mailStage 'kasmail-operator') -Destination $mailDirectory -Recurse
& npm.cmd --prefix $mailDirectory ci --omit=dev --ignore-scripts --no-audit --no-fund
if ($LASTEXITCODE -ne 0) { throw 'Could not install the locked k@sMail dependencies.' }

& pnpm.cmd --dir $app install --prod --frozen-lockfile --ignore-scripts --config.node-linker=hoisted
if ($LASTEXITCODE -ne 0) { throw 'Could not install the locked runtime dependencies.' }
foreach ($modules in @((Join-Path $app 'node_modules'), (Join-Path $app 'mail-kit\node_modules'))) {
    Remove-Item -LiteralPath (Join-Path $modules '.bin') -Recurse -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $modules '.modules.yaml') -Force -ErrorAction SilentlyContinue
    Remove-Item -LiteralPath (Join-Path $modules '.pnpm-workspace-state-v1.json') -Force -ErrorAction SilentlyContinue
}
if (Get-ChildItem -LiteralPath $app -Recurse -Attributes ReparsePoint) { throw 'Packaging requires real files rather than junctions or links.' }

$compiler = Join-Path $env:WINDIR 'Microsoft.NET/Framework64/v4.0.30319/csc.exe'
$desktop = Join-Path $payload 'CellCloudNode.exe'
$logo = Join-Path $PSScriptRoot 'assets/kaspa.png'
& $compiler /nologo /target:winexe /platform:x64 /reference:System.Web.Extensions.dll "/win32manifest:$PSScriptRoot/app.manifest" "/resource:$logo,CellCloud.NodeIcon.png" "/out:$desktop" (Join-Path $PSScriptRoot 'NodeWindow.cs')
if ($LASTEXITCODE -ne 0) { throw 'Could not compile the desktop assistant.' }
& $NodeExe (Join-Path $PSScriptRoot 'normalize-pe.mjs') $desktop
if ($LASTEXITCODE -ne 0) { throw 'Could not normalize the desktop executable.' }

& $NodeExe (Join-Path $PSScriptRoot 'smoke.mjs') $payload $build
if ($LASTEXITCODE -ne 0) { throw 'The standalone payload failed its private node check.' }

$sourceCommit = (& git -C $root rev-parse HEAD).Trim()
$appVersion = ((Select-String -LiteralPath (Join-Path $PSScriptRoot 'installer.iss') -Pattern '^AppVersion=(.+)$').Matches[0].Groups[1].Value).Trim()
if ($appVersion -notmatch '^(0\.2\.0-testnet\.)(\d+)$') { throw 'Unexpected installer version.' }
$buildNumber = [int]$Matches[2]
$buildInfo = [ordered]@{ release = "windows-testnet.$buildNumber"; appVersion = $appVersion; build = $buildNumber; sourceCommit = $sourceCommit } | ConvertTo-Json
Set-Content -LiteralPath (Join-Path $payload 'build.json') -Encoding utf8 -Value $buildInfo
$epoch = [DateTimeOffset]::FromUnixTimeSeconds([long]((& git -C $root show -s --format=%ct HEAD).Trim())).UtcDateTime
& $NodeExe (Join-Path $PSScriptRoot 'payload.mjs') create --root $payload --source-commit $sourceCommit
if ($LASTEXITCODE -ne 0) { throw 'Could not create the payload manifest.' }
& $NodeExe (Join-Path $PSScriptRoot 'payload.mjs') verify --root $payload
if ($LASTEXITCODE -ne 0) { throw 'The payload manifest does not match the staged files.' }
$payloadManifest = Join-Path $build 'CellCloud-Node-Payload.json'
Copy-Item -LiteralPath (Join-Path $payload 'PAYLOAD_MANIFEST.json') -Destination $payloadManifest
Get-ChildItem -LiteralPath $payload -Recurse -File | ForEach-Object { $_.LastWriteTimeUtc = $epoch }
Get-ChildItem -LiteralPath $payload -Recurse -Directory | ForEach-Object { $_.LastWriteTimeUtc = $epoch }
(Get-Item -LiteralPath $payload).LastWriteTimeUtc = $epoch

& $InnoCompiler /Q "/DPayloadDir=$payload" "/O$build" (Join-Path $PSScriptRoot 'installer.iss')
if ($LASTEXITCODE -ne 0) { throw 'Could not compile the installer.' }
$installer = Join-Path $build 'CellCloud-Node-Testnet-Windows-x64.exe'
$hash = (Get-FileHash -LiteralPath $installer).Hash.ToLowerInvariant()
Set-Content -LiteralPath ($installer + '.sha256') -Encoding ascii -Value "$hash  CellCloud-Node-Testnet-Windows-x64.exe"
$provenance = Join-Path $build 'CellCloud-Node-Provenance.json'
& $NodeExe (Join-Path $root 'scripts/provenance.mjs') create --installer $installer --out $provenance
if ($LASTEXITCODE -ne 0) { throw 'Could not create the provenance record.' }
Write-Output $payloadManifest
Write-Output $provenance
Write-Output $installer
