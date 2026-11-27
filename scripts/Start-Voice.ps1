$ErrorActionPreference='Stop'
$ready=Get-Content (Join-Path $PSScriptRoot 'ready-0.3.0.json') -Raw | ConvertFrom-Json
$runtime=Join-Path $PSScriptRoot $ready.runtimeFolder
Set-Location -LiteralPath $runtime
$env:PYTHONUTF8='1';$env:PYTHONIOENCODING='utf-8';$env:HF_HUB_DISABLE_TELEMETRY='1'
$env:HF_HOME=Join-Path $PSScriptRoot 'cache/huggingface'
$env:PATH="$runtime\runtime;$runtime\runtime\Scripts;$runtime\runtime\Lib\site-packages\torch\lib;$runtime;"+$env:PATH
& "$runtime/runtime/python.exe" -u api_v2_ex.py -a 127.0.0.1 -p 9880 *> (Join-Path $PSScriptRoot 'voice-service.log')
exit $LASTEXITCODE
