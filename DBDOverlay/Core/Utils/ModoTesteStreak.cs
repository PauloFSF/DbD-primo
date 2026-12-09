using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using Size = System.Windows.Size;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;

namespace DBDOverlay.Core.Utils
{
    // Modos de teste do streak e do retrato (etapa 3f). Como os outros: sem Mutex, sem OCR, sem gravar configuracao.
    //   --teste-streak <entrada.txt> <saida.txt>      logica pura (Streak.cs) e a confirmacao do zerar recorde
    //   --teste-retrato <pasta retratos> <saida.txt>  nome esperado e arquivo achado de cada killer, proximo/anterior
    //   --teste-streak-desenho <pasta retratos> <pasta saida>
    //       desenha o overlay (a mesma StreakOverlayWindow) em varios estados, a aba e a aba Sobre; grava streak.json
    //   --teste-atalho-streak <saida.txt>
    //       registra os atalhos pelo caminho do app (RegistrarAtalhosStreak), confere no Windows e manda WM_HOTKEY 9007-9010
    public static class ModoTesteStreak
    {
        public static bool Tentar(string[] args)
        {
            int i;
            if ((i = Array.IndexOf(args, "--teste-streak")) >= 0) { StreakController.SemGravar = true; Logica(args[i + 1], args[i + 2]); return true; }
            if ((i = Array.IndexOf(args, "--teste-retrato")) >= 0) { StreakController.SemGravar = true; Retrato(args[i + 1], args[i + 2]); return true; }
            if ((i = Array.IndexOf(args, "--teste-streak-desenho")) >= 0) { StreakController.SemGravar = true; Desenho(args[i + 1], args[i + 2]); return true; }
            if ((i = Array.IndexOf(args, "--teste-atalho-streak")) >= 0) { StreakController.SemGravar = true; Atalho(args[i + 1]); return true; }
            return false;
        }

        // ---------- logica ----------
        // Uma ordem por linha ('#' comenta):
        //   novo <atual> <recorde>   comeca de novo   |  v (venci)  p (perdi)  aj <delta>
        //   zr sim | zr nao          zerar recorde respondendo a confirmacao  |  ver   grava "atual recorde"
        private static void Logica(string entrada, string saida)
        {
            var s = new StreakLogica();
            var o = new StringBuilder();
            foreach (var bruta in File.ReadAllLines(entrada))
            {
                var l = bruta.Trim();
                if (l.Length == 0 || l.StartsWith("#")) continue;
                var p = l.Split(' ');
                switch (p[0])
                {
                    case "novo": s = new StreakLogica(int.Parse(p[1]), int.Parse(p[2])); break;
                    case "v": s.Venci(); break;
                    case "p": s.Perdi(); break;
                    case "aj": s.Ajustar(int.Parse(p[1], CultureInfo.InvariantCulture)); break;
                    case "zr":
                        bool feito = StreakController.ZerarRecordeSeConfirmar(s, () => p[1] == "sim");
                        o.Append("zr ").Append(p[1]).Append(" -> ").Append(feito ? "zerou" : "nao_zerou").Append('\n');
                        break;
                    case "ver": o.Append(s.Atual).Append(' ').Append(s.Recorde).Append('\n'); break;
                    default: o.Append("ordem? ").Append(l).Append('\n'); break;
                }
            }
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }

