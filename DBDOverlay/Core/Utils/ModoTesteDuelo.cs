using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.WindowControllers.DueloX1;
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
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Color = System.Windows.Media.Color;
using Size = System.Windows.Size;

namespace DBDOverlay.Core.Utils
{
    // Modos de teste do X1 (etapa 3d). Como os outros: sem Mutex, sem OCR, sem gravar configuracao.
    //   --teste-duelo <entrada.txt> <saida.txt>
    //       alimenta Duelo.cs com relogio falso e grava o estado depois de cada ordem
    //   --teste-x1 <pasta>
    //       desenha o overlay do X1 (a mesma DueloOverlayWindow) em varios estados e a aba do X1 (DueloTabView);
    //       grava x1.json com textos, cores e fontes
    //   --teste-atalho-x1 <saida.txt>
    //       registra os atalhos do X1 pelo caminho do app (RegistrarAtalhosDuelo), confere com o Windows que a
    //       combinacao ficou tomada, manda WM_HOTKEY 9005/9006 pra janela dos atalhos e le a fase do duelo
    public static class ModoTesteDuelo
    {
        public static bool Tentar(string[] args)
        {
            int i;
            if ((i = Array.IndexOf(args, "--teste-duelo")) >= 0) { Logica(args[i + 1], args[i + 2]); return true; }
            if ((i = Array.IndexOf(args, "--teste-x1")) >= 0) { Desenho(args[i + 1]); return true; }
            if ((i = Array.IndexOf(args, "--teste-atalho-x1")) >= 0) { Atalho(args[i + 1]); return true; }
            return false;
        }

        // ---------- logica ----------
        // Uma ordem por linha ('#' comenta). O relogio so anda com 't'.
        //   t <ms>            relogio falso vai pra <ms>
        //   menor | maior     criterio
        //   av                avancar (nomes "A" e "B")
        //   zr | zp | lh      zerar rodada, zerar placar, limpar historico
        //   ver               grava o estado
        //   hist              grava o historico salvo (TAB vira '|', fim de linha vira ';')
        //   carregar <texto>  carrega historico; no texto, '|' vira TAB e ';' vira fim de linha
        //   fmt <ms>          grava Formatar(ms) com virgula
        //   dif <a> <b>       grava FormatarDiferenca com virgula
        //   nome <lado> [texto]  grava NomeOuPadrao
        private static void Logica(string entrada, string saida)
        {
            long agora = 0;
            var d = new Duelo(() => agora);
            var o = new StringBuilder();
            foreach (var bruta in File.ReadAllLines(entrada))
            {
                var l = bruta.Split('#')[0].Trim();
                if (l.Length == 0) continue;
                var c = l.Split(new[] { ' ' }, 2);
                var resto = c.Length > 1 ? c[1] : string.Empty;
                switch (c[0])
                {
                    case "t": agora = long.Parse(resto, CultureInfo.InvariantCulture); break;
                    case "menor": d.MenorTempoVence = true; break;
                    case "maior": d.MenorTempoVence = false; break;
                    case "av": d.Avancar("A", "B"); break;
                    case "zr": d.ZerarRodada(); break;
                    case "zp": d.ZerarPlacar(); break;
                    case "lh": d.LimparHistorico(); break;
                    case "ver":
                        o.Append("ver t=").Append(agora).Append(" fase=").Append(d.Fase)
                         .Append(" ms1=").Append(d.Ms1Agora).Append(" ms2=").Append(d.Ms2Agora)
                         .Append(" venc=").Append(d.Fase == FaseDuelo.Fim ? d.Vencedor.ToString() : "-")
                         .Append(" placar=").Append(d.Vitorias1).Append(':').Append(d.Vitorias2)
                         .Append(" hist=").Append(d.Historico.Count)
                         .Append(" prox=").Append(d.ProximaAcao("A", "B").Replace(' ', '_')).Append('\n');
                        break;
                    case "hist":
                        o.Append("hist ").Append(d.HistoricoComoTexto().Replace('\t', '|').Replace('\n', ';')).Append('\n');
                        break;
                    case "carregar":
                        d.CarregarHistorico(resto.Replace('|', '\t').Replace(';', '\n'));
                        break;
                    case "fmt":
                        o.Append("fmt ").Append(resto).Append(' ').Append(Duelo.Formatar(long.Parse(resto, CultureInfo.InvariantCulture), ',')).Append('\n');
                        break;
                    case "dif":
                        {
                            var ab = resto.Split(' ');
                            o.Append("dif ").Append(resto.Replace(' ', '_')).Append(' ')
                             .Append(Duelo.FormatarDiferenca(long.Parse(ab[0], CultureInfo.InvariantCulture), long.Parse(ab[1], CultureInfo.InvariantCulture), ',')).Append('\n');
                            break;
                        }
                    case "nome":
                        {
                            var nl = resto.Split(new[] { ' ' }, 2);
                            o.Append("nome [").Append(Duelo.NomeOuPadrao(nl.Length > 1 ? nl[1] : null, int.Parse(nl[0]))).Append("]\n");
                            break;
                        }
                    default:
                        throw new InvalidDataException("linha desconhecida: " + bruta);
                }
            }
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }

