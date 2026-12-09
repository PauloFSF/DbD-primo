using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;

namespace DBDOverlay.Core.Utils
{
    // Modos de teste da etapa 3h-3a (estilo BR). Desenham/calculam e saem, sem Mutex, sem OCR, sem gravar configuracao.
    //   --teste-estilo-padrao <saida.txt>
    //       o estilo e o layout que a configuracao traz (numa copia nova do exe = o padrao) e o que o app aplica com eles
    //   --teste-estilo-br <pasta retratos> <pasta saida>
    //       desenha cada peca do estilo BR em 1920x1080 nas posicoes das previas aprovadas (B_a, B_b, B_c), troca BR <-> Primo,
    //       roda a logica do ranking (empate, entrada estragada, killer sem retrato) e grava estilo_br.json
    public static class ModoTesteEstilo
    {
        public static bool Tentar(string[] args)
        {
            int i;
            if ((i = Array.IndexOf(args, "--teste-estilo-padrao")) >= 0) { Padrao(args[i + 1]); return true; }
            if ((i = Array.IndexOf(args, "--teste-estilo-br")) >= 0) { StreakController.SemGravar = true; Desenho(args[i + 1], args[i + 2]); return true; }
            return false;
        }

        private static void Padrao(string saida)
        {
            var antes = EstiloOverlay.Atual;
            EstiloOverlay.AplicarDaConfiguracao();
            var sb = new StringBuilder();
            sb.AppendLine("config_estilo " + Settings.Default.EstiloOverlay);
            sb.AppendLine("config_layout " + Settings.Default.LayoutCartao);
            sb.AppendLine("config_ranking " + Settings.Default.RankingRodizio);
            sb.AppendLine("estilo_antes " + antes);
            sb.AppendLine("estilo_aplicado " + EstiloOverlay.Atual);
            sb.AppendLine("fonte_numero " + ((FontFamily)Application.Current.FindResource("FonteOverlayNumero")).Source);
            sb.AppendLine("normalizar_lixo " + EstiloOverlay.Normalizar("xyz") + " " + EstiloOverlay.Normalizar(null) + " " + EstiloOverlay.NormalizarLayout("??"));
            File.WriteAllText(saida, sb.ToString(), new UTF8Encoding(false));
        }

        private const int W = 1920, H = 1080;

