// Painel de Testes no navegador: http://localhost:8097
// Uso: node painel.js [--abrir]
const http = require('http');
const fs = require('fs');
const path = require('path');
const readline = require('readline');
const { spawn, execFile } = require('child_process');

const porta = 8097;
const origem = `http://localhost:${porta}`;
const pastaRelatorio = path.join(__dirname, 'relatorio');
const tipos = {
  '.html': 'text/html; charset=utf-8', '.js': 'text/javascript', '.css': 'text/css', '.json': 'application/json',
  '.png': 'image/png', '.svg': 'image/svg+xml', '.zip': 'application/zip', '.webm': 'video/webm', '.ttf': 'font/ttf',
  '.webmanifest': 'application/manifest+json', '.md': 'text/plain; charset=utf-8',
};

let processo = null;
let execucao = { situacao: 'pronto', testes: {}, log: [], inicio: 0, fim: 0 };

const texto = (b64) => Buffer.from(b64 || '', 'base64').toString('utf8');

// Interpreta as linhas do relator-painel.js; o resto vai para o log.
function tratar(alvo, linha) {
  if (!linha.startsWith('@@')) {
    if (linha.trim()) alvo.log.push(linha);
    if (alvo.log.length > 500) alvo.log.shift();
    return;
  }
  const p = linha.slice(2).split('|');
  const t = alvo.testes[p[1]];
  if (p[0] === 'TESTE') alvo.testes[p[1]] = { area: texto(p[2]), nome: texto(p[3]), status: 'aguardando', ms: null, erro: '' };
  else if (p[0] === 'INICIO' && t) t.status = 'executando';
  else if (p[0] === 'FIM' && t) Object.assign(t, { status: p[2], ms: Number(p[3]), erro: texto(p[4]) });
  else if (p[0] === 'ERRO') alvo.log.push(texto(p[1]));
}

function terminar(alvo, codigo) {
  if (alvo.fim) return;
  alvo.fim = Date.now();
  processo = null;
  const testes = Object.values(alvo.testes);
  for (const t of testes) if (t.status === 'aguardando' || t.status === 'executando') t.status = 'nao-executado';
  const passou = codigo === 0 && testes.some((t) => t.status === 'passed');
  if (alvo.situacao !== 'interrompido') alvo.situacao = passou ? 'sucesso' : 'falha';
}

function rodar(mostrarNavegador) {
  if (processo) return;
  const alvo = { situacao: 'rodando', testes: {}, log: [], inicio: Date.now(), fim: 0 };
  execucao = alvo;
  // Apaga o relatório anterior para não mostrar resultado velho se esta execução falhar antes.
  fs.rmSync(pastaRelatorio, { recursive: true, force: true });

  const args = ['-NoProfile', '-ExecutionPolicy', 'Bypass', '-File', path.join(__dirname, 'testar.ps1')];
  if (mostrarNavegador) args.push('--headed');
  processo = spawn('powershell.exe', args, { env: { ...process.env, PAINEL: '1' }, windowsHide: true });
  processo.stdin.end();
  for (const saida of [processo.stdout, processo.stderr]) {
    readline.createInterface({ input: saida }).on('line', (l) => tratar(alvo, l));
  }
  processo.on('error', (e) => { alvo.log.push(e.message); terminar(alvo, 1); });
  processo.on('close', (codigo) => terminar(alvo, codigo));
}

function parar() {
  if (!processo) return;
  execucao.situacao = 'interrompido';
  // Encerra o PowerShell que o painel abriu e os filhos dele (Node, navegador, servidor de teste).
  execFile('taskkill.exe', ['/PID', String(processo.pid), '/T', '/F'], () => {});
}

function responder(res, status, tipo, corpo) {
  res.writeHead(status, { 'Content-Type': tipo, 'Cache-Control': 'no-store' });
  res.end(corpo);
}

const servidor = http.createServer((req, res) => {
  // O painel executa programas: só atende a própria página, em localhost.
  if (req.headers.host !== `localhost:${porta}` || (req.method === 'POST' && req.headers.origin !== origem)) {
    return responder(res, 403, 'text/plain', 'Acesso negado');
  }
  const url = new URL(req.url, origem);

  if (req.method === 'POST' && url.pathname === '/rodar') {
    rodar(url.searchParams.get('navegador') === '1');
    return responder(res, 204, 'text/plain', '');
  }
  if (req.method === 'POST' && url.pathname === '/parar') {
    parar();
    return responder(res, 204, 'text/plain', '');
  }
  if (url.pathname === '/estado') {
    return responder(res, 200, 'application/json', JSON.stringify({
      ...execucao,
      rodando: processo !== null,
      duracao: execucao.inicio ? (execucao.fim || Date.now()) - execucao.inicio : 0,
      temRelatorio: processo === null && fs.existsSync(path.join(pastaRelatorio, 'index.html')),
    }));
  }
  if (url.pathname === '/') return responder(res, 200, tipos['.html'], fs.readFileSync(path.join(__dirname, 'painel.html')));
  if (url.pathname.startsWith('/relatorio/')) {
    let relativo;
    try { relativo = decodeURIComponent(url.pathname.slice('/relatorio/'.length)) || 'index.html'; } catch { relativo = ''; }
    const arquivo = path.resolve(pastaRelatorio, relativo);
    if (arquivo.startsWith(pastaRelatorio + path.sep) && fs.existsSync(arquivo) && fs.statSync(arquivo).isFile()) {
      return responder(res, 200, tipos[path.extname(arquivo)] || 'application/octet-stream', fs.readFileSync(arquivo));
    }
  }
  return responder(res, 404, 'text/plain', 'Não encontrado');
});

const abrir = () => { if (process.argv.includes('--abrir')) execFile('cmd.exe', ['/c', 'start', '', origem]); };

servidor.on('error', (e) => {
  if (e.code !== 'EADDRINUSE') throw e;
  console.log(`O painel já está aberto em ${origem}`);
  abrir();
});
servidor.listen(porta, '127.0.0.1', () => {
  console.log(`Painel de Testes em ${origem}\nFeche esta janela para encerrar o painel.`);
  abrir();
});
