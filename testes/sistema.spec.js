const { test, expect } = require('@playwright/test');

// Começa com banco vazio (testar.ps1 apaga e recria). Em série: cada bloco usa o estado do anterior.
test.describe.configure({ mode: 'serial' });

const USUARIO = 'teste1';
const SENHA = 'abc123';

async function entrar(page, usuario = USUARIO, senha = SENHA) {
  await page.goto('/login');
  await page.getByLabel('Usuário').fill(usuario);
  await page.getByLabel('Senha').fill(senha);
  await page.getByRole('button', { name: 'Entrar' }).click();
}

async function incluir(page, codigo, nome, descricao = '') {
  await page.goto('/incluir');
  await page.getByLabel('Código').fill(codigo);
  await page.getByLabel('Nome').fill(nome);
  await page.getByLabel('Descrição').fill(descricao);
  await page.getByRole('button', { name: 'Salvar' }).click();
}

const linhas = (page) => page.locator('tbody tr');
const linha = (page, codigo) => linhas(page).filter({ has: page.getByRole('cell', { name: codigo, exact: true }) });
const alerta = (page) => page.getByRole('alert');
const titulo = (page) => page.getByRole('heading', { level: 1 });

test.describe('primeiro acesso', () => {
  test('pede para criar o usuário', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveURL('/login');
    await expect(titulo(page)).toHaveText('Criar usuário');
  });

  test('recusa campos vazios', async ({ page }) => {
    await page.goto('/login');
    await page.getByRole('button', { name: 'Criar e entrar' }).click();
    await expect(alerta(page)).toHaveText('Informe o usuário e a senha.');
  });

  test('recusa senhas diferentes', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Usuário').fill(USUARIO);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA);
    await page.getByLabel('Confirme a senha').fill('abc124');
    await page.getByRole('button', { name: 'Criar e entrar' }).click();
    await expect(alerta(page)).toHaveText('As senhas não conferem.');
  });

  test('cria o usuário com letras e números e entra', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Usuário').fill(USUARIO);
    await page.getByLabel('Senha', { exact: true }).fill(SENHA);
    await page.getByLabel('Confirme a senha').fill(SENHA);
    await page.getByRole('button', { name: 'Criar e entrar' }).click();
    await expect(titulo(page)).toHaveText('Lista de cadastros');
    await expect(linhas(page)).toHaveText(['Nenhum registro encontrado.']);
  });
});

test.describe('login e acesso', () => {
  test('entra sem diferenciar maiúsculas no usuário', async ({ page }) => {
    await entrar(page, 'TeStE1');
    await expect(titulo(page)).toHaveText('Lista de cadastros');
  });

  test('recusa senha errada', async ({ page }) => {
    await entrar(page, USUARIO, 'abc999');
    await expect(alerta(page)).toHaveText('Usuário ou senha inválidos.');
    await expect(page.getByLabel('Senha')).toHaveValue('');
  });

  test('recusa usuário inexistente', async ({ page }) => {
    await entrar(page, 'outro', SENHA);
    await expect(alerta(page)).toHaveText('Usuário ou senha inválidos.');
  });

  test('sair encerra a sessão', async ({ page }) => {
    await entrar(page);
    await page.getByRole('button', { name: 'Sair' }).click();
    await expect(titulo(page)).toHaveText('Login');
    await page.goto('/incluir');
    await expect(page).toHaveURL('/login');
  });

  test('sem login, envio direto não grava nem exclui', async ({ request }) => {
    const r = await request.post('/incluir', { form: { codigo: 'X1', nome: 'Invasor' }, maxRedirects: 0 });
    expect(r.status()).toBe(303);
    expect(r.headers().location).toBe('/login');
  });

  test('recusa formulário vindo de outro site', async ({ page }) => {
    await entrar(page);
    const r = await page.request.post('/incluir', {
      form: { codigo: 'X2', nome: 'Invasor' },
      headers: { Origin: 'http://outro.example' },
    });
    expect(r.status()).toBe(403);
    await page.goto('/');
    await expect(linhas(page)).toHaveText(['Nenhum registro encontrado.']);
  });
});

test.describe('inclusão', () => {
  test.beforeEach(async ({ page }) => entrar(page));

  test('botão Incluir abre a tela e Cancelar não grava', async ({ page }) => {
    await page.getByRole('link', { name: 'Incluir' }).click();
    await expect(titulo(page)).toHaveText('Incluir cadastro');
    await page.getByLabel('Código').fill('Z9');
    await page.getByRole('link', { name: 'Cancelar' }).click();
    await expect(linhas(page)).toHaveText(['Nenhum registro encontrado.']);
  });

  test('grava com código em maiúsculas', async ({ page }) => {
    await incluir(page, 'a001', 'Primeiro item', 'Descrição com acentuação');
    await expect(page.getByRole('status')).toHaveText('Registro salvo.');
    await expect(linha(page, 'A001')).toContainText('Primeiro item');
    await expect(linha(page, 'A001')).toContainText('Descrição com acentuação');
  });

  test('grava um segundo registro sem descrição', async ({ page }) => {
    await incluir(page, 'B2', 'Segundo item');
    await expect(linhas(page)).toHaveCount(2);
  });

  test('recusa código repetido e mantém o que foi digitado', async ({ page }) => {
    await incluir(page, 'A001', 'Repetido');
    await expect(alerta(page)).toHaveText('Já existe um registro com o código A001.');
    await expect(page.getByLabel('Nome')).toHaveValue('Repetido');
  });

  for (const codigo of ['', 'A-1', 'A 1', 'ÇÃO']) {
    test(`recusa código inválido "${codigo}"`, async ({ page }) => {
      await incluir(page, codigo, 'Qualquer');
      await expect(alerta(page)).toContainText('apenas letras');
    });
  }

  test('recusa nome em branco', async ({ page }) => {
    await incluir(page, 'C3', '   ');
    await expect(alerta(page)).toHaveText('Informe o nome.');
  });

  test('o servidor também limita o tamanho dos campos', async ({ page }) => {
    const enviar = async (form) => (await page.request.post('/incluir', { form })).text();
    expect(await enviar({ codigo: 'C'.repeat(21), nome: 'x' })).toContain('apenas letras');
    expect(await enviar({ codigo: 'C3', nome: 'x'.repeat(81) })).toContain('at&#233; 80');
    expect(await enviar({ codigo: 'C3', nome: 'x', descricao: 'x'.repeat(501) })).toContain('at&#233; 500');
    await page.goto('/');
    await expect(linhas(page)).toHaveCount(2);
  });
});

