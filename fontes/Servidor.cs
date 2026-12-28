using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;

namespace SistemaCadastro
{
    // Servidor web local: atende só em http://localhost e devolve as telas em HTML.
    public class Servidor
    {
        private readonly HttpListener _ouvinte = new HttpListener();
        private readonly string _origem;
        private readonly ConcurrentDictionary<string, string> _sessoes = new ConcurrentDictionary<string, string>();
        private readonly object _gravacao = new object();

        public Servidor(int porta)
        {
            _origem = "http://localhost:" + porta;
            _ouvinte.Prefixes.Add(_origem + "/");
        }

        public void Iniciar()
        {
            _ouvinte.Start();
            var t = new Thread(delegate()
            {
                while (_ouvinte.IsListening)
                {
                    HttpListenerContext c;
                    try { c = _ouvinte.GetContext(); }
                    catch (Exception) { return; }
                    ThreadPool.QueueUserWorkItem(delegate { Atender(c); });
                }
            });
            t.IsBackground = true;
            t.Start();
        }

        private void Atender(HttpListenerContext c)
        {
            try
            {
                Rotear(c);
            }
            catch (Exception ex)
            {
                try { Responder(c, 500, Pagina("Erro", Alerta(ex.Message) + "<p><a href=\"/\">Voltar</a></p>", null)); }
                catch (Exception) { }
            }
        }

        private void Rotear(HttpListenerContext c)
        {
            string rota = c.Request.Url.AbsolutePath;
            bool post = c.Request.HttpMethod == "POST";

            if (rota == "/estilo.css")
            {
                Enviar(c, 200, "text/css; charset=utf-8", Estilo);
                return;
            }

            // Recusa formulário enviado por outro site.
            string origem = c.Request.Headers["Origin"];
            if (post && origem != null && origem != _origem)
            {
                Responder(c, 403, Pagina("Acesso negado", Alerta("Origem não permitida."), null));
                return;
            }

            var f = post ? LerFormulario(c.Request) : new Dictionary<string, string>();

            if (rota == "/login") { Login(c, post, f); return; }

            Cookie cookie = c.Request.Cookies["sessao"];
            string usuario;
            if (cookie == null || !_sessoes.TryGetValue(cookie.Value, out usuario)) { Ir(c, "/login"); return; }

            if (rota == "/") Lista(c, usuario);
            else if (rota == "/incluir") Cadastro(c, usuario, null, post, f);
            else if (rota == "/editar") Cadastro(c, usuario, c.Request.QueryString["codigo"] ?? "", post, f);
            else if (rota == "/excluir" && post)
            {
                Banco.Executar("DELETE FROM CADASTRO WHERE CODIGO = @P0", Valor(f, "codigo"));
                Ir(c, "/?aviso=excluido");
            }
            else if (rota == "/sair" && post)
            {
                _sessoes.TryRemove(cookie.Value, out usuario);
                c.Response.AppendHeader("Set-Cookie", "sessao=; Path=/; Max-Age=0; HttpOnly; SameSite=Strict");
                Ir(c, "/login");
            }
            else Responder(c, 404, Pagina("Não encontrado", "<p><a href=\"/\">Voltar</a></p>", usuario));
        }