        // ---------- retrato (nome do arquivo e busca na pasta) ----------
        private static void Retrato(string pasta, string saida)
        {
            var o = new StringBuilder();
            o.Append("total ").Append(Killers.Todos.Count).Append('\n');
            o.Append("pasta_padrao ").Append(Killers.Pasta("")).Append('\n');
            foreach (var k in Killers.Todos)
            {
                var achado = Killers.ProcurarRetrato(pasta, k);
                string abre = achado == null ? "-" : StreakOverlayWindow.Carregar(achado) != null ? "abre" : "nao_abre";
                o.Append("k ").Append(k.Numero).Append('\t').Append(k.Slug).Append('\t').Append(k.ArquivoEsperado).Append('\t')
                 .Append(achado == null ? "-" : Path.GetFileName(achado)).Append('\t').Append(abre).Append('\t').Append(k.NaLista).Append('\n');
            }
            o.Append("pasta_inexistente ").Append(Killers.ProcurarRetrato(Path.Combine(pasta, "nao_existe_3f"), Killers.Todos[0]) ?? "-").Append('\n');
            o.Append("sem_killer ").Append(Killers.ProcurarRetrato(pasta, null) ?? "-").Append('\n');
            o.Append("vizinho vazio+1 ").Append(Killers.Vizinho("", 1).Slug).Append('\n');
            o.Append("vizinho vazio-1 ").Append(Killers.Vizinho("", -1).Slug).Append('\n');
            o.Append("vizinho primeiro-1 ").Append(Killers.Vizinho(Killers.Todos[0].Slug, -1).Slug).Append('\n');
            o.Append("vizinho ultimo+1 ").Append(Killers.Vizinho(Killers.Todos[Killers.Todos.Count - 1].Slug, 1).Slug).Append('\n');
            o.Append("vizinho segundo+1 ").Append(Killers.Vizinho(Killers.Todos[1].Slug, 1).Slug).Append('\n');
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }

        // ---------- desenho ----------
        private sealed class Estado
        {
            public string Nome, Killer;
            public int Atual, Recorde;
            public bool Contador = true, Retrato = true;
        }