test.describe('pesquisa', () => {
  test.beforeEach(async ({ page }) => entrar(page));

  async function pesquisar(page, texto) {
    await page.getByRole('textbox', { name: 'Pesquisar por código ou nome' }).fill(texto);
    await page.getByRole('button', { name: 'Pesquisar' }).click();
  }

  test('por parte do código', async ({ page }) => {
    await pesquisar(page, 'a00');
    await expect(linhas(page)).toHaveCount(1);
    await expect(linha(page, 'A001')).toBeVisible();
  });

  test('por parte do nome', async ({ page }) => {
    await pesquisar(page, 'segundo');
    await expect(linhas(page)).toHaveCount(1);
    await expect(linha(page, 'B2')).toBeVisible();
  });

  test('sem resultado, e limpar volta a lista', async ({ page }) => {
    await pesquisar(page, 'nada disso');
    await expect(linhas(page)).toHaveText(['Nenhum registro encontrado.']);
    await pesquisar(page, '');
    await expect(linhas(page)).toHaveCount(2);
  });
});

test.describe('consulta e alteração', () => {
  test.beforeEach(async ({ page }) => entrar(page));

  const abrir = (page, codigo) => linha(page, codigo).getByRole('link', { name: 'Consultar / Alterar' }).click();

  test('mostra os dados e não deixa mudar o código', async ({ page }) => {
    await abrir(page, 'A001');
    await expect(page.getByLabel('Código')).toHaveValue('A001');
    await expect(page.getByLabel('Código')).not.toBeEditable();
    await expect(page.getByLabel('Nome')).toHaveValue('Primeiro item');
    await expect(page.getByLabel('Descrição')).toHaveValue('Descrição com acentuação');
  });

  test('grava a alteração', async ({ page }) => {
    await abrir(page, 'A001');
    await page.getByLabel('Nome').fill('Nome alterado');
    await page.getByLabel('Descrição').fill('linha 1\nlinha 2 é ç');
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(linha(page, 'A001')).toContainText('Nome alterado');
    await abrir(page, 'A001');
    await expect(page.getByLabel('Descrição')).toHaveValue('linha 1\nlinha 2 é ç');
  });

  test('Cancelar descarta a alteração', async ({ page }) => {
    await abrir(page, 'B2');
    await page.getByLabel('Nome').fill('Não gravar');
    await page.getByRole('link', { name: 'Cancelar' }).click();
    await expect(linha(page, 'B2')).toContainText('Segundo item');
  });

  test('recusa alteração com nome em branco', async ({ page }) => {
    await abrir(page, 'B2');
    await page.getByLabel('Nome').fill('');
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(alerta(page)).toHaveText('Informe o nome.');
  });

  test('código inexistente responde não encontrado', async ({ page }) => {
    const r = await page.goto('/editar?codigo=NAOEXISTE');
    expect(r.status()).toBe(404);
  });

  test('texto com HTML aparece como texto', async ({ page }) => {
    const texto = '<img src=x onerror="alert(1)"> & \'aspas\'';
    await abrir(page, 'B2');
    await page.getByLabel('Nome').fill(texto);
    await page.getByRole('button', { name: 'Salvar' }).click();
    await expect(linha(page, 'B2').getByRole('cell').nth(1)).toHaveText(texto);
    await expect(page.locator('tbody img')).toHaveCount(0);
  });
});

test.describe('exclusão', () => {
  test.beforeEach(async ({ page }) => entrar(page));

  test('cancelar a confirmação mantém o registro', async ({ page }) => {
    page.once('dialog', (d) => d.dismiss());
    await linha(page, 'B2').getByRole('button', { name: 'Excluir' }).click();
    await page.reload();
    await expect(linhas(page)).toHaveCount(2);
  });

  test('confirmar exclui só o registro escolhido', async ({ page }) => {
    let pergunta = '';
    page.once('dialog', (d) => {
      pergunta = d.message();
      return d.accept();
    });
    await linha(page, 'B2').getByRole('button', { name: 'Excluir' }).click();
    await expect(page.getByRole('status')).toHaveText('Registro excluído.');
    expect(pergunta).toBe('Excluir o registro B2?');
    await expect(linhas(page)).toHaveCount(1);
    await expect(linha(page, 'A001')).toBeVisible();
  });
});

test('tema azul no cabeçalho', async ({ page }) => {
  await page.goto('/login');
  await expect(page.locator('header')).toHaveCSS('background-color', 'rgb(13, 71, 161)');
});

