// Relator do Playwright lido pelo Painel de Testes: uma linha por evento, textos em base64.
const b64 = (s) => Buffer.from(String(s || ''), 'utf8').toString('base64');
const semCor = (s) => String(s || '').replace(/\u001b\[[0-9;]*m/g, '');
const emitir = (...campos) => process.stdout.write(`\n@@${campos.join('|')}\n`);

class RelatorPainel {
  onBegin(config, suite) {
    for (const t of suite.allTests()) {
      const caminho = t.titlePath().slice(3); // sem projeto e arquivo
      const nome = caminho.pop();
      emitir('TESTE', t.id, b64(caminho.join(' › ') || 'geral'), b64(nome));
    }
  }

  onTestBegin(test) {
    emitir('INICIO', test.id);
  }

  onTestEnd(test, result) {
    const erro = result.errors.map((e) => semCor(e.message) + (e.snippet ? '\n\n' + semCor(e.snippet) : '')).join('\n\n');
    emitir('FIM', test.id, result.status, result.duration, b64(erro));
  }

  onError(error) {
    emitir('ERRO', b64(semCor(error.message)));
  }

  printsToStdio() {
    return false;
  }
}

module.exports = RelatorPainel;
