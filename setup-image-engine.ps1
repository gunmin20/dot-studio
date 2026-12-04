$ErrorActionPreference = 'Stop'
$runtime = Join-Path $PSScriptRoot 'runtime'
$pythonDir = Join-Path $runtime 'python'
$pythonExe = Join-Path $pythonDir 'python.exe'
New-Item -ItemType Directory -Force $pythonDir | Out-Null
if (!(Test-Path $pythonExe)) {
    $archive = Join-Path $runtime 'python.zip'
    Invoke-WebRequest 'https://www.python.org/ftp/python/3.11.9/python-3.11.9-embed-amd64.zip' -OutFile $archive
    Expand-Archive -LiteralPath $archive -DestinationPath $pythonDir -Force
}
"python311.zip`n.`nLib/site-packages`nimport site" | Set-Content (Join-Path $pythonDir 'python311._pth') -Encoding ascii
if (!(Test-Path (Join-Path $pythonDir 'Lib/site-packages/pip'))) {
    $bootstrap = Join-Path $runtime 'get-pip.py'
    Invoke-WebRequest 'https://bootstrap.pypa.io/get-pip.py' -OutFile $bootstrap
    & $pythonExe $bootstrap --no-warn-script-location
    if ($LASTEXITCODE -ne 0) { throw 'pip installation failed' }
}
& $pythonExe -m pip install --no-warn-script-location torch==2.8.0 torchvision==0.23.0 --index-url https://download.pytorch.org/whl/cu128
if ($LASTEXITCODE -ne 0) { throw 'PyTorch installation failed' }
& $pythonExe -m pip install --no-warn-script-location diffusers==0.35.1 transformers==4.57.1 accelerate==1.11.0 Pillow==12.0.0 safetensors==0.6.2
if ($LASTEXITCODE -ne 0) { throw 'Image engine installation failed' }
& $pythonExe (Join-Path $PSScriptRoot 'image-engine.py') --download
if ($LASTEXITCODE -ne 0) { throw 'Model download failed' }
Write-Output 'Local image engine ready.'