        private static void Desenho(string pastaRetratos, string pasta)
        {
            Directory.CreateDirectory(pasta);
            var j = new StringBuilder("{");

            // ---------- logica do ranking ----------
            var empate = Recordes.Ler("the-nurse=7;the-hag=7;the-trapper=9;the-wraith=3;the-spirit=7;the-oni=1");
            var lixo = Recordes.Ler("x;the-nurse=abc;=5;the-nurse=-2;the-clown=4;the-clown=6;slug-que-nao-existe=50;the-pig=0");
            var reg = new Dictionary<string, int>();
            var r1 = Recordes.Registrar(reg, "", 5); var r2 = Recordes.Registrar(reg, "the-nurse", 3);
            var r3 = Recordes.Registrar(reg, "the-nurse", 2); var r4 = Recordes.Registrar(reg, "the-nurse", 0);
            j.Append("\"ranking_empate\":").Append(Lista(Recordes.Top(empate).Select(x => x.Slug + "=" + x.Recorde)))
             .Append(",\"ranking_lixo_lido\":\"").Append(Esc(Recordes.Escrever(lixo))).Append('"')
             .Append(",\"ranking_lixo_top\":").Append(Lista(Recordes.Top(lixo).Select(x => x.Slug + "=" + x.Recorde)))
             .Append(",\"registrar\":\"").Append($"{r1} {r2} {r3} {r4} {Recordes.Escrever(reg)}").Append('"');

            // caminho do app: escolhe o killer e vence 3x (sem gravar)
            var c = StreakController.Instance;
            c.EscolherKiller("the-nurse");
            c.Venci(); c.Venci(); c.Venci();
            j.Append(",\"controller\":\"").Append($"atual={c.Streak.Atual} nurse={(c.RecordesKiller.TryGetValue("the-nurse", out var rn) ? rn : -1)} escrito={Esc(Recordes.Escrever(c.RecordesKiller))}").Append('"');
            j.Append(",\"rodizio_pode\":\"").Append($"{StreakOverlayWindow.RodizioPode(true, true, 1, false)} {StreakOverlayWindow.RodizioPode(false, true, 1, false)} {StreakOverlayWindow.RodizioPode(true, false, 1, false)} {StreakOverlayWindow.RodizioPode(true, true, 0, false)} {StreakOverlayWindow.RodizioPode(true, true, 1, true)}").Append('"');
            j.Append(",\"icones\":\"").Append($"{PecasBR.Icone(PecasBR.Trofeu) != null} {PecasBR.Icone(PecasBR.Chama) != null}").Append('"');

            // ---------- pecas ----------
            EstiloOverlay.Aplicar(EstiloOverlay.BR);
            j.Append(",\"pecas\":[");
            var primeiro = true;
            string Achar(Killer k) => Killers.ProcurarRetrato(pastaRetratos, k);
            void Cartao(string nome, string layout, string slug, int atual, int rec, bool contador = true, bool retrato = true, string pastaUsada = null)
            {
                var k = Killers.PorSlug(slug);
                var arq = Killers.ProcurarRetrato(pastaUsada ?? pastaRetratos, k);
                var janela = new StreakOverlayWindow(false);
                var cartao = janela.PintarBR(new StreakLogica(atual, rec), k, arq, layout, contador, retrato);
                var conteudo = (FrameworkElement)janela.Content; janela.Content = null;
                var tam = StreakOverlayWindow.TamanhoNatural(cartao);
                Salvar(nome, pasta, conteudo, 1270, 40, tam.Width, tam.Height);
                var img = cartao.RetratoImagem?.Source as BitmapSource;
                if (!primeiro) j.Append(','); primeiro = false;
                j.Append("{\"peca\":\"").Append(nome).Append("\",\"png\":\"").Append(nome).Append(".png\",\"layout\":\"").Append(cartao.Layout)
                 .Append("\",\"estado_retrato\":\"").Append(cartao.EstadoRetrato).Append("\",\"imagem_px\":").Append(img?.PixelWidth ?? 0)
                 .Append(",\"perks_visivel\":").Append(B(cartao.Perks.Visibility == Visibility.Visible)).Append(",\"perks_existem\":").Append(cartao.Perks.Children.Count)
                 .Append(",\"retrato_visivel\":").Append(B(cartao.RetratoParte.Visibility == Visibility.Visible))
                 .Append(",\"placar_visivel\":").Append(B(cartao.PlacarParte.Visibility == Visibility.Visible))
                 .Append(",\"nome\":\"").Append(Esc(cartao.NomeTexto.Text)).Append("\",\"seq\":\"").Append(cartao.SequenciaNumero.Text)
                 .Append("\",\"rec\":\"").Append(cartao.RecordeNumero.Text).Append("\",\"largura\":").Append(N(tam.Width)).Append(",\"altura\":").Append(N(tam.Height))
                 .Append(",\"fontes\":").Append(Lista(Fontes(cartao))).Append(",\"textos\":").Append(Lista(Textos(cartao))).Append('}');
                janela.Close();
            }
            Cartao("br_classico", EstiloOverlay.Classico, "the-nurse", 6, 7);
            Cartao("br_lateral", EstiloOverlay.Lateral, "the-nurse", 0, 9);
            Cartao("br_classico_grande", EstiloOverlay.Classico, "the-trapper", 123, 1456);
            Cartao("br_classico_sem_retrato", EstiloOverlay.Classico, "the-wraith", 2, 5, pastaUsada: Path.Combine(pasta, "pasta_que_nao_existe"));
            Cartao("br_lateral_sem_killer", EstiloOverlay.Lateral, "", 1, 1);
            Cartao("br_classico_so_placar", EstiloOverlay.Classico, "the-nurse", 3, 4, retrato: false);
            Cartao("br_lateral_nada_ligado", EstiloOverlay.Lateral, "the-nurse", 3, 4, contador: false, retrato: false);

            // ranking: com empate e um killer sem retrato (o Espirito: o achador devolve null, como arquivo faltando)
            void Ranking(string nome, Dictionary<string, int> dados)
            {
                var janela = new StreakOverlayWindow(false);
                var r = janela.PintarRanking(Recordes.Top(dados), k => k.Slug == "the-spirit" ? null : Achar(k));
                var conteudo = (FrameworkElement)janela.Content; janela.Content = null;
                var tam = StreakOverlayWindow.TamanhoNatural(r);
                Salvar(nome, pasta, conteudo, 1570 - 24, 250 - 6, tam.Width, tam.Height);
                j.Append(",{\"peca\":\"").Append(nome).Append("\",\"png\":\"").Append(nome).Append(".png\",\"ordem\":").Append(Lista(r.Ordem))
                 .Append(",\"retratos\":").Append(Lista(r.EstadosRetrato)).Append(",\"largura\":").Append(N(tam.Width)).Append(",\"altura\":").Append(N(tam.Height))
                 .Append(",\"fontes\":").Append(Lista(Fontes(r))).Append(",\"textos\":").Append(Lista(Textos(r))).Append('}');
                janela.Close();
            }
            Ranking("br_ranking", Recordes.Ler("the-nurse=31;the-spirit=24;the-slasher=19;the-huntress=12;the-wraith=9;the-hag=2"));
            Ranking("br_ranking_empate", empate);
            Ranking("br_ranking_vazio", new Dictionary<string, int>());

            // ganchos e timers (B_b): a mesma KillerOverlayWindow, no BR e depois no Primo (troca em tempo de execucao)
            Ganchos("br_ganchos", pasta, j);
            EstiloOverlay.Aplicar(EstiloOverlay.Primo);
            Ganchos("primo_ganchos", pasta, j);
            var jp = new StreakOverlayWindow(false);
            jp.Pintar(new StreakLogica(6, 7), Killers.PorSlug("the-nurse"), Achar(Killers.PorSlug("the-nurse")), true, true);
            var cp = (FrameworkElement)jp.Content; jp.Content = null;
            Salvar("primo_cartao", pasta, cp, 1584, 40, StreakOverlayWindow.LarguraPadrao, StreakOverlayWindow.AlturaPadrao);
            j.Append(",{\"peca\":\"primo_cartao\",\"png\":\"primo_cartao.png\",\"estado_retrato\":\"").Append(jp.EstadoRetrato)
             .Append("\",\"primo_visivel\":").Append(B(jp.PrimoVista.Visibility == Visibility.Visible)).Append(",\"br_visivel\":").Append(B(jp.BRVista.Visibility == Visibility.Visible)).Append('}');
            jp.Close();
            EstiloOverlay.Aplicar(EstiloOverlay.BR);
            j.Append("],\"estilo_no_fim\":\"").Append(EstiloOverlay.Atual).Append("\"}");
            File.WriteAllText(Path.Combine(pasta, "estilo_br.json"), j.ToString(), new UTF8Encoding(false));
        }

