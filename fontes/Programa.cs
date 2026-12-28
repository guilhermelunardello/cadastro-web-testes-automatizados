using System;
using System.Diagnostics;
using System.Drawing;
using System.Threading;
using System.Windows.Forms;

namespace SistemaCadastro
{
    // Sobe o servidor, abre o navegador e fica na bandeja do Windows até "Sair".
    // Com --servidor roda só o servidor (usado pelos testes).
    internal static class Programa
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool soServidor = Array.IndexOf(args, "--servidor") >= 0;
            Application.EnableVisualStyles();
            try
            {
                int porta = Banco.Porta();
                string endereco = "http://localhost:" + porta + "/";

                bool primeira;
                using (var unica = new Mutex(true, "SistemaCadastro-" + porta, out primeira))
                {
                    // Já está rodando: só abre o navegador.
                    if (!primeira)
                    {
                        if (!soServidor) Process.Start(endereco);
                        return;
                    }

                    Banco.Preparar();
                    new Servidor(porta).Iniciar();

                    if (soServidor)
                    {
                        Thread.Sleep(Timeout.Infinite);
                        return;
                    }

                    using (var icone = new NotifyIcon())
                    {
                        var menu = new ContextMenu();
                        menu.MenuItems.Add("Abrir", delegate { Process.Start(endereco); });
                        menu.MenuItems.Add("Sair", delegate { Application.Exit(); });
                        icone.ContextMenu = menu;
                        icone.Icon = SystemIcons.Application;
                        icone.Text = "Sistema de Cadastro";
                        icone.DoubleClick += delegate { Process.Start(endereco); };
                        icone.Visible = true;
                        Process.Start(endereco);
                        Application.Run();
                        icone.Visible = false;
                    }
                }
            }
            catch (Exception ex)
            {
                if (soServidor)
                {
                    Console.Error.WriteLine(ex.Message);
                    Environment.Exit(1);
                }
                Tema.Aviso("Não foi possível iniciar o sistema.\n\n" + ex.Message +
                           "\n\nConfira o arquivo:\n" + Banco.ArquivoIni);
            }
        }
    }
}
