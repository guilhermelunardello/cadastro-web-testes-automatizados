# Cadastro Web com Testes Automatizados

Um sistema de cadastro completo e o processo que garante a qualidade dele: **32 testes de ponta a ponta com Playwright**, acompanhados em um painel no navegador.

## O sistema
Login, lista com pesquisa, inclusão, consulta/alteração e exclusão, com banco Firebird e instalador para Windows.

| Login | Lista |
|---|---|
| ![Tela de login](docs/login.png) | ![Lista de cadastros](docs/lista.png) |

**Tecnologias:** C# (.NET Framework), HTML e CSS, Firebird, Playwright e Node.js.

## O processo de testes
1. Cada execução compila o sistema e cria um banco vazio, separado do banco em uso.
2. O Playwright abre o sistema no navegador e percorre os cenários, um após o outro.
3. O painel mostra o andamento e o resultado, em verde ou vermelho.
4. Quando há falha, o painel exibe o erro e o relatório traz a imagem da tela.

![Painel de testes](docs/painel-testes.png)

| Área | O que é verificado |
|---|---|
| Primeiro acesso | criação do usuário, campos vazios, senhas diferentes |
| Login | senha errada, usuário inexistente, sair, acesso sem login |
| Inclusão | gravar, cancelar, código repetido ou inválido, limites de tamanho |
| Pesquisa | por código, por nome, sem resultado |
| Alteração | consultar, gravar, cancelar, código bloqueado |
| Exclusão | cancelar e confirmar |
| Segurança | envio vindo de outro site, HTML digitado em um campo |

## Como executar
Requisitos: Windows com .NET Framework 4.5.2 ou superior, servidor Firebird (porta 3050) e, para os testes, Node.js e Microsoft Edge.

Gerar o instalador (`saida\InstalarCadastro.exe`):
```powershell
.\compilar.ps1
```
Depois de instalar, abra o atalho **Sistema de Cadastro** (`http://localhost:8095`). O banco é apontado no `wtsdatasources.ini` da pasta instalada.

> O arquivo de exemplo usa o usuário e a senha padrão do Firebird. Troque em um ambiente real.

Preparar os testes (uma vez):
```powershell
npm install --prefix testes
```
Rodar pelo terminal com `.\testes\testar.ps1`, ou abrir o painel (`http://localhost:8097`) com `.\testes\iniciar-painel.cmd`.

## Componente de terceiros
`lib\FirebirdSql.Data.FirebirdClient.dll` é o driver Firebird para .NET 7.5.0 (NuGet), sob a licença IDPL.
