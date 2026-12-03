using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Threading.Tasks;
using System.Windows.Forms;

sealed class Janela : Form {
    readonly TextBox pasta = new TextBox();
    readonly Button procurar = new Button { Text = "Procurar…", AutoSize = true };
    readonly Button jogar = new Button { Text = "Instalar PT-BR e jogar", AutoSize = true };
    readonly Button restaurar = new Button { Text = "Restaurar arquivos originais", AutoSize = true };
    readonly Label status = new Label { AutoSize = true };
    readonly ProgressBar progresso = new ProgressBar { Dock = DockStyle.Fill, Style = ProgressBarStyle.Marquee, Visible = false };
    bool ocupado;

    public Janela() {
        Text = "AM I NIMA | Tradução para Steam";
        AutoScaleMode = AutoScaleMode.Font;
        ClientSize = new Size(650, 280);
        MinimumSize = new Size(585, 295);
        Font = new Font("Segoe UI", 10);
        StartPosition = FormStartPosition.CenterScreen;

        var layout = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(18), ColumnCount = 2 };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        Controls.Add(layout);
        var intro = new Label {
            Text = "Instala o português na pasta que a Steam já usa. Depois, abra o jogo normalmente pela sua biblioteca.",
            MaximumSize = new Size(540, 0),
            AutoSize = true,
            Margin = new Padding(3, 4, 3, 12)
        };
        layout.Controls.Add(intro, 0, 0);
        layout.SetColumnSpan(intro, 2);
        layout.Controls.Add(new Label { Text = "Pasta de AM I NIMA na Steam", AutoSize = true }, 0, 1);
        pasta.Text = Patch.FindSource();
        pasta.Dock = DockStyle.Fill;
        layout.Controls.Add(pasta, 0, 2);
        layout.Controls.Add(procurar, 1, 2);

        var botoes = new FlowLayoutPanel { Dock = DockStyle.Top, AutoSize = true, WrapContents = false };
        botoes.Controls.Add(jogar);
        botoes.Controls.Add(restaurar);
        layout.Controls.Add(botoes, 0, 3);
        layout.SetColumnSpan(botoes, 2);
        status.Text = "No menu do jogo, English exibe a tradução em português.";
        layout.Controls.Add(status, 0, 4);
        layout.SetColumnSpan(status, 2);
        layout.Controls.Add(progresso, 0, 5);
        layout.SetColumnSpan(progresso, 2);

        procurar.Click += delegate {
            using (var dialog = new FolderBrowserDialog { Description = "Selecione a pasta que contém Am I Nima.exe." }) {
                if (Directory.Exists(pasta.Text)) dialog.SelectedPath = pasta.Text;
                if (dialog.ShowDialog(this) == DialogResult.OK) pasta.Text = dialog.SelectedPath;
            }
        };
        jogar.Click += async delegate { await Executar(false); };
        restaurar.Click += async delegate { await Executar(true); };
        FormClosing += (sender, args) => { if (ocupado) args.Cancel = true; };
    }

    async Task Executar(bool restore) {
        string root = pasta.Text.Trim();
        ocupado = true;
        pasta.Enabled = procurar.Enabled = jogar.Enabled = restaurar.Enabled = false;
        progresso.Visible = true;
        try {
            await Task.Run(() => Patch.ApplyInPlace(root, restore, s => Invoke(new Action(() => status.Text = s))));
            status.Text = restore ? "Arquivos originais restaurados." : "Tradução pronta. Abrindo pela Steam…";
            if (!restore) {
                try {
                    Process.Start(new ProcessStartInfo(Patch.SteamLaunch) { UseShellExecute = true });
                    ocupado = false;
                    Close();
                } catch (Exception ex) {
                    status.Text = "PT-BR instalado. Abra AM I NIMA na biblioteca da Steam.";
                    MessageBox.Show(this, status.Text + "\n\n" + ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Information);
                }
            }
        } catch (Exception ex) {
            status.Text = "Operação interrompida.";
            MessageBox.Show(this, ex.Message, Text, MessageBoxButtons.OK, MessageBoxIcon.Warning);
        } finally {
            ocupado = false;
            if (!IsDisposed) {
                progresso.Visible = false;
                pasta.Enabled = procurar.Enabled = jogar.Enabled = restaurar.Enabled = true;
            }
        }
    }

    [STAThread]
    static int Main(string[] args) {
        if (args.Length == 2 && (args[0] == "--apply" || args[0] == "--restore")) {
            try {
                int changed = Patch.ApplyInPlace(args[1], args[0] == "--restore", _ => {});
                Console.WriteLine("Arquivos substituídos: " + changed);
                return 0;
            } catch (Exception e) {
                Console.Error.WriteLine(e.Message);
                return 1;
            }
        }
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new Janela());
        return 0;
    }
}