        // ---------- desenho ----------
        private sealed class Estado
        {
            public string Nome, N1 = "Ana", N2 = "Bia";
            public bool Historico;
            public Action<Duelo, Action<long>> Montar;
        }

        private static void Desenho(string pasta)
        {
            Directory.CreateDirectory(pasta);
            var estados = new List<Estado>
            {
                new Estado { Nome = "pronto", Montar = (d, t) => { } },
                new Estado { Nome = "lado1_correndo", Montar = (d, t) => { t(0); d.Avancar("Ana", "Bia"); t(7050); } },
                new Estado { Nome = "lado2_dif", Montar = (d, t) => { t(0); d.Avancar("Ana", "Bia"); t(7050); d.Avancar("Ana", "Bia"); t(8000); d.Avancar("Ana", "Bia"); t(8000 + 5300); } },
                new Estado { Nome = "vencedor1", Montar = (d, t) => Rodada(d, t, 7050, 9120) },
                new Estado { Nome = "vencedor2_maior", Montar = (d, t) => { d.MenorTempoVence = false; Rodada(d, t, 7050, 9120); } },
                new Estado { Nome = "empate", Montar = (d, t) => Rodada(d, t, 7050, 7059) },
                new Estado { Nome = "com_historico", Historico = true, Montar = (d, t) => { Rodada(d, t, 7050, 9120); d.Avancar("Ana", "Bia"); Rodada(d, t, 62300, 61990); d.Avancar("Ana", "Bia"); Rodada(d, t, 5000, 5004); } },
                new Estado { Nome = "nome_longo", N1 = "Maximiliano Sobrenome Comprido", N2 = "W", Montar = (d, t) => Rodada(d, t, 3723450, 9120) },
            };
            const int w = DueloOverlayWindow.LarguraPadrao, h = DueloOverlayWindow.AlturaPadrao;
            var json = new StringBuilder("{\"overlay\":[");
            bool primeiro = true;
            foreach (var e in estados)
            {
                long agora = 0;
                var d = new Duelo(() => agora);
                e.Montar(d, ms => agora = ms);
                var janela = new DueloOverlayWindow(false);
                janela.Pintar(d, e.N1, e.N2, e.Historico);
                var conteudo = (FrameworkElement)janela.Content;
                janela.Content = null;
                var fundo = new Border { Background = new SolidColorBrush(Color.FromRgb(0x4A, 0x52, 0x5E)), Width = w, Height = h, Child = conteudo };
                var nome = $"x1_{e.Nome}.png";
                Salvar(fundo, w, h, Path.Combine(pasta, nome));

                if (!primeiro) json.Append(',');
                primeiro = false;
                json.Append("{\"estado\":\"").Append(e.Nome).Append("\",\"png\":\"").Append(nome)
                    .Append("\",\"fase\":\"").Append(d.Fase).Append("\",\"vencedor\":").Append(d.Fase == FaseDuelo.Fim ? d.Vencedor : -1)
                    .Append(",\"nome1\":").Append(Texto(janela.Nome1)).Append(",\"tempo1\":").Append(Texto(janela.Tempo1))
                    .Append(",\"nome2\":").Append(Texto(janela.Nome2)).Append(",\"tempo2\":").Append(Texto(janela.Tempo2))
                    .Append(",\"placar\":").Append(Texto(janela.Placar)).Append(",\"centro\":").Append(Texto(janela.Diferenca))
                    .Append(",\"placa1\":\"").Append(Cor(janela.Placa1.Background)).Append("\",\"placa2\":\"").Append(Cor(janela.Placa2.Background))
                    .Append("\",\"borda1\":\"").Append(Cor(janela.Placa1.BorderBrush)).Append("\",\"borda2\":\"").Append(Cor(janela.Placa2.BorderBrush))
                    .Append("\",\"historico_visivel\":").Append(janela.HistoricoCaixa.Visibility == Visibility.Visible ? "true" : "false")
                    .Append(",\"historico_linhas\":[");
                bool p2 = true;
                foreach (var g in janela.HistoricoLinhas.Children.OfType<Grid>())
                {
                    if (!p2) json.Append(',');
                    p2 = false;
                    json.Append('[').Append(string.Join(",", g.Children.OfType<TextBlock>().Select(Texto))).Append(']');
                }
                json.Append("],\"placa1_largura\":").Append(N(janela.Placa1.ActualWidth)).Append('}');
                fundo.Child = null;
                janela.Close();
            }

            // a aba do X1, no tamanho do painel da janela principal
            var aba = new DueloTabView();
            const int wa = 488, ha = 370;
            var caixa = new Border { Width = wa, Height = ha, Child = aba };
            Salvar(caixa, wa, ha, Path.Combine(pasta, "x1_aba.png"));
            json.Append("],\"aba\":{\"png\":\"x1_aba.png\",\"textos\":[")
                .Append(string.Join(",", Filhos<TextBlock>(aba).Where(t => !string.IsNullOrEmpty(t.Text)).Select(Texto)))
                .Append("]}}");
            caixa.Child = null;
            File.WriteAllText(Path.Combine(pasta, "x1.json"), json.ToString(), new UTF8Encoding(false));
        }