        private static void Ganchos(string nome, string pasta, StringBuilder j)
        {
            Settings.Default.Is2v8Mode = false; // so memoria
            var janela = new KillerOverlayWindow(false);
            var exemplos = new[] { (1, new VisualTimer { Fase = FaseTimer.Contando, Segundos = 8.7 }), (2, new VisualTimer { Fase = FaseTimer.Parado }), (0, new VisualTimer { Fase = FaseTimer.Parado }), (1, new VisualTimer { Fase = FaseTimer.Resistencia, Segundos = 4.2 }) };
            for (int s = 0; s < exemplos.Length; s++) KillerOverlayController.AplicarVisual(janela, s, exemplos[s].Item1, exemplos[s].Item2, 100, false, ',');
            var conteudo = (FrameworkElement)janela.Content; janela.Content = null;
            Salvar(nome, pasta, conteudo, 24, 410, 212, 352);
            var g = janela.GetHooksLabel(SurvivorNumber.N1);
            var t = janela.GetTimerLabel(SurvivorNumber.N1);
            var g2 = janela.GetHooksLabel(SurvivorNumber.N2);
            var tr = janela.GetTimerLabel(SurvivorNumber.N4);
            string Info(Label l) => $"{l.Content}|{Arquivo(l.FontFamily, l.FontWeight)}|{Cor(l.Foreground)}|{Cor(l.GetBorderBg())}|{Cor(l.GetBorderBrush())}|{l.GetBorderEsp()}";
            j.Append(",{\"peca\":\"").Append(nome).Append("\",\"png\":\"").Append(nome).Append(".png\",\"estilo\":\"").Append(EstiloOverlay.Atual)
             .Append("\",\"gancho1\":\"").Append(Esc(Info(g))).Append("\",\"gancho2\":\"").Append(Esc(Info(g2))).Append("\",\"timer1\":\"").Append(Esc(Info(t)))
             .Append("\",\"timer_resistencia\":\"").Append(Esc(Info(tr))).Append("\"}");
            janela.Close();
        }

