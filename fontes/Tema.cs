using System;
using System.Drawing;
using System.Windows.Forms;

namespace SistemaCadastro
{
    // Tema azul usado por todas as telas.
    public static class Tema
    {
        public static readonly Color AzulEscuro = Color.FromArgb(13, 71, 161);
        public static readonly Color Azul = Color.FromArgb(25, 118, 210);
        public static readonly Color AzulClaro = Color.FromArgb(227, 242, 253);
        public static readonly Font Fonte = new Font("Segoe UI", 10F);

        public static void Aplicar(Form f, string titulo, int largura, int altura)
        {
            f.Text = titulo;
            f.Font = Fonte;
            f.BackColor = AzulClaro;
            f.ClientSize = new Size(largura, altura);
            f.StartPosition = FormStartPosition.CenterScreen;

            var faixa = new Label();
            faixa.Text = "  " + titulo;
            faixa.SetBounds(0, 0, largura, 56);
            faixa.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            faixa.TextAlign = ContentAlignment.MiddleLeft;
            faixa.BackColor = AzulEscuro;
            faixa.ForeColor = Color.White;
            faixa.Font = new Font("Segoe UI Semibold", 15F);
            f.Controls.Add(faixa);
        }

        public static Button Botao(Control pai, string texto, int x, int y, int largura)
        {
            var b = new Button();
            b.Text = texto;
            b.SetBounds(x, y, largura, 34);
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.BackColor = Azul;
            b.ForeColor = Color.White;
            b.Cursor = Cursors.Hand;
            pai.Controls.Add(b);
            return b;
        }

        public static TextBox Campo(Control pai, string rotulo, int x, int y, int largura, int tamanho)
        {
            var l = new Label();
            l.Text = rotulo;
            l.AutoSize = true;
            l.ForeColor = AzulEscuro;
            l.Location = new Point(x, y);
            pai.Controls.Add(l);

            var t = new TextBox();
            t.SetBounds(x, y + 22, largura, 26);
            t.MaxLength = tamanho;
            pai.Controls.Add(t);
            return t;
        }

        public static void Aviso(string mensagem)
        {
            MessageBox.Show(mensagem, "Sistema de Cadastro", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
