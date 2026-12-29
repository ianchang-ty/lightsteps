$ErrorActionPreference='Stop'
Push-Location $PSScriptRoot
try{
    & .\build.ps1 -Test
    New-Item -ItemType Directory -Path Tests -Force | Out-Null
    Copy-Item -LiteralPath Resources -Destination Tests -Recurse -Force
    & .\Check.exe @args
    if($LASTEXITCODE){throw "Tests failed"}
}finally{Pop-Location}
