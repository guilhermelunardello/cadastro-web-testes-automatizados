using System;
using System.Collections.Generic;
using System.Data;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Forms;
using FirebirdSql.Data.FirebirdClient;

namespace SistemaCadastro
{
    // Lê o wtsdatasources.ini (mesmo formato do Millennium) e acessa o Firebird.
    public static class Banco
    {
        private static string _conexao;

        public static string ArquivoIni
        {
            get { return Path.Combine(Application.StartupPath, "wtsdatasources.ini"); }
        }

        private static Dictionary<string, string> LerIni()
        {
            if (!File.Exists(ArquivoIni))
                throw new Exception("Arquivo de configuração não encontrado:\n" + ArquivoIni);

            var valores = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            string secao = "";
            foreach (string bruta in File.ReadAllLines(ArquivoIni, System.Text.Encoding.Default))
            {
                string linha = bruta.Trim();
                if (linha.Length == 0 || linha.StartsWith(";")) continue;
                if (linha.StartsWith("[") && linha.EndsWith("]"))
                {
                    secao = linha.Substring(1, linha.Length - 2);
                    continue;
                }
                int igual = linha.IndexOf('=');
                if (igual > 0)
                    valores[secao + "." + linha.Substring(0, igual).Trim()] = linha.Substring(igual + 1).Trim();
            }
            return valores;
        }

        private static string Valor(Dictionary<string, string> ini, string chave, string padrao)
        {
            string v;
            return ini.TryGetValue(chave, out v) && v.Length > 0 ? v : padrao;
        }

        // Aceita "C:\pasta\banco.fdb", "servidor:C:\pasta\banco.fdb" e "servidor/porta:C:\pasta\banco.fdb".
        private static FbConnectionStringBuilder Montar()
        {
            var ini = LerIni();
            string destino = Valor(ini, "DataSources.CADASTRO", "");
            if (destino.Length == 0)
                throw new Exception("Informe o banco na linha CADASTRO= da seção [DataSources] em:\n" + ArquivoIni);

            string servidor = "localhost";
            int porta = 3050;
            string caminho = destino;
            // Posição 1 é a letra da unidade (C:), por isso o separador do servidor vem depois.
            int sep = destino.IndexOf(':', 2);
            if (sep > 0)
            {
                servidor = destino.Substring(0, sep);
                caminho = destino.Substring(sep + 1);
                int barra = servidor.IndexOf('/');
                if (barra > 0)
                {
                    porta = int.Parse(servidor.Substring(barra + 1));
                    servidor = servidor.Substring(0, barra);
                }
            }

            var b = new FbConnectionStringBuilder();
            b.DataSource = servidor;
            b.Port = porta;
            b.Database = caminho;
            b.UserID = Valor(ini, "Firebird.Usuario", "SYSDBA");
            b.Password = Valor(ini, "Firebird.Senha", "masterkey");
            b.Charset = "WIN1252";
            b.Dialect = 3;
            return b;
        }

        public static int Porta()
        {
            return int.Parse(Valor(LerIni(), "Web.Porta", "8095"));
        }

        // Cria o banco e as tabelas na primeira execução.
        public static void Preparar()
        {
            FbConnectionStringBuilder b = Montar();
            _conexao = b.ToString();

            bool local = b.DataSource.Equals("localhost", StringComparison.OrdinalIgnoreCase) || b.DataSource == "127.0.0.1";
            if (local && !File.Exists(b.Database))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(b.Database));
                FbConnection.CreateDatabase(_conexao);
            }

            if (!ExisteTabela("USUARIOS"))
                Executar("CREATE TABLE USUARIOS (" +
                         " LOGIN VARCHAR(30) NOT NULL PRIMARY KEY," +
                         " SENHA VARCHAR(100) NOT NULL)");

            if (!ExisteTabela("CADASTRO"))
                Executar("CREATE TABLE CADASTRO (" +
                         " CODIGO VARCHAR(20) NOT NULL PRIMARY KEY," +
                         " NOME VARCHAR(80) NOT NULL," +
                         " DESCRICAO VARCHAR(500)," +
                         " DATA_CADASTRO TIMESTAMP DEFAULT CURRENT_TIMESTAMP," +
                         " DATA_ALTERACAO TIMESTAMP)");
        }

        private static bool ExisteTabela(string nome)
        {
            return Consultar("SELECT 1 FROM RDB$RELATIONS WHERE RDB$RELATION_NAME = @P0", nome).Rows.Count > 0;
        }

        private static FbCommand Comando(FbConnection con, string sql, object[] p)
        {
            var cmd = new FbCommand(sql, con);
            for (int i = 0; i < p.Length; i++)
                cmd.Parameters.AddWithValue("@P" + i, p[i]);
            return cmd;
        }

        public static DataTable Consultar(string sql, params object[] p)
        {
            using (var con = new FbConnection(_conexao))
            {
                con.Open();
                using (var cmd = Comando(con, sql, p))
                using (var leitor = cmd.ExecuteReader())
                {
                    var t = new DataTable();
                    t.Load(leitor);
                    return t;
                }
            }
        }

        public static int Executar(string sql, params object[] p)
        {
            using (var con = new FbConnection(_conexao))
            {
                con.Open();
                using (var cmd = Comando(con, sql, p))
                    return cmd.ExecuteNonQuery();
            }
        }

        // Senha gravada como sal:hash (PBKDF2), nunca em texto puro.
        public static string GerarSenha(string senha)
        {
            using (var k = new Rfc2898DeriveBytes(senha, 16, 100000))
                return Convert.ToBase64String(k.Salt) + ":" + Convert.ToBase64String(k.GetBytes(32));
        }

        public static bool ConferirSenha(string senha, string gravada)
        {
            string[] partes = gravada.Split(':');
            if (partes.Length != 2) return false;
            using (var k = new Rfc2898DeriveBytes(senha, Convert.FromBase64String(partes[0]), 100000))
                return Convert.ToBase64String(k.GetBytes(32)) == partes[1];
        }
    }
}