        private static void Desenho(string pastaRetratos, string pasta)
        {
            Directory.CreateDirectory(pasta);
            var estados = new List<Estado>
            {
                new Estado { Nome = "so_streak", Atual = 3, Recorde = 7, Retrato = false },
                new Estado { Nome = "streak_no_recorde", Atual = 7, Recorde = 7, Retrato = false },
                new Estado { Nome = "streak_zero", Atual = 0, Recorde = 7, Retrato = false },
                new Estado { Nome = "streak_grande", Atual = 123, Recorde = 456, Retrato = false },
                new Estado { Nome = "retrato_e_streak", Killer = "the-trapper", Atual = 4, Recorde = 9 },
                new Estado { Nome = "so_retrato", Killer = "the-onryo", Contador = false },
                new Estado { Nome = "retrato_faltando", Killer = "the-wraith", Atual = 2, Recorde = 5 },
                new Estado { Nome = "retrato_faltando_so", Killer = "the-skull-merchant", Contador = false },
                new Estado { Nome = "sem_killer", Killer = "", Atual = 1, Recorde = 1 },
                new Estado { Nome = "retrato_estragado", Killer = "the-nurse", Atual = 1, Recorde = 3 },
                new Estado { Nome = "nada_ligado", Killer = "the-trapper", Atual = 5, Recorde = 6, Contador = false, Retrato = false },
            };
            const int w = StreakOverlayWindow.LarguraPadrao, h = StreakOverlayWindow.AlturaPadrao;
            var json = new StringBuilder("{\"overlay\":[");
            bool primeiro = true;
            foreach (var e in estados)
            {
                var s = new StreakLogica(e.Atual, e.Recorde);
                var k = Killers.PorSlug(e.Killer);
                var arquivo = Killers.ProcurarRetrato(pastaRetratos, k);
                var janela = new StreakOverlayWindow(false);
                janela.Pintar(s, k, arquivo, e.Contador, e.Retrato);
                var conteudo = (FrameworkElement)janela.Content;
                janela.Content = null;
                var fundo = new Border { Background = new SolidColorBrush(Color.FromRgb(0x4A, 0x52, 0x5E)), Width = w, Height = h, Child = conteudo };
                var nome = $"streak_{e.Nome}.png";
                Salvar(fundo, w, h, Path.Combine(pasta, nome));
                var img = janela.RetratoImagem.Source as BitmapSource;

                if (!primeiro) json.Append(',');
                primeiro = false;
                json.Append("{\"estado\":\"").Append(e.Nome).Append("\",\"png\":\"").Append(nome)
                    .Append("\",\"estado_retrato\":\"").Append(janela.EstadoRetrato)
                    .Append("\",\"arquivo\":\"").Append(Esc(arquivo == null ? "-" : Path.GetFileName(arquivo)))
                    .Append("\",\"streak_visivel\":").Append(Vis(janela.StreakCaixa)).Append(",\"retrato_visivel\":").Append(Vis(janela.RetratoCaixa))
                    .Append(",\"imagem_px\":").Append(img == null ? 0 : img.PixelWidth).Append(",\"imagem_visivel\":").Append(Vis(janela.RetratoImagem))
                    .Append(",\"cartao_visivel\":").Append(Vis(janela.Cartao))
                    .Append(",\"rotulo\":").Append(Texto(janela.StreakRotulo)).Append(",\"numero\":").Append(Texto(janela.StreakNumero))
                    .Append(",\"recorde\":").Append(Texto(janela.RecordeTexto)).Append(",\"cartao_titulo\":").Append(Texto(janela.CartaoTitulo))
                    .Append(",\"cartao_killer\":").Append(Texto(janela.CartaoKiller)).Append(",\"cartao_arquivo\":").Append(Texto(janela.CartaoArquivo))
                    .Append(",\"borda_streak\":\"").Append(Cor(janela.StreakCaixa.BorderBrush)).Append("\",\"fundo_retrato\":\"").Append(Cor(janela.RetratoCaixa.Background))
                    .Append("\"}");
                fundo.Child = null;
                janela.Close();
            }

            // a aba, mais alta que o painel pra caber tudo no print (no app ela rola)
            var aba = new StreakTabView();
            const int wa = 488, ha = 640;
            var caixa = new Border { Width = wa, Height = ha, Child = aba };
            Salvar(caixa, wa, ha, Path.Combine(pasta, "streak_aba.png"));
            json.Append("],\"aba\":{\"png\":\"streak_aba.png\",\"killers_na_lista\":").Append(aba.KillerComboBox.Items.Count)
                .Append(",\"primeiro_da_lista\":\"").Append(Esc(aba.KillerComboBox.Items.Count > 1 ? aba.KillerComboBox.Items[1].ToString() : "-"))
                .Append("\",\"textos\":[").Append(string.Join(",", Filhos<TextBlock>(aba).Where(t => !string.IsNullOrEmpty(t.Text)).Select(Texto)))
                .Append("]}");
            caixa.Child = null;

            var sobre = new AboutTabView();
            const int hs = 470;
            var caixa2 = new Border { Width = wa, Height = hs, Child = sobre };
            Salvar(caixa2, wa, hs, Path.Combine(pasta, "streak_sobre.png"));
            json.Append(",\"sobre\":{\"png\":\"streak_sobre.png\",\"textos\":[")
                .Append(string.Join(",", Filhos<TextBlock>(sobre).Where(t => !string.IsNullOrEmpty(t.Text)).Select(Texto))).Append("]}}");
            caixa2.Child = null;
            File.WriteAllText(Path.Combine(pasta, "streak.json"), json.ToString(), new UTF8Encoding(false));
        }

        private static string Vis(UIElement el) => el.Visibility == Visibility.Visible ? "true" : "false";

        private static void Salvar(FrameworkElement el, int w, int h, string arquivo)
        {
            el.Measure(new Size(w, h));
            el.Arrange(new Rect(0, 0, w, h));
            el.UpdateLayout();
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        private static string Texto(TextBlock tb)
        {
            string arquivo = "-";
            var tf = new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch);
            if (tf.TryGetGlyphTypeface(out var gt)) arquivo = Path.GetFileName(gt.FontUri.LocalPath);
            return new StringBuilder("{\"texto\":\"").Append(Esc(tb.Text)).Append("\",\"frente\":\"").Append(Cor(tb.Foreground))
                .Append("\",\"peso\":\"").Append(tb.FontWeight).Append("\",\"tamanho\":").Append(N(tb.FontSize))
                .Append(",\"numerais\":\"").Append(Typography.GetNumeralAlignment(tb)).Append("\",\"arquivo_fonte\":\"").Append(arquivo)
                .Append("\",\"visivel\":").Append(tb.IsVisible || tb.Visibility == Visibility.Visible ? "true" : "false").Append('}').ToString();
        }

