const path = require('path');
const { defineConfig } = require('@playwright/test');

// Porta própria dos testes, para não bater com o sistema instalado (8095).
const porta = 8096;

module.exports = defineConfig({
  testDir: __dirname,
  // Os testes compartilham o mesmo banco: um de cada vez, na ordem.
  workers: 1,
  reporter: [['list'], ['html', { open: 'never', outputFolder: path.join(__dirname, 'relatorio') }],
    // Só o Painel de Testes usa este relator.
    ...(process.env.PAINEL ? [['./relator-painel.js']] : [])],
  outputDir: path.join(__dirname, 'resultados'),
  use: {
    baseURL: `http://localhost:${porta}`,
    channel: 'msedge', // Edge já instalado no Windows
    screenshot: 'only-on-failure',
    trace: 'retain-on-failure',
  },
  webServer: {
    command: `"${path.join(__dirname, '.execucao', 'Cadastro.exe')}" --servidor`,
    url: `http://localhost:${porta}/login`,
    reuseExistingServer: false,
  },
});
