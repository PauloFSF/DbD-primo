using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Modo de teste da etapa 3h-3b (janela de configuracao BR e nome do killer PT/EN). Sem Mutex, sem OCR, sem gravar
    // streak/fila (SemGravar); roda numa copia do exe. Grava <saida>\3h3b.txt e os prints:
    //   aba_<nome>.png (janela inteira, 940x580), streak_inteira.png (a aba Streak de cima a baixo),
    //   nome_<PT|EN|PT2>_<layout>.png e fila_<idioma>.png, obs_<idioma>\*.png (o exportador do OBS).
    //   --teste-3h3b <pasta retratos> <saida>
    public static class ModoTeste3h3b
    {
        private static readonly string[] Abas = { "MapOverlayTab", "KillerOverlayTab", "DueloTab", "StreakTab", "SettingsTab", "AboutTab" };

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h3b");
            if (i < 0) return false;
            FilaController.SemGravar = true;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var o = new StringBuilder();
            var saida = args[i + 2];
            Directory.CreateDirectory(saida);
            try { Rodar(args[i + 1], saida, o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(saida, "3h3b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static void L(StringBuilder o, params object[] v) => o.Append(string.Join("\t", v.Select(x => Convert.ToString(x, CultureInfo.InvariantCulture)))).Append('\n');

        private static void Rodar(string retratos, string saida, StringBuilder o)
        {
            var s = Settings.Default;
            L(o, "padrao_idioma", s.NomeKillerIdioma);
            L(o, "padrao_declarado", s.Properties["NomeKillerIdioma"]?.DefaultValue);
            s.RetratosPasta = retratos;
            s.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            s.LayoutCartao = EstiloOverlay.Classico;
            s.RankingRodizio = false;
            s.StreakOverlayAberto = true; s.StreakMostrarContador = true; s.StreakMostrarRetrato = true;
            s.FilaBarraAberta = true;
            s.StreakOverlayRect = string.Empty; s.FilaOverlayRect = string.Empty;
            s.FilaPedidos = "the-legion=45/90;the-nightmare=645/673";
            Killers.AplicarIdiomaDosNomes(Killers.IdiomaPt);

            // ---------- janela de configuracao: um print por aba ----------
            var w = new MainWindow { WindowStartupLocation = WindowStartupLocation.Manual, Left = 10, Top = 10 };
            Application.Current.MainWindow = w;
            w.Show();
            Bombear(800);
            var raiz = (FrameworkElement)w.Content;
            L(o, "janela", $"{w.ActualWidth:0}x{w.ActualHeight:0}", "fonte", w.FontFamily.Source);
            var mdl2 = new Typeface("Segoe MDL2 Assets");
            mdl2.TryGetGlyphTypeface(out var gt);
            // 3h-11: so as abas que aparecem no menu (Ganchos e X1 ficam escondidas com FuncoesAntigas.GanchosEX1 = false)
            var visiveis = Abas.Where(a => ((RadioButton)w.FindName(a)).Visibility == Visibility.Visible).ToArray();
            foreach (var n in Abas.Except(visiveis)) L(o, "aba_escondida", n);
            foreach (var n in visiveis)
            {
                var rb = (RadioButton)w.FindName(n);
                if (rb.Tag is string g) L(o, "icone", n, "glifo", ((int)g[0]).ToString("X4"), gt != null && gt.CharacterToGlyphMap.ContainsKey(g[0]) ? "tem" : "falta");
                else L(o, "icone", n, rb.Tag is Geometry geo && !geo.IsEmpty() ? "svg" : "vazio");
            }
            foreach (var n in visiveis)
            {
                var rb = (RadioButton)w.FindName(n);
                rb.IsChecked = true;
                Bombear(600);
                Salvar(raiz, Path.Combine(saida, $"aba_{n}.png"));
                var vc = (ContentControl)w.FindName("ViewContent");
                var aba = (FrameworkElement)vc.Content;
                L(o, "titulo", n, ((TextBlock)w.FindName("PaginaTitulo")).Text);
                // o bloco "Aparencia do programa" (1o da aba Configuracoes) empurra o resto pra baixo; o conferir_tema
                // compara o resto com a base deslocada: topo do bloco na foto, o deslocamento (ate o titulo seguinte) e o ScrollViewer
                if (aba.FindName("BlocoAparencia") is FrameworkElement bl && aba.FindName("ConfigScroll") is ScrollViewer sv)
                {
                    var pb = bl.TransformToAncestor(raiz).Transform(new Point(0, 0)); var ps = sv.TransformToAncestor(raiz).Transform(new Point(0, 0));
                    var prox = (FrameworkElement)((Panel)bl.Parent).Children[((Panel)bl.Parent).Children.IndexOf(bl) + 1];
                    var pp = prox.TransformToAncestor(raiz).Transform(new Point(0, 0));
                    L(o, "bloco_aparencia", $"{pb.Y:0.##}", $"{pp.Y - pb.Y:0.##}", $"{pp.Y:0.##}",
                      $"{ps.X:0.##},{ps.Y:0.##},{ps.X + sv.ActualWidth:0.##},{ps.Y + sv.ActualHeight:0.##}", $"{sv.ViewportWidth:0.##}", $"{sv.ComputedVerticalScrollBarVisibility}");
                }
                // v1.3.1 (J6): o titulo "Overlays" entra entre a grade do Idioma e a do Estilo e empurra o resto pra baixo. Linha:
                // titulo_overlays <y onde a faixa entra = fim da grade do Idioma> <deslocamento = topo novo do Estilo - (fim do Idioma + 4,
                // a margem que a grade do Estilo tinha na v1.3)> <y do titulo> <irmao seguinte tem o EstiloComboBox> <mesmo estilo do "Idioma do jogo">
                var tbs = Descendentes(aba).OfType<TextBlock>().ToList();
                var tOv = tbs.FirstOrDefault(t => t.Text == "Overlays"); var tId = tbs.FirstOrDefault(t => t.Text == "Idioma do jogo");
                if (tOv != null && tId != null && tOv.Parent is Panel pai && aba.FindName("EstiloComboBox") is FrameworkElement ecb)
                {
                    int i = pai.Children.IndexOf(tOv);
                    var ant = (FrameworkElement)pai.Children[i - 1]; var seg = (FrameworkElement)pai.Children[i + 1];
                    double yAnt = ant.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y + ant.ActualHeight + ant.Margin.Bottom;
                    double ySeg = seg.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
                    double yT = tOv.TransformToAncestor(raiz).Transform(new Point(0, 0)).Y;
                    bool igual = tOv.FontSize == tId.FontSize && Equals(tOv.FontFamily, tId.FontFamily) && tOv.FontWeight == tId.FontWeight
                                 && tOv.Margin == tId.Margin && Equals(tOv.Foreground, tId.Foreground) && tOv.HorizontalAlignment == tId.HorizontalAlignment;
                    L(o, "titulo_overlays", $"{yAnt:0.##}", $"{ySeg - yAnt - 4:0.##}", $"{yT:0.##}", Descendentes(seg).Contains(ecb), igual,
                      $"{tOv.FontSize:0.##}", tOv.FontFamily.Source, tOv.FontWeight, tOv.Margin, $"{tOv.ActualHeight:0.##}");
                }
                else if (n == "SettingsTab") L(o, "titulo_overlays", "ausente");
                foreach (var fe in Descendentes(aba).OfType<FrameworkElement>().Where(f => !string.IsNullOrEmpty(f.Name)))
                    L(o, "ctl", n, fe.Name, fe.GetType().Name);
                foreach (var cb in Descendentes(aba).OfType<ComboBox>().Where(c => c.IsVisible)) Combo(o, n, cb);
                // pontos pra medir a cor no print (coordenadas no print da janela)
                L(o, "ponto", n, "fundo", 929, 420);
                L(o, "ponto", n, "barra", 116, 505);
                var p = rb.TransformToAncestor(raiz).Transform(new Point(0, 0));
                L(o, "ponto", n, "item_escolhido", (int)(p.X + rb.ActualWidth - 12), (int)(p.Y + 6));
                L(o, "ponto", n, "barrinha", (int)(p.X + 1), (int)(p.Y + rb.ActualHeight / 2));
                var cartao = n == "StreakTab" ? Descendentes(aba).OfType<Border>().FirstOrDefault(b => b.Style == (Style)w.FindResource("CfgCartaoStyle"))
                                              : (Border)w.FindName("Moldura");
                if (cartao != null)
                {
                    var c = cartao.TransformToAncestor(raiz).Transform(new Point(0, 0));
                    L(o, "ponto", n, "cartao_topo", (int)(c.X + cartao.ActualWidth / 2), (int)(c.Y + 3));
                }
                foreach (var tb in Descendentes(aba).OfType<ToggleButton>().Where(t => t.IsVisible && !(t.TemplatedParent is ComboBox)))
                {
                    var trilho = tb.Template.FindName("Trilho", tb) as FrameworkElement;
                    if (trilho == null) continue;
                    var q = trilho.TransformToAncestor(raiz).Transform(new Point(0, 0));
                    if (q.Y < 0 || q.Y > raiz.ActualHeight - 30) continue; // fora da parte visivel (rolagem)
                    L(o, "ponto", n, tb.IsChecked == true ? "chave_lig" : "chave_desl", (int)(q.X + 7), (int)(q.Y + trilho.ActualHeight / 2));
                }
                if (n == "StreakTab")
                {
                    var secoes = (StackPanel)aba.FindName("StreakSecoes");
                    foreach (var b in secoes.Children.OfType<Border>())
                    {
                        var t = Descendentes(b).OfType<TextBlock>().FirstOrDefault();
                        L(o, "secao", t?.Text, $"{b.ActualHeight:0}");
                    }
                    Salvar(secoes, Path.Combine(saida, "streak_inteira.png"));
                    var sl = (Slider)aba.FindName("TamanhoSlider");
                    L(o, "slider_estilo", sl.Style == (Style)w.FindResource("Horizontal_Slider") ? "BR" : "outro");
                }
            }

            // ---------- nome do killer PT/EN nos 5 overlays (Classico, Lateral, Compacto fiel/BR, fila, PNG do OBS) ----------
            ((RadioButton)w.FindName("StreakTab")).IsChecked = true;
            StreakController.Instance.EscolherKiller("the-legion");
            var streak = StreakController.Overlay; streak.Show();
            var fila = FilaController.Overlay; fila.Show();
            Bombear(500);
            var ex = ExportadorObs.Instance;
            var aba2 = (FrameworkElement)((ContentControl)w.FindName("ViewContent")).Content;
            foreach (var id in new[] { "PT", "EN", "PT2" })
            {
                Killers.AplicarIdiomaDosNomes(id == "EN" ? Killers.IdiomaEn : Killers.IdiomaPt);
                Bombear(400);
                // sem chamar TrocarArranjo: o overlay aberto tem que trocar o nome sozinho (o cartao esta no Classico)
                L(o, "nomes_auto", id, "Classico", string.Join("|", Textos(streak)));
                L(o, "nomes_auto", id, "fila", string.Join("|", Textos(fila)));
                foreach (var lay in EstiloOverlay.Layouts)
                {
                    s.LayoutCartao = lay;
                    streak.TrocarArranjo();
                    Bombear(400);
                    L(o, "nomes", id, lay, string.Join("|", Textos(streak)));
                    Salvar((FrameworkElement)streak.Content, Path.Combine(saida, $"nome_{id}_{lay}.png"));
                }
                L(o, "nomes", id, "fila", string.Join("|", Textos(fila)));
                Salvar((FrameworkElement)fila.Content, Path.Combine(saida, $"fila_{id}.png"));
                var grade = (Panel)aba2.FindName("GradePanel");
                L(o, "nomes", id, "grade", string.Join("|", Textos(grade).Take(12)));
                // PNG do OBS com o cartao Classico
                s.LayoutCartao = EstiloOverlay.Classico;
                streak.TrocarArranjo();
                Bombear(300);
                ex.Pasta = Path.Combine(saida, "obs_" + id);
                ex.LimparAoFechar = false; // 3h-8c parte 4: o teste le os PNGs depois de fechar
                Directory.CreateDirectory(ex.Pasta);
                foreach (var f in Directory.GetFiles(ex.Pasta)) File.Delete(f);
                foreach (var f in ex.Fontes) { f.Ultimo = null; f.Pendente = true; }
                ex.Iniciar();
                Bombear(1800);
                ex.Parar();
                L(o, "obs", id, string.Join(" ", Directory.GetFiles(ex.Pasta, "*.png").Select(Path.GetFileName)));
            }
            L(o, "fim", "ok");
        }

        private static void Combo(StringBuilder o, string aba, ComboBox cb)
        {
            cb.ApplyTemplate();
            var cs = cb.Template?.FindName("ContentSite", cb) as ContentPresenter;
            if (cs == null) { L(o, "combo", aba, cb.Name, "sem_ContentSite"); return; }
            var slot = LayoutInformation.GetLayoutSlot(cs);
            var cabe = slot.Width - cs.Margin.Left - cs.Margin.Right;
            var tb = Descendentes(cs).OfType<TextBlock>().FirstOrDefault();
            double precisa = 0; string texto = cb.SelectionBoxItem?.ToString() ?? "";
            if (tb != null) { tb.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); precisa = tb.DesiredSize.Width; }
            var temNenhum = cb.Items.Cast<object>().Any(x => x?.ToString() == "-Nenhum-");
            double nenhum = temNenhum ? Largura("-Nenhum-", cb) : 0;
            L(o, "combo", aba, string.IsNullOrEmpty(cb.Name) ? "(sem nome)" : cb.Name, texto.Replace('\t', ' '), $"{precisa:0.0}", $"{cabe:0.0}", $"{nenhum:0.0}",
              $"{cb.ActualWidth:0}", cb.FontFamily.Source, $"{cb.FontSize:0}");
        }

        private static double Largura(string t, ComboBox cb)
        {
            var ft = new FormattedText(t, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
                new Typeface(cb.FontFamily, cb.FontStyle, cb.FontWeight, cb.FontStretch), cb.FontSize, Brushes.White, 1.0);
            return ft.WidthIncludingTrailingWhitespace;
        }

        private static IEnumerable<string> Textos(DependencyObject r) =>
            Descendentes(r).OfType<TextBlock>().Where(t => t.IsVisible && !string.IsNullOrWhiteSpace(t.Text)).Select(t => t.Text.Replace('\t', ' ').Replace('\n', ' '));

        private static IEnumerable<DependencyObject> Descendentes(DependencyObject r)
        {
            if (r == null) yield break;
            int n = VisualTreeHelper.GetChildrenCount(r);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(r, i);
                yield return c;
                foreach (var d in Descendentes(c)) yield return d;
            }
        }

        private static void Salvar(FrameworkElement e, string arq)
        {
            int lw = Math.Max(1, (int)Math.Ceiling(e.ActualWidth)), lh = Math.Max(1, (int)Math.Ceiling(e.ActualHeight));
            var rtb = new RenderTargetBitmap(lw, lh, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(e);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arq)) enc.Save(f);
        }

        private static void Bombear(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (x, y) => { t.Stop(); f.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(f);
        }
    }
}