        // Login. Sem nenhum usuário no banco, a mesma tela cria o primeiro.
        private void Login(HttpListenerContext c, bool post, Dictionary<string, string> f)
        {
            bool primeiro = Banco.Consultar("SELECT FIRST 1 1 FROM USUARIOS").Rows.Count == 0;
            string login = Valor(f, "usuario").Trim().ToUpperInvariant();
            string senha = Valor(f, "senha");
            string erro = null;

            if (post)
            {
                if (login.Length == 0 || senha.Length == 0) erro = "Informe o usuário e a senha.";
                else if (login.Length > 30) erro = "O usuário aceita até 30 caracteres.";
                else if (primeiro)
                {
                    if (senha != Valor(f, "confirma")) erro = "As senhas não conferem.";
                    else lock (_gravacao)
                    {
                        if (Banco.Consultar("SELECT FIRST 1 1 FROM USUARIOS").Rows.Count == 0)
                            Banco.Executar("INSERT INTO USUARIOS (LOGIN, SENHA) VALUES (@P0, @P1)", login, Banco.GerarSenha(senha));
                        else erro = "O primeiro usuário já foi criado.";
                    }
                }
                else
                {
                    DataTable t = Banco.Consultar("SELECT SENHA FROM USUARIOS WHERE LOGIN = @P0", login);
                    if (t.Rows.Count == 0 || !Banco.ConferirSenha(senha, (string)t.Rows[0][0]))
                        erro = "Usuário ou senha inválidos.";
                }

                if (erro == null)
                {
                    string id = Guid.NewGuid().ToString("N");
                    _sessoes[id] = login;
                    c.Response.AppendHeader("Set-Cookie", "sessao=" + id + "; Path=/; HttpOnly; SameSite=Strict");
                    Ir(c, "/");
                    return;
                }
            }

            string titulo = primeiro ? "Criar usuário" : "Login";
            var h = new StringBuilder();
            h.Append(Alerta(erro));
            h.Append("<form method=\"post\" action=\"/login\">");
            h.Append(Campo("Usuário", "usuario", "text", login, 30, "autofocus"));
            h.Append(Campo("Senha", "senha", "password", "", 60, ""));
            if (primeiro) h.Append(Campo("Confirme a senha", "confirma", "password", "", 60, ""));
            h.Append("<button type=\"submit\">" + (primeiro ? "Criar e entrar" : "Entrar") + "</button></form>");
            Responder(c, 200, Pagina(titulo, h.ToString(), null));
        }

        // Tela inicial: lista com pesquisa, inclusão, consulta/alteração e exclusão.
        private void Lista(HttpListenerContext c, string usuario)
        {
            string busca = (c.Request.QueryString["q"] ?? "").Trim();
            string sql = "SELECT CODIGO, NOME, DESCRICAO, DATA_CADASTRO FROM CADASTRO";
            DataTable t = busca.Length == 0
                ? Banco.Consultar(sql + " ORDER BY CODIGO")
                : Banco.Consultar(sql + " WHERE POSITION(@P0, UPPER(CODIGO)) > 0 OR POSITION(@P0, UPPER(NOME)) > 0 ORDER BY CODIGO",
                    busca.ToUpperInvariant());

            var h = new StringBuilder();
            string aviso = c.Request.QueryString["aviso"];
            if (aviso == "salvo") h.Append("<p class=\"ok\" role=\"status\">Registro salvo.</p>");
            if (aviso == "excluido") h.Append("<p class=\"ok\" role=\"status\">Registro excluído.</p>");

            h.Append("<div class=\"barra\"><form method=\"get\" action=\"/\" role=\"search\">");
            h.Append("<input name=\"q\" value=\"" + Html(busca) + "\" aria-label=\"Pesquisar por código ou nome\" placeholder=\"Pesquisar por código ou nome\">");
            h.Append("<button type=\"submit\">Pesquisar</button></form><a class=\"botao\" href=\"/incluir\">Incluir</a></div>");

            h.Append("<div class=\"rolagem\"><table><thead><tr><th>Código</th><th>Nome</th><th>Descrição</th><th>Cadastrado em</th><th>Ações</th></tr></thead><tbody>");
            foreach (DataRow r in t.Rows)
            {
                string codigo = r["CODIGO"].ToString();
                h.Append("<tr><td>" + Html(codigo) + "</td><td>" + Html(r["NOME"].ToString()) + "</td><td>" +
                         Html(r["DESCRICAO"].ToString()) + "</td><td>" +
                         (r["DATA_CADASTRO"] == DBNull.Value ? "" : ((DateTime)r["DATA_CADASTRO"]).ToString("dd/MM/yyyy HH:mm")) + "</td>");
                h.Append("<td class=\"acoes\"><a class=\"botao\" href=\"/editar?codigo=" + Uri.EscapeDataString(codigo) + "\">Consultar / Alterar</a>");
                h.Append("<form method=\"post\" action=\"/excluir\" data-codigo=\"" + Html(codigo) +
                         "\" onsubmit=\"return confirm('Excluir o registro ' + this.dataset.codigo + '?')\">");
                h.Append("<input type=\"hidden\" name=\"codigo\" value=\"" + Html(codigo) + "\"><button type=\"submit\" class=\"perigo\">Excluir</button></form></td></tr>");
            }
            if (t.Rows.Count == 0) h.Append("<tr><td colspan=\"5\">Nenhum registro encontrado.</td></tr>");
            h.Append("</tbody></table></div>");
            Responder(c, 200, Pagina("Lista de cadastros", h.ToString(), usuario));
        }