        private static void Rodada(Duelo d, Action<long> t, long ms1, long ms2)
        {
            t(1000); d.Avancar("Ana", "Bia"); t(1000 + ms1); d.Avancar("Ana", "Bia");
            t(50000000); d.Avancar("Ana", "Bia"); t(50000000 + ms2); d.Avancar("Ana", "Bia");
        }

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
                .Append("\",\"largura\":").Append(N(tb.ActualWidth)).Append(",\"largura_desejada\":").Append(N(Desejada(tb)))
                .Append(",\"max\":").Append(N(double.IsInfinity(tb.MaxWidth) ? -1 : tb.MaxWidth)).Append('}').ToString();
        }

        // largura que o texto pediria sem corte (pra saber se as reticencias entraram)
        private static double Desejada(TextBlock tb)
        {
            var ft = new FormattedText(tb.Text ?? string.Empty, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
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

        // A combinacao esta livre no Windows? Registra pela thread (hWnd nulo) e solta na hora.
        private static bool Livre(uint mod, uint tecla)
        {
            if (!RegisterHotKey(IntPtr.Zero, 0x7F01, mod, tecla)) return false;
            UnregisterHotKey(IntPtr.Zero, 0x7F01);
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
            uint ma = s.DueloAvancarModificador, ta = s.DueloAvancarTecla, mz = s.DueloZerarModificador, tz = s.DueloZerarTecla;
            var o = new StringBuilder();
            var d = DueloController.Instance.Duelo;
            o.Append("config avancar=").Append(ma).Append('+').Append(ta).Append(" zerar=").Append(mz).Append('+').Append(tz).Append('\n');
            o.Append("livre_antes avancar=").Append(Livre(ma, ta)).Append(" zerar=").Append(Livre(mz, tz)).Append('\n');
            HotKeysController.RegistrarAtalhosDuelo();
            o.Append("livre_depois_de_registrar avancar=").Append(Livre(ma, ta)).Append(" zerar=").Append(Livre(mz, tz)).Append('\n');
            var janela = KeyboardHook.Instance.JanelaDosAtalhos;
            o.Append("fase_inicial ").Append(d.Fase).Append('\n');
            PostMessage(janela, WM_HOTKEY, (IntPtr)(int)HotKeyType.DueloAvancar, (IntPtr)(int)((ta << 16) | ma));
            Bombear(300);
            o.Append("depois_9005 ").Append(d.Fase).Append('\n');
            PostMessage(janela, WM_HOTKEY, (IntPtr)(int)HotKeyType.DueloAvancar, (IntPtr)(int)((ta << 16) | ma));
            Bombear(300);
            o.Append("depois_9005_de_novo ").Append(d.Fase).Append('\n');
            PostMessage(janela, WM_HOTKEY, (IntPtr)(int)HotKeyType.DueloZerar, (IntPtr)(int)((tz << 16) | mz));
            Bombear(300);
            o.Append("depois_9006 ").Append(d.Fase).Append('\n');
            HotKeysController.UnregisterAllHotKeys();
            o.Append("livre_depois_de_soltar avancar=").Append(Livre(ma, ta)).Append(" zerar=").Append(Livre(mz, tz)).Append('\n');
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }
    }
}
