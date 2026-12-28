# Compila, cria um banco vazio em testes\.execucao e roda os testes Playwright.
# Uso: .\testar.ps1            (ou .\testar.ps1 --headed para ver o navegador)
$ErrorActionPreference = 'Stop'
$testes = $PSScriptRoot
$raiz = Split-Path $testes
$exec = "$testes\.execucao"

& "$raiz\compilar.ps1" | Out-Null

if (Test-Path $exec) { Remove-Item $exec -Recurse -Force }
New-Item -ItemType Directory $exec | Out-Null
Copy-Item "$raiz\saida\Cadastro.exe", "$raiz\saida\FirebirdSql.Data.FirebirdClient.dll" $exec
@"
[DataSources]
CADASTRO=localhost:$exec\dados\teste.fdb

[Firebird]
Usuario=SYSDBA
Senha=masterkey

[Web]
Porta=8096
"@ | Set-Content "$exec\wtsdatasources.ini" -Encoding Default

# Usa o Playwright desta pasta (npm install) ou a pasta node_modules indicada em modulos.local.txt.
$outro = if (Test-Path "$testes\modulos.local.txt") { (Get-Content "$testes\modulos.local.txt" -TotalCount 1).Trim() }
$modulos = "$testes\node_modules", $outro |
    Where-Object { $_ -and (Test-Path "$_\@playwright\test\cli.js") } | Select-Object -First 1
if (-not $modulos) { throw 'Playwright não encontrado. Rode "npm install" na pasta testes.' }
$env:NODE_PATH = $modulos
node "$modulos\@playwright\test\cli.js" test -c "$testes\playwright.config.js" @args
exit $LASTEXITCODE