        // Inclusão (original == null) ou consulta/alteração de um registro.
        private void Cadastro(HttpListenerContext c, string usuario, string original, bool post, Dictionary<string, string> f)
        {
            bool incluindo = original == null;
            string codigo = incluindo ? Valor(f, "codigo").Trim().ToUpperInvariant() : original;
            string nome = Valor(f, "nome").Trim();
            string descricao = Valor(f, "descricao").Replace("\r\n", "\n");
            string erro = null;

            if (!incluindo)
            {
                DataTable t = Banco.Consultar("SELECT NOME, DESCRICAO FROM CADASTRO WHERE CODIGO = @P0", original);
                if (t.Rows.Count == 0)
                {
                    Responder(c, 404, Pagina("Registro não encontrado", "<p><a href=\"/\">Voltar</a></p>", usuario));
                    return;
                }
                if (!post)
                {
                    nome = t.Rows[0]["NOME"].ToString();
                    descricao = t.Rows[0]["DESCRICAO"].ToString();
                }
            }

            if (post)
            {
                if (incluindo && (!Regex.IsMatch(codigo, @"^[A-Z0-9]+\z") || codigo.Length > 20))
                    erro = "Informe o código usando apenas letras (sem acento) e números, até 20.";
                else if (nome.Length == 0) erro = "Informe o nome.";
                else if (nome.Length > 80) erro = "O nome aceita até 80 caracteres.";
                else if (descricao.Length > 500) erro = "A descrição aceita até 500 caracteres.";
                else if (incluindo)
                {
                    lock (_gravacao)
                    {
                        if (Banco.Consultar("SELECT 1 FROM CADASTRO WHERE CODIGO = @P0", codigo).Rows.Count > 0)
                            erro = "Já existe um registro com o código " + codigo + ".";
                        else
                            Banco.Executar("INSERT INTO CADASTRO (CODIGO, NOME, DESCRICAO) VALUES (@P0, @P1, @P2)", codigo, nome, descricao);
                    }
                }
                else
                {
                    Banco.Executar("UPDATE CADASTRO SET NOME = @P0, DESCRICAO = @P1, DATA_ALTERACAO = CURRENT_TIMESTAMP WHERE CODIGO = @P2",
                        nome, descricao, original);
                }

                if (erro == null) { Ir(c, "/?aviso=salvo"); return; }
            }

            var h = new StringBuilder();
            h.Append(Alerta(erro));
            // O código identifica o registro e não muda depois de incluído.
            h.Append("<form method=\"post\">");
            h.Append(Campo("Código (letras e números)", "codigo", "text", codigo, 20, incluindo ? "autofocus class=\"maiusculo\"" : "readonly"));
            h.Append(Campo("Nome", "nome", "text", nome, 80, ""));
            h.Append("<label for=\"descricao\">Descrição</label><textarea id=\"descricao\" name=\"descricao\" rows=\"5\" maxlength=\"500\">" +
                     Html(descricao) + "</textarea>");
            h.Append("<div class=\"barra\"><button type=\"submit\">Salvar</button><a class=\"botao\" href=\"/\">Cancelar</a></div></form>");
            Responder(c, 200, Pagina(incluindo ? "Incluir cadastro" : "Consultar / Alterar", h.ToString(), usuario));
        }

        private static string Html(string texto)
        {
            return WebUtility.HtmlEncode(texto);
        }

        private static string Alerta(string erro)
        {
            return erro == null ? "" : "<p class=\"erro\" role=\"alert\">" + Html(erro) + "</p>";
        }

        private static string Campo(string rotulo, string nome, string tipo, string valor, int tamanho, string extra)
        {
            return "<label for=\"" + nome + "\">" + rotulo + "</label><input id=\"" + nome + "\" name=\"" + nome +
                   "\" type=\"" + tipo + "\" value=\"" + Html(valor) + "\" maxlength=\"" + tamanho + "\" " + extra + ">";
        }

