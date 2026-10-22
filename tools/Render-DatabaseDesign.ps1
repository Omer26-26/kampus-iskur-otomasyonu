param([string]$PythonPath)
$ErrorActionPreference='Stop'
if([string]::IsNullOrWhiteSpace($PythonPath)){
    $bundledPython=Join-Path $env:USERPROFILE '.cache/codex-runtimes/codex-primary-runtime/dependencies/python/python.exe'
    if(Test-Path -LiteralPath $bundledPython -PathType Leaf){$PythonPath=$bundledPython}
    else{
        $pythonCommand=Get-Command python3,python -CommandType Application -ErrorAction SilentlyContinue | Where-Object Source -NotLike '*WindowsApps*' | Select-Object -First 1
        if(!$pythonCommand){throw 'Python 3 bulunamadı. -PythonPath ile kurulu Python yürütücüsünü belirtiniz.'}
        $PythonPath=$pythonCommand.Source
    }
}
& $PythonPath (Join-Path $PSScriptRoot 'Render-DatabaseEr.py')
if($LASTEXITCODE -ne 0){throw 'ER görseli üretilemedi.'}
