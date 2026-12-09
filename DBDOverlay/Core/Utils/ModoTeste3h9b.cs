using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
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
using System.Windows.Threading;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;

namespace DBDOverlay.Core.Utils
{
    // Testes da 3h-9b:
    //   --teste-3h9b <retratos> <saida>  (itens 3, 7 e 8, sem tela e sem gravar) monta os 4 layouts com os nomes longos em
    //        varios tamanhos de texto/foto e grava <saida>\3h9b.txt (uma linha por caso: tamanhos, caixas das partes em px) e
    //        PNGs de alguns casos; e a cor do P. BEST (fundo e letra da etiqueta) pra cada cor.
    //   --diag-ranking-3h9b <arquivo>    (item 2, app normal) roda o lugar proprio do ranking pelo mesmo caminho da aba
    //        (Mover, soltar o arrasto, Restaurar) e loga as janelas no arquivo.
    public static class ModoTeste3h9b
    {
        private static string diagRanking;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-ranking-3h9b");
            if (i >= 0 && i + 1 < args.Length) diagRanking = args[i + 1];
        }

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h9b");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pasta = args[i + 2];
            Directory.CreateDirectory(pasta);
            var o = new StringBuilder();
            try { Rodar(args[i + 1], pasta, o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(pasta, "3h9b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string R(Rect r) => r.IsEmpty ? "-" : $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        private static readonly string[] Layouts = { EstiloOverlay.Classico, EstiloOverlay.Lateral, EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR };

        private static void Rodar(string retratos, string pasta, StringBuilder o)
        {
            Settings.Default.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            Settings.Default.NomeDoStreak = "4K"; // o nome do streak entra na conta do Compacto
            var casos = new[] { (1.0, 1.0), (0.5, 0.5), (2.0, 2.0), (0.5, 2.0), (2.0, 0.5), (0.7, 1.5) };
            foreach (var lay in Layouts)
                foreach (var slug in new[] { StreakOverlayWindow.MaisLongo, StreakOverlayWindow.OutroLongo })
                    foreach (var (t, p) in casos)
                    {
                        var k = Killers.PorSlug(slug);
                        var arq = Killers.ProcurarRetrato(retratos, k);
                        var img = arq == null ? null : StreakOverlayWindow.Carregar(arq);
                        var c = StreakOverlayWindow.CriarCartao(lay, new StreakLogica(128, 999), k, arq, img, true, true, 999, 186, 1, t, p, "");
                        var nat = StreakOverlayWindow.TamanhoNatural(c);
                        var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, 1, t, p);
                        bool png = slug == StreakOverlayWindow.MaisLongo && ((t == 1 && p == 1) || (t == 0.7 && p == 1.5) || (t == 0.5 && p == 0.5) || (t == 2 && p == 2));
                        var cx = Medir(c, jan, png ? Path.Combine(pasta, $"{lay}_{N(t * 100)}_{N(p * 100)}.png") : null);
                        // nome cortado: largura que o nome pede sem limite x a que ficou
                        var nome = c.NomeTexto;
                        var livre = new TextBlock { Text = nome.Text, FontFamily = nome.FontFamily, FontSize = nome.FontSize, FontWeight = nome.FontWeight };
                        livre.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                        o.Append($"caso layout={lay} killer={slug} texto={N(t)} foto={N(p)} natural={N(nat.Width)}x{N(nat.Height)} janela={N(jan.Width)}x{N(jan.Height)}")
                         .Append($" nome_pede={N(livre.DesiredSize.Width)} nome_tem={N(nome.ActualWidth)} nome_fonte={N(nome.FontSize)}");
                        foreach (var kv in cx) o.Append(' ').Append(kv.Key).Append('=').Append(R(kv.Value));
                        o.Append('\n');
                    }
            // par negativo do criterio da tinta: o nome do streak descido ate encostar (vao + 2) e ate cobrir (vao + 10) a letra do nome
            foreach (var lay in new[] { EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
            {
                var k = Killers.PorSlug(StreakOverlayWindow.MaisLongo);
                var arq = Killers.ProcurarRetrato(retratos, k);
                CartaoCompacto Novo() => (CartaoCompacto)StreakOverlayWindow.CriarCartao(lay, new StreakLogica(128, 999), k, arq, arq == null ? null : StreakOverlayWindow.Carregar(arq), true, true, 999, 186, 1, 1, 1, "");
                var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, 1, 1, 1);
                var c0 = Novo(); var m0 = Medir(c0, jan, null);
                double esc = m0["nome_streak"].Height / c0.NomeStreakTexto.RenderSize.Height; // px da tela por px do TextBlock (o cartao tem escala dentro)
                double vao = m0["tinta_nome"].Top - m0["tinta_nome_streak"].Bottom;
                foreach (var mais in new[] { 2.0, 10.0 })
                {
                    var c = Novo();
                    c.NomeStreakTexto.RenderTransform = new TranslateTransform(0, (vao + mais) / esc); // RenderTransform: nao mexe no layout (Margin crescia o cartao e o Viewbox encolhia tudo)
                    var cx = Medir(c, jan, null);
                    o.Append($"negativo layout={lay} vao={N(vao)} descido={N(vao + mais)} escala={N(esc)} tinta_nome={R(cx["tinta_nome"])} tinta_nome_streak={R(cx["tinta_nome_streak"])}\n");
                }
            }
            // item 8: a cor do P. BEST (fundo e letra da etiqueta), nos 2 Compactos
            var cores = new List<string> { "", "xyz", "#12345", "#FFFFFF", "#000000", "#777777", "#767676", "#5A5A5A", "#E0E0E0", "ff8800" };
            cores.AddRange(PartesCartao.Cores);
            foreach (var lay in new[] { EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
                foreach (var cor in cores)
                {
                    var c = (CartaoCompacto)StreakOverlayWindow.CriarCartao(lay, new StreakLogica(3, 9), Killers.PorSlug("the-nurse"), null, null, true, true, 9, null, 1, 1, 1, cor);
                    var fundo = (c.EtiquetaPB.Background as SolidColorBrush)?.Color;
                    var letra = Letra(c.EtiquetaPB);
                    o.Append($"pb layout={lay} pedida={(cor.Length == 0 ? "padrao" : cor)} fundo={fundo} letra={letra}\n");
                    if (cor == "" || cor == "#2E9E4F" || cor == "#2F6FE0" || cor == "#FFFFFF") Medir(c, StreakOverlayWindow.TamanhoNatural(c), Path.Combine(pasta, $"pb_{lay}_{(cor.Length == 0 ? "padrao" : cor.TrimStart('#'))}.png"));
                }
            // a mesma cor pelo caminho da configuracao (CriarCartao sem corPB = a da aba)
            Settings.Default.StreakCorPBest = "#2F6FE0";
            var cc = (CartaoCompacto)StreakOverlayWindow.CriarCartao(EstiloOverlay.CompactoFiel, new StreakLogica(3, 9), Killers.PorSlug("the-nurse"), null, null, true, true, 9, null, 1, 1, 1);
            o.Append($"pb_config fundo={(cc.EtiquetaPB.Background as SolidColorBrush)?.Color} letra={Letra(cc.EtiquetaPB)}\n");
            Settings.Default.StreakCorPBest = "";
            // texto e foto pela configuracao (fora da faixa cai pra dentro)
            foreach (var (tc, fc) in new[] { (100, 100), (10, 999), (70, 150) })
            {
                Settings.Default.StreakTextoTamanho = tc; Settings.Default.StreakFotoTamanho = fc;
                o.Append($"config texto={tc} foto={fc} -> {N(PartesCartao.Texto)} {N(PartesCartao.Foto)}\n");
            }
            Settings.Default.StreakTextoTamanho = 100; Settings.Default.StreakFotoTamanho = 100;
            o.Append("FIM\n");
        }

        // Caixa da tinta de um TextBlock, em px da 'tela': junta o contorno de cada GlyphRun que ele desenhou (com as transformacoes)
        private static Rect Tinta(TextBlock t, Visual tela)
        {
            if (t == null || !Visivel(t)) return Rect.Empty;
            var r = Rect.Empty;
            var fora = t.TransformToAncestor(tela);
            void Juntar(Drawing d, Func<Rect, Rect> f)
            {
                if (d is DrawingGroup g)
                {
                    var tr = g.Transform;
                    Func<Rect, Rect> f2 = tr == null ? f : (x => f(tr.TransformBounds(x)));
                    foreach (var filho in g.Children) Juntar(filho, f2);
                }
                else if (d is GlyphRunDrawing gr)
                {
                    var b = gr.GlyphRun.BuildGeometry().Bounds;
                    if (!b.IsEmpty) r.Union(f(b));
                }
            }
            var dg = VisualTreeHelper.GetDrawing(t);
            if (dg != null) Juntar(dg, x => fora.TransformBounds(x));
            return r;
        }

        private static string Letra(Border b)
        {
            TextBlock Primeiro(DependencyObject d) => d is TextBlock t ? t : LogicalTreeHelper.GetChildren(d).OfType<DependencyObject>().Select(Primeiro).FirstOrDefault(x => x != null);
            return (Primeiro(b)?.Foreground as SolidColorBrush)?.Color.ToString() ?? "-";
        }

        // O cartao numa "janela" do tamanho padrao (Viewbox como a de verdade), sobre fundo escuro; caixas das partes em px
        private static Dictionary<string, Rect> Medir(CartaoBRBase c, Size jan, string png)
        {
            var vb = new Viewbox { Stretch = Stretch.Uniform, Width = jan.Width, Height = jan.Height, VerticalAlignment = VerticalAlignment.Top, Child = c };
            var tela = new Grid { Width = jan.Width, Height = jan.Height, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x23, 0x28)) };
            tela.Children.Add(vb);
            tela.Measure(new Size(jan.Width, jan.Height)); tela.Arrange(new Rect(0, 0, jan.Width, jan.Height)); tela.UpdateLayout();
            var partes = new Dictionary<string, FrameworkElement> { ["cartao"] = c, ["nome"] = c.NomeTexto, ["numero"] = c.SequenciaNumero, ["recorde"] = c.RecordeNumero, ["foto"] = c.RetratoImagem, ["placar"] = c.PlacarParte };
            if (c is CartaoCompacto cc) { partes["etiqueta"] = cc.EtiquetaPB; partes["nome_streak"] = cc.NomeStreakTexto; partes["caixa_foto"] = cc.Retrato; }
            var r = new Dictionary<string, Rect>();
            foreach (var p in partes)
                r[p.Key] = p.Value != null && Visivel(p.Value) ? p.Value.TransformToAncestor(tela).TransformBounds(new Rect(p.Value.RenderSize)) : Rect.Empty;
            // 3h-9b parte 2: a tinta (contorno dos glifos desenhados), nao a caixa do TextBlock, que tem a folga de linha
            r["tinta_nome"] = Tinta(c.NomeTexto, tela);
            if (c is CartaoCompacto c2) r["tinta_nome_streak"] = Tinta(c2.NomeStreakTexto, tela);
            if (png != null)
            {
                var rtb = new RenderTargetBitmap((int)Math.Ceiling(jan.Width), (int)Math.Ceiling(jan.Height), 96, 96, PixelFormats.Pbgra32);
                rtb.Render(tela);
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var f = File.Create(png)) enc.Save(f);
            }
            vb.Child = null;
            return r;
        }

        // fora de janela o IsVisible e sempre false: a parte e visivel se ela e os pais ate o cartao estao Visible
        private static bool Visivel(FrameworkElement e)
        {
            for (DependencyObject d = e; d != null; d = VisualTreeHelper.GetParent(d))
                if (d is UIElement u && u.Visibility != Visibility.Visible) return false;
            return true;
        }

        // ---------- item 2, app normal ----------
        public static void Rodar()
        {
            if (diagRanking == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diagRanking, log.ToString(), new UTF8Encoding(false)); }
            string J(Window w) => w == null ? "-" : $"{w.Left:0},{w.Top:0},{w.Width:0},{w.Height:0} visivel={w.IsVisible}";
            void Copiar(string de, string nome) { try { File.Copy(de, Path.Combine(Path.GetDirectoryName(diagRanking), nome), true); } catch (Exception ex) { L("copia_falhou " + ex.Message); } }
            int fase = -1;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow) || !Application.Current.MainWindow.IsLoaded) return;
                    var w = StreakController.Overlay; // cria se ainda nao existe (o mesmo getter do app)
                    var sd = Settings.Default;
                    var aba = typeof(MainWindow).GetField("streakTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Application.Current.MainWindow) as StreakTabView; // a aba existe mesmo sem estar na frente
                    var mover = aba?.FindName("MoverToggleButton") as System.Windows.Controls.Primitives.ToggleButton;
                    switch (fase++)
                    {
                        case -1: // estilo BR, rodizio ligado, 1 recorde (sem recorde o rodizio tira o ranking), overlay aberto pela aba
                            sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao(); sd.LayoutCartao = EstiloOverlay.Classico;
                            sd.RankingRodizio = true; sd.StreakRankingPos = "";
                            StreakController.Instance.RecordesKiller["the-nurse"] = 5;
                            if (aba?.FindName("AbertoToggleButton") is System.Windows.Controls.Primitives.ToggleButton ab && ab.IsChecked != true) ab.IsChecked = true;
                            w.TrocarArranjo();
                            break;
                        case 0:
                            L($"inicio estilo={sd.EstiloOverlay} layout={sd.LayoutCartao} rodizio={sd.RankingRodizio} aba={(aba != null)} pos_salva=\"{sd.StreakRankingPos}\" cartao {J(w)}");
                            w.MostrarRanking(); L($"ranking_sem_lugar {J(w)}"); w.VoltarCartao(); L($"cartao_volta {J(w)}");
                            break;
                        case 1:
                            mover.IsChecked = true; L($"mover_ligado cartao {J(w)} ranking {J(w.RankingMover)}");
                            break;
                        case 2:
                            // arrasto: a janela anda e o botao solta (o mesmo Salvar do MouseLeftButtonUp)
                            w.RankingMover.Left = 100; w.RankingMover.Top = 300; w.RankingMover.Salvar();
                            L($"arrastou_ranking pos_salva=\"{sd.StreakRankingPos}\" cartao {J(w)} ranking {J(w.RankingMover)}");
                            break;
                        case 3:
                            mover.IsChecked = false; L($"mover_desligado ranking_janela={(w.RankingMover != null)}");
                            w.MostrarRanking(); L($"ranking_com_lugar {J(w)}");
                            break;
                        case 5:
                            var f = Obs.ExportadorObs.Instance.Fontes[0]; Copiar(f.Arquivo, "obs_ranking.png"); L($"obs_ranking ret1080={f.Retangulo1080.X},{f.Retangulo1080.Y},{f.Retangulo1080.Width},{f.Retangulo1080.Height} escritas={f.Escritas}");
                            w.VoltarCartao(); L($"cartao_volta2 {J(w)}");
                            break;
                        case 7:
                            var f2 = Obs.ExportadorObs.Instance.Fontes[0]; Copiar(f2.Arquivo, "obs_cartao.png"); L($"obs_cartao ret1080={f2.Retangulo1080.X},{f2.Retangulo1080.Y},{f2.Retangulo1080.Width},{f2.Retangulo1080.Height}");
                            var tela = PosicaoSalva.Telas()[0];
                            sd.StreakRankingPos = $"{(int)tela.Right - 50},{(int)tela.Bottom - 60},400,400"; // metade pra fora: empurrado pra dentro
                            w.MostrarRanking(); L($"ranking_na_borda tela={tela.Width:0}x{tela.Height:0} {J(w)}"); w.VoltarCartao();
                            sd.StreakRankingPos = "9000,9000,400,400"; // fora de toda tela: canto do cartao (como antes)
                            w.MostrarRanking(); L($"ranking_fora_da_tela {J(w)}"); w.VoltarCartao();
                            sd.StreakRankingPos = "100,300,400,400";
                            break;
                        case 8:
                            mover.IsChecked = true; L($"mover_de_novo ranking {J(w.RankingMover)}");
                            aba.GetType().GetMethod("Restaurar_Click", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(aba, new object[] { null, null });
                            L($"restaurar pos_salva=\"{sd.StreakRankingPos}\" cartao {J(w)} ranking {J(w.RankingMover)}");
                            mover.IsChecked = false;
                            w.MostrarRanking(); L($"ranking_depois_restaurar {J(w)}"); w.VoltarCartao();
                            break;
                        case 9:
                            L("FIM"); t.Stop(); Application.Current.Shutdown();
                            break;
                    }
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }
    }
}