        private static string Cor(Brush b) => (b as SolidColorBrush)?.Color.ToString() ?? "-";
        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);

        private static IEnumerable<T> Filhos<T>(DependencyObject pai) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(pai);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(pai, i);
                if (c is T t) yield return t;
                foreach (var d in Filhos<T>(c)) yield return d;
            }
        }

        // ---------- atalho ----------
        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_HOTKEY = 0x0312;

        private static bool Livre(uint mod, uint tecla)
        {
            if (!RegisterHotKey(IntPtr.Zero, 0x7F02, mod, tecla)) return false;
            UnregisterHotKey(IntPtr.Zero, 0x7F02);
            return true;
        }

        private static void Bombear(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); f.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(f);
        }

        private static void Atalho(string saida)
        {
            var s = Properties.Settings.Default;
            // proximo/anterior vem sem atalho; pro teste, Ctrl+F7 e Ctrl+F8 so na memoria (nada e gravado)
            s.RetratoProximoModificador = (uint)ModifierKeys.Control; s.RetratoProximoTecla = 118;
            s.RetratoAnteriorModificador = (uint)ModifierKeys.Control; s.RetratoAnteriorTecla = 119;
            s.RetratoKiller = string.Empty;
            var ids = new[] { HotKeyType.StreakVenci, HotKeyType.StreakPerdi, HotKeyType.RetratoProximo, HotKeyType.RetratoAnterior };
            var mods = new[] { s.StreakVenciModificador, s.StreakPerdiModificador, s.RetratoProximoModificador, s.RetratoAnteriorModificador };
            var teclas = new[] { s.StreakVenciTecla, s.StreakPerdiTecla, s.RetratoProximoTecla, s.RetratoAnteriorTecla };
            string Livres() => string.Join(" ", Enumerable.Range(0, 4).Select(i => Livre(mods[i], teclas[i])));
            void Mandar(int i) { PostMessage(KeyboardHook.Instance.JanelaDosAtalhos, WM_HOTKEY, (IntPtr)(int)ids[i], (IntPtr)(int)((teclas[i] << 16) | mods[i])); Bombear(300); }

            var c = StreakController.Instance;
            var o = new StringBuilder();
            o.Append("config ").Append(string.Join(" ", Enumerable.Range(0, 4).Select(i => $"{mods[i]}+{teclas[i]}"))).Append('\n');
            o.Append("livre_antes ").Append(Livres()).Append('\n');
            HotKeysController.RegistrarAtalhosStreak();
            o.Append("livre_depois_de_registrar ").Append(Livres()).Append('\n');
            int a0 = c.Streak.Atual;
            Mandar(0); Mandar(0);
            o.Append("venci_2x ").Append(c.Streak.Atual - a0).Append(' ').Append(c.Streak.Recorde >= c.Streak.Atual).Append('\n');
            int r = c.Streak.Recorde;
            Mandar(1);
            o.Append("perdi ").Append(c.Streak.Atual).Append(' ').Append(c.Streak.Recorde == r).Append('\n');
            Mandar(2);
            o.Append("proximo ").Append(s.RetratoKiller).Append('\n');
            Mandar(3);
            o.Append("anterior ").Append(s.RetratoKiller).Append('\n');
            Mandar(3);
            o.Append("anterior2 ").Append(s.RetratoKiller).Append('\n');
            HotKeysController.UnregisterAllHotKeys();
            o.Append("livre_depois_de_soltar ").Append(Livres()).Append('\n');
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }
    }
}