        private static string Pagina(string titulo, string corpo, string usuario)
        {
            string sair = usuario == null ? "" :
                "<form method=\"post\" action=\"/sair\"><span>" + Html(usuario) + "</span><button type=\"submit\">Sair</button></form>";
            return "<!DOCTYPE html><html lang=\"pt-BR\"><head><meta charset=\"utf-8\">" +
                   "<meta name=\"viewport\" content=\"width=device-width, initial-scale=1\">" +
                   "<title>" + Html(titulo) + " - Sistema de Cadastro</title><link rel=\"stylesheet\" href=\"/estilo.css\"></head>" +
                   "<body><header><h1>" + Html(titulo) + "</h1>" + sair + "</header>" +
                   "<main class=\"" + (usuario == null || titulo != "Lista de cadastros" ? "estreito" : "largo") + "\">" + corpo + "</main></body></html>";
        }

        private static Dictionary<string, string> LerFormulario(HttpListenerRequest pedido)
        {
            var f = new Dictionary<string, string>();
            var corpo = new char[16384];
            int total = 0, lidos;
            using (var leitor = new StreamReader(pedido.InputStream, Encoding.UTF8))
                while (total < corpo.Length && (lidos = leitor.Read(corpo, total, corpo.Length - total)) > 0)
                    total += lidos;
            if (total == corpo.Length) throw new Exception("Formulário grande demais.");

            foreach (string par in new string(corpo, 0, total).Split('&'))
            {
                int igual = par.IndexOf('=');
                if (igual > 0) f[Decodificar(par.Substring(0, igual))] = Decodificar(par.Substring(igual + 1));
            }
            return f;
        }

        private static string Decodificar(string s)
        {
            return Uri.UnescapeDataString(s.Replace('+', ' '));
        }

        private static string Valor(Dictionary<string, string> f, string chave)
        {
            string v;
            return f.TryGetValue(chave, out v) ? v : "";
        }

        private static void Ir(HttpListenerContext c, string destino)
        {
            c.Response.StatusCode = 303;
            c.Response.RedirectLocation = destino;
            c.Response.Close();
        }

        private static void Responder(HttpListenerContext c, int status, string html)
        {
            Enviar(c, status, "text/html; charset=utf-8", html);
        }

        private static void Enviar(HttpListenerContext c, int status, string tipo, string texto)
        {
            byte[] dados = Encoding.UTF8.GetBytes(texto);
            c.Response.StatusCode = status;
            c.Response.ContentType = tipo;
            c.Response.AppendHeader("Cache-Control", "no-store");
            c.Response.ContentLength64 = dados.Length;
            c.Response.OutputStream.Write(dados, 0, dados.Length);
            c.Response.Close();
        }

        // Tema azul.
        private const string Estilo = @"
*{box-sizing:border-box}
body{margin:0;font:15px 'Segoe UI',sans-serif;background:#e3f2fd;color:#1a237e}
header{display:flex;justify-content:space-between;align-items:center;flex-wrap:wrap;gap:8px;background:#0d47a1;color:#fff;padding:12px 20px}
h1{font-size:21px;margin:0}
header form{display:flex;gap:10px;align-items:center}
main{margin:24px auto;padding:0 16px}
.estreito{max-width:480px}
.largo{max-width:1000px}
label{display:block;margin:12px 0 4px}
input,textarea{width:100%;padding:8px;border:1px solid #90caf9;border-radius:4px;font:inherit}
input[readonly]{background:#eceff1}
.maiusculo{text-transform:uppercase}
button,.botao{display:inline-block;background:#1976d2;color:#fff;border:0;border-radius:4px;padding:9px 16px;font:inherit;text-decoration:none;cursor:pointer;white-space:nowrap}
button:hover,.botao:hover{background:#0d47a1}
.perigo{background:#c62828}
.estreito>form>button{width:100%;margin-top:18px}
.barra{display:flex;justify-content:space-between;gap:12px;flex-wrap:wrap;margin:16px 0}
.barra form{display:flex;gap:8px}
.rolagem{overflow-x:auto}
table{width:100%;border-collapse:collapse;background:#fff}
th{background:#1976d2;color:#fff;text-align:left}
th,td{padding:8px 10px;border-bottom:1px solid #bbdefb;vertical-align:top;overflow-wrap:anywhere}
.barra input{width:320px;max-width:100%}
td:nth-child(3){white-space:pre-wrap}
td.acoes{white-space:nowrap;width:1%}
td.acoes form{display:inline;margin-left:6px}
.erro{background:#ffebee;color:#b71c1c;border-left:4px solid #c62828;padding:10px}
.ok{background:#e8f5e9;color:#1b5e20;border-left:4px solid #2e7d32;padding:10px}
";
    }
}
