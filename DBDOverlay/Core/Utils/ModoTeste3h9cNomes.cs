using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;

namespace DBDOverlay.Core.Utils
{
    // Teste da 3h-9c (item 3), sem tela e sem gravar: --teste-3h9c-nomes <retratos> <saida> monta o cartao de TODOS os
    // killers nos 4 layouts a 100% e grava um PNG de cada (<saida>\<layout>\<slug>.png) e <saida>\3h9c_nomes.txt (a
    // largura que o nome pede sem limite, a que ficou e a fonte). So usa API que ja existia antes da 3h-9c, pra compilar
    // tambem numa copia da fonte de antes e comparar PNG por PNG.
    public static class ModoTeste3h9cNomes
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h9c-nomes");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            StreakOverlayWindow.JanelaSoKillers = Array.IndexOf(args, "--janela-so-killers") >= 0; // 3h-11 etapa 4 parte 2 (P1)
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pasta = args[i + 2];
            Directory.CreateDirectory(pasta);
            var o = new StringBuilder();
            try { Rodar(args[i + 1], pasta, o); o.Append("FIM\n"); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(pasta, "3h9c_nomes.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static void Rodar(string retratos, string pasta, StringBuilder o)
        {
            Settings.Default.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            Settings.Default.NomeDoStreak = "4K";
            foreach (var lay in new[] { EstiloOverlay.Classico, EstiloOverlay.Lateral, EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
            {
                Directory.CreateDirectory(Path.Combine(pasta, lay));
                foreach (var k in Killers.Todos)
                {
                    var arq = Killers.ProcurarRetrato(retratos, k);
                    var img = arq == null ? null : StreakOverlayWindow.Carregar(arq);
                    var c = StreakOverlayWindow.CriarCartao(lay, new StreakLogica(128, 999), k, arq, img, true, true, 999, 186, 1, 1, 1, "");
                    // 3h-9d: com WR o Compacto alterna as linhas pelo relogio do processo (fade de 0,5 s); sem tempo fixo o PNG
                    // pegava cada cartao num ponto do ciclo e duas rodadas do mesmo exe davam ate ~2.340 px diferentes
                    if (c is CartaoCompacto cc) cc.MostrarNoTempo(2.5);
                    var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, 1, 1, 1);
                    var vb = new Viewbox { Stretch = Stretch.Uniform, Width = jan.Width, Height = jan.Height, VerticalAlignment = VerticalAlignment.Top, Child = c };
                    var tela = new Grid { Width = jan.Width, Height = jan.Height, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x23, 0x28)) };
                    tela.Children.Add(vb);
                    tela.Measure(new Size(jan.Width, jan.Height)); tela.Arrange(new Rect(0, 0, jan.Width, jan.Height)); tela.UpdateLayout();
                    var rtb = new RenderTargetBitmap((int)Math.Ceiling(jan.Width), (int)Math.Ceiling(jan.Height), 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(tela);
                    var enc = new PngBitmapEncoder();
                    enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, lay, k.Slug + ".png"))) enc.Save(f);
                    var nome = c.NomeTexto;
                    var livre = new TextBlock { Text = nome.Text, FontFamily = nome.FontFamily, FontSize = 16.5, FontWeight = nome.FontWeight };
                    livre.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    o.Append($"nome layout={lay} killer={k.Slug} texto=\"{nome.Text}\" pede_a_16_5={N(livre.DesiredSize.Width)} tem={N(nome.ActualWidth)} fonte={N(nome.FontSize)} max={N(nome.MaxWidth)}\n");
                    vb.Child = null;
                }
            }
        }
    }
}
