# Sistema de Cadastro

Cadastro (código, nome e descrição) com login, em C# com telas web e banco Firebird.

## Requisitos
- Windows com .NET Framework 4.5.2 ou superior
- Servidor Firebird (testado com a porta 3050)
- Para os testes: Node.js e Microsoft Edge

## Compilar
```powershell
.\compilar.ps1
```
Gera `saida\InstalarCadastro.exe`.

## Usar
Instale, abra o atalho **Sistema de Cadastro** e acesse `http://localhost:8095`.
O banco é apontado no `wtsdatasources.ini` da pasta instalada.

> O arquivo de exemplo usa o usuário e a senha padrão do Firebird. Troque em um ambiente real.

## Testes (Playwright)
Na primeira vez:
```powershell
npm install --prefix testes
```
Depois, `.\testes\testar.ps1` no terminal, ou `.\testes\iniciar-painel.cmd` para o painel em `http://localhost:8097`.

## Componente de terceiros
`lib\FirebirdSql.Data.FirebirdClient.dll` é o driver Firebird para .NET 7.5.0 (NuGet), sob a licença IDPL.
