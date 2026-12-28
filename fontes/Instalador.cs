using System;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Windows.Forms;

namespace SistemaCadastro
{
    // Instalador: copia os arquivos embutidos, grava o caminho do banco no ini e cria o atalho.
    internal class Instalador : Form
    {
        private readonly TextBox _pasta;
        private readonly TextBox _banco;
        private bool _bancoEditado;

        private Instalador()
        {
            Tema.Aplicar(this, "Instalação - Sistema de Cadastro", 520, 260);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;

            _pasta = Tema.Campo(this, "Pasta de instalação", 24, 70, 370, 250);
            Button procurar = Tema.Botao(this, "Procurar", 404, 86, 92);
            _banco = Tema.Campo(this, "Banco de dados Firebird (servidor:caminho)", 24, 130, 472, 250);
            Button instalar = Tema.Botao(this, "Instalar", 396, 206, 100);
            AcceptButton = instalar;

            _pasta.TextChanged += delegate
            {
                if (!_bancoEditado)
                    _banco.Text = "localhost:" + _pasta.Text.TrimEnd('\\') + @"\dados\cadastro.fdb";
            };
            _banco.KeyPress += delegate { _bancoEditado = true; };
            _pasta.Text = @"C:\SistemaCadastro";

            procurar.Click += delegate
            {
                using (var d = new FolderBrowserDialog())
                    if (d.ShowDialog(this) == DialogResult.OK) _pasta.Text = d.SelectedPath;
            };
            instalar.Click += delegate { Instalar(); };
        }

        private static void Extrair(string recurso, string destino)
        {
            using (Stream origem = Assembly.GetExecutingAssembly().GetManifestResourceStream(recurso))
            using (var saida = File.Create(destino))
                origem.CopyTo(saida);
        }

        private void Instalar()
        {
            try
            {
                string pasta = Path.GetFullPath(_pasta.Text.Trim());
                Directory.CreateDirectory(pasta);
                string exe = Path.Combine(pasta, "Cadastro.exe");
                Extrair("Cadastro.exe", exe);
                Extrair("FirebirdSql.Data.FirebirdClient.dll", Path.Combine(pasta, "FirebirdSql.Data.FirebirdClient.dll"));

                string ini = Path.Combine(pasta, "wtsdatasources.ini");
                bool manteveIni = File.Exists(ini);
                if (!manteveIni)
                {
                    Extrair("wtsdatasources.ini", ini);
                    string[] linhas = File.ReadAllLines(ini);
                    for (int i = 0; i < linhas.Length; i++)
                        if (linhas[i].StartsWith("CADASTRO=")) linhas[i] = "CADASTRO=" + _banco.Text.Trim();
                    File.WriteAllLines(ini, linhas, System.Text.Encoding.Default);
                }

                CriarAtalho(exe, pasta);
                MessageBox.Show("Instalação concluída em " + pasta + "." +
                    (manteveIni ? "\n\nO wtsdatasources.ini que já existia foi mantido." : "") +
                    "\n\nUse o atalho \"Sistema de Cadastro\" na área de trabalho.", Text);
                Close();
            }
            catch (Exception ex)
            {
                Tema.Aviso("Não foi possível instalar.\n\n" + ex.Message);
            }
        }

        private static void CriarAtalho(string exe, string pasta)
        {
            Type tipo = Type.GetTypeFromProgID("WScript.Shell");
            object shell = Activator.CreateInstance(tipo);
            string link = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "Sistema de Cadastro.lnk");
            object atalho = tipo.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { link });
            Type t = atalho.GetType();
            t.InvokeMember("TargetPath", BindingFlags.SetProperty, null, atalho, new object[] { exe });
            t.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, atalho, new object[] { pasta });
            t.InvokeMember("Save", BindingFlags.InvokeMethod, null, atalho, null);
        }

        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new Instalador());
        }
    }
}
