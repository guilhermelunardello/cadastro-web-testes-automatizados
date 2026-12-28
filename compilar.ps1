# Gera saida\Cadastro.exe e saida\InstalarCadastro.exe com o compilador do .NET Framework.
$ErrorActionPreference = 'Stop'
$raiz = $PSScriptRoot
$fontes = "$raiz\fontes"
$saida = "$raiz\saida"
$dll = "$raiz\lib\FirebirdSql.Data.FirebirdClient.dll"
$csc = "$env:WINDIR\Microsoft.NET\Framework64\v4.0.30319\csc.exe"
$refs = '/r:System.dll', '/r:System.Data.dll', '/r:System.Drawing.dll', '/r:System.Windows.Forms.dll', '/r:System.Xml.dll'

New-Item -ItemType Directory -Force $saida | Out-Null

& $csc /nologo /codepage:65001 /target:winexe "/out:$saida\Cadastro.exe" $refs "/r:$dll" `
    "$fontes\Programa.cs" "$fontes\Banco.cs" "$fontes\Servidor.cs" "$fontes\Tema.cs"
if ($LASTEXITCODE) { throw 'Falha ao compilar o sistema.' }
Copy-Item $dll, "$fontes\wtsdatasources.ini" $saida -Force

& $csc /nologo /codepage:65001 /target:winexe "/out:$saida\InstalarCadastro.exe" $refs `
    "/resource:$saida\Cadastro.exe,Cadastro.exe" `
    "/resource:$dll,FirebirdSql.Data.FirebirdClient.dll" `
    "/resource:$fontes\wtsdatasources.ini,wtsdatasources.ini" `
    "$fontes\Instalador.cs" "$fontes\Tema.cs" "$fontes\Banco.cs" "/r:$dll"
if ($LASTEXITCODE) { throw 'Falha ao compilar o instalador.' }

Get-ChildItem $saida | Select-Object Name, Length