        private static Brush GetBorderBg(this Label l) { l.ApplyTemplate(); return l.Template.FindName("LabelBorder", l) is Border b ? b.Background : null; }
        private static Brush GetBorderBrush(this Label l) { l.ApplyTemplate(); return l.Template.FindName("LabelBorder", l) is Border b ? b.BorderBrush : null; }
        private static string GetBorderEsp(this Label l) { l.ApplyTemplate(); return l.Template.FindName("LabelBorder", l) is Border b ? b.BorderThickness.Left.ToString(CultureInfo.InvariantCulture) : "-"; }

        // A peca no lugar da previa, sobre um fundo escuro de 1920x1080
        private static void Salvar(string nome, string pasta, FrameworkElement peca, double x, double y, double w, double h)
        {
            var tela = new Canvas { Width = W, Height = H, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x23, 0x28)) };
            peca.Width = w; peca.Height = h;
            Canvas.SetLeft(peca, x); Canvas.SetTop(peca, y);
            tela.Children.Add(peca);
            tela.Measure(new Size(W, H)); tela.Arrange(new Rect(0, 0, W, H)); tela.UpdateLayout();
            var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(tela);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(Path.Combine(pasta, nome + ".png"))) enc.Save(f);
            tela.Children.Clear();
        }

        private static IEnumerable<DependencyObject> Todos(DependencyObject pai)
        {
            foreach (var f in LogicalTreeHelper.GetChildren(pai).OfType<DependencyObject>())
            {
                yield return f;
                foreach (var n in Todos(f)) yield return n;
            }
        }

        private static IEnumerable<string> Fontes(DependencyObject raiz) =>
            Todos(raiz).OfType<TextBlock>().Select(t => Arquivo(t.FontFamily, t.FontWeight) + "@" + t.FontWeight).Distinct().OrderBy(s => s);

        // texto visivel: TextBlock sozinho ou o texto inteiro dos espacados (Tag); letras soltas dos espacados ficam de fora
        private static IEnumerable<string> Textos(DependencyObject raiz) =>
            Todos(raiz).Select(o => o is StackPanel sp && sp.Tag is string s ? s : o is TextBlock tb && !(LogicalTreeHelper.GetParent(tb) is StackPanel p && p.Tag is string) ? tb.Text : null)
                       .Where(s => !string.IsNullOrEmpty(s));

        private static string Arquivo(FontFamily f, FontWeight w)
        {
            var tf = new Typeface(f, FontStyles.Normal, w, FontStretches.Normal);
            return tf.TryGetGlyphTypeface(out var gt) ? Path.GetFileName(gt.FontUri.LocalPath) : "-";
        }

        private static string Cor(Brush b) => (b as SolidColorBrush)?.Color.ToString() ?? (b == null ? "-" : b.GetType().Name);
        private static string B(bool v) => v ? "true" : "false";
        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        private static string Lista(IEnumerable<string> l) => "[" + string.Join(",", l.Select(s => "\"" + Esc(s) + "\"")) + "]";
    }
}
