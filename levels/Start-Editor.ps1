$ErrorActionPreference = 'Stop'
$editorRoot = $PSScriptRoot
$editorUrl = 'http://127.0.0.1:8765/'
function Test-Editor {
    try {
        $response = Invoke-WebRequest -Uri ($editorUrl + 'core.js') -UseBasicParsing -TimeoutSec 2
        return $response.StatusCode -eq 200 -and $response.Content.Contains('LevelCore')
    } catch { return $false }
}
if (-not (Test-Editor)) {
    $editorPython = Get-Command python.exe -ErrorAction SilentlyContinue
    if (-not $editorPython) {
        Start-Process -FilePath (Join-Path $editorRoot 'index.html')
        exit 0
    }
    Start-Process -FilePath $editorPython.Source -ArgumentList @('"' + (Join-Path $editorRoot 'server.py') + '"', '--no-browser') -WorkingDirectory $editorRoot -WindowStyle Hidden
    $editorReady = $false
    for ($editorAttempt = 0; $editorAttempt -lt 15; $editorAttempt++) {
        if (Test-Editor) { $editorReady = $true; break }
        Start-Sleep -Milliseconds 300
    }
    if (-not $editorReady) {
        Start-Process -FilePath (Join-Path $editorRoot 'index.html')
        exit 0
    }
}
Start-Process -FilePath $editorUrl
