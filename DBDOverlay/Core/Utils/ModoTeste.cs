using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;
using DBDOverlay.Core.Extensions;
using DBDOverlay.Images.Maps;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FontFamily = System.Windows.Media.FontFamily;
using Size = System.Windows.Size;

namespace DBDOverlay.Core.Utils
{
    // Modos de teste por linha de comando. Não pegam o Mutex, não gravam configuração e não abrem o OCR.
    //   --teste-grade <pasta> <largura> <altura> [--sem-grade] <recurso>...
    //       desenha cada mapa com o MESMO MapaComGrade da janela do mapa e grava PNG + grade_<l>x<a>.json
    //   --diag-fonte <arquivo>   (roda o app normal) grava a fonte que o WPF resolveu em cada texto da janela principal
    public static class ModoTeste
    {
        public static string DiagFonte { get; private set; }

        public static bool TentarGrade(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-grade");
            if (i < 0) return false;
            var pasta = args[i + 1];
            int w = int.Parse(args[i + 2], CultureInfo.InvariantCulture), h = int.Parse(args[i + 3], CultureInfo.InvariantCulture);
            bool ligada = !args.Contains("--sem-grade");
            var recursos = args.Skip(i + 4).Where(a => !a.StartsWith("--")).ToList();
            Directory.CreateDirectory(pasta);

            var json = new StringBuilder();
            json.Append("{\"largura\":").Append(w).Append(",\"altura\":").Append(h).Append(",\"grade\":").Append(ligada ? "true" : "false").Append(",\"mapas\":[");
            bool primeiro = true;
            foreach (var recurso in recursos)
            {
                var bruto = MapImages.ResourceManager.GetObject(recurso) as Bitmap;
                bool cartao = bruto == null || recurso == MapNamesContainer.Empty || recurso == MapNamesContainer.NotReady;
                AnaliseMapa analise = null;
                ImageSource fonte;
                using (var imagem = bruto ?? MapImages.NotReady)
                {
                    if (!cartao) analise = AnaliseMapa.Analisar(imagem);
                    fonte = imagem.ToBitmapImage();
                }
                var el = new MapaComGrade();
                el.Definir(fonte, analise, ligada);
                el.Measure(new Size(w, h));
                el.Arrange(new Rect(0, 0, w, h));
                el.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(el);
                var nome = $"{recurso}_{w}x{h}{(ligada ? "" : "_semgrade")}.png";
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var f = File.Create(Path.Combine(pasta, nome))) enc.Save(f);

                if (!primeiro) json.Append(',');
                primeiro = false;
                var L = el.UltimoLayout;
                json.Append("{\"recurso\":\"").Append(recurso).Append("\",\"png\":\"").Append(nome)
                    .Append("\",\"existe\":").Append(bruto != null ? "true" : "false")
                    .Append(",\"cartao\":").Append(cartao ? "true" : "false")
                    .Append(",\"analise\":").Append(analise != null ? "true" : "false");
                if (analise != null)
                    json.Append(",\"ms\":").Append(N(analise.Milissegundos))
                        .Append(",\"caixa\":[").Append(N(analise.Caixa.Left)).Append(',').Append(N(analise.Caixa.Top)).Append(',')
                        .Append(N(analise.Caixa.Right)).Append(',').Append(N(analise.Caixa.Bottom)).Append(']');
                json.Append(",\"desenhou\":").Append(L != null ? "true" : "false");
                if (L != null)
                {
                    json.Append(",\"fonte\":").Append(N(L.TamanhoFonte)).Append(",\"lado\":").Append(N(L.Lado)).Append(",\"linhas\":[");
                    json.Append(string.Join(",", L.Linhas.Select(s => $"[{(s.Vertical ? 1 : 0)},{N(s.Posicao)},{N(s.De)},{N(s.Ate)}]")));
                    json.Append("],\"plaquinhas\":[");
                    json.Append(string.Join(",", L.Plaquinhas.Select(p =>
                        $"{{\"n\":{p.Numero},\"x\":{N(p.X)},\"y\":{N(p.Y)},\"lado\":{N(p.Lado)},\"branco\":{N(p.FracBranco)},\"preto\":{N(p.FracPreto)},\"dentro\":{N(p.FracDentro)},\"desviou\":{(p.Desviou ? "true" : "false")},\"livre\":{(p.Livre ? "true" : "false")}}}")));
                    json.Append("],\"regioes\":[");
                    double sx = (double)w / analise.Largura, sy = (double)h / analise.Altura;
                    json.Append(string.Join(",", analise.Regioes.Select(g =>
                        $"{{\"n\":{MedidasGrade.Ordem[g.Linha][g.Coluna]},\"area\":{N(g.FracArea)},\"forma\":[{N(g.Forma.Left * sx)},{N(g.Forma.Top * sy)},{N(g.Forma.Right * sx)},{N(g.Forma.Bottom * sy)}]}}")));
                    json.Append(']');
                }
                json.Append('}');
            }
            json.Append("]}");
            File.WriteAllText(Path.Combine(pasta, $"grade_{w}x{h}{(ligada ? "" : "_semgrade")}.json"), json.ToString(), new UTF8Encoding(false));
            return true;
        }

        // 3h-10f: os modos de teste que voltam antes do LerDiag (3h-6) leem so o arquivo da frente
        public static void LerFrente(string[] args)
        {
            int f = Array.IndexOf(args, "--diag-primeiro-plano");
            if (f >= 0 && f + 1 < args.Length) diagArquivoFrente = args[f + 1];
        }

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-fonte");
            if (i >= 0 && i + 1 < args.Length) DiagFonte = args[i + 1];
            DiagAbaX1 = Array.IndexOf(args, "--diag-aba-x1") >= 0;
            DiagAbaStreak = Array.IndexOf(args, "--diag-aba-streak") >= 0;
            DiagOverlays = Array.IndexOf(args, "--diag-overlays") >= 0;
            int r = Array.IndexOf(args, "--diag-excecao-repetida");
            if (r >= 0 && r + 1 < args.Length) int.TryParse(args[r + 1], out diagRepetida);
            diagErroUi = Array.IndexOf(args, "--diag-erro-ui") >= 0;
            int m = Array.IndexOf(args, "--diag-rodizio-ms"); // 3h-8c parte 2: sinal de teste do rodizio
            if (m >= 0 && m + 1 < args.Length && int.TryParse(args[m + 1], out var ms) && ms > 0) DiagRodizioMs = ms;
            ModoTeste3h8c2.LerDiag(args);
            ModoTeste3h9a.LerDiag(args); // 3h-9a
            ModoTeste3h9b.LerDiag(args); // 3h-9b
            ModoTeste3h10a.LerDiag(args); // 3h-10a
            ModoTeste3h10b.LerDiag(args); // 3h-10b
            ModoTeste3h10c.LerDiag(args); // 3h-10c
            ModoTeste3h10d.LerDiag(args); // 3h-10d
            ModoTeste3h11a.LerDiag(args); // 3h-11
            ModoTeste3h11b.LerDiag(args); // 3h-11 etapa 2
            ModoTeste3h11c.LerDiag(args); // 3h-11 etapa 3
            ModoTeste3h9c.LerDiag(args); // 3h-9c
            // 3h-8c parte 3 (roda o app normal): --diag-primeiro-plano <arquivo> = o vigia le o pid "da frente" desse arquivo
            // (o teste escreve o pid de um processo que ja fechou, ou "erro"); --diag-jogo <nome> = esse processo conta como o
            // jogo; --diag-pasta-obs <pasta> = os PNGs do OBS vao pra essa pasta (o teste nao toca na pasta de verdade)
            int f = Array.IndexOf(args, "--diag-primeiro-plano");
            if (f >= 0 && f + 1 < args.Length) diagArquivoFrente = args[f + 1];
            int j = Array.IndexOf(args, "--diag-jogo");
            if (j >= 0 && j + 1 < args.Length) diagJogo = args[j + 1];
            int o = Array.IndexOf(args, "--diag-pasta-obs");
            if (o >= 0 && o + 1 < args.Length) DiagPastaObs = args[o + 1];
            int l = Array.IndexOf(args, "--diag-layout-ida-volta");
            if (l >= 0 && l + 1 < args.Length) diagIdaVolta = args[l + 1];
        }

        // 3h-8c parte 3: --diag-layout-ida-volta X = 2 s depois de abrir troca o layout do cartao pra X (o caminho da caixa da
        // aba, sem ranking na tela), 3 s depois volta pro de antes; loga a janela em cada ponto (o teste mede a janela de verdade)
        private static string diagIdaVolta;
        public static void RodarDiag3h8c3()
        {
            if (diagIdaVolta == null) return;
            var s = DBDOverlay.Properties.Settings.Default;
            string antes = null; int passo = 0;
            var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
            t.Tick += (o, e) =>
            {
                if (!DBDOverlay.Core.WindowControllers.Streak.StreakController.OverlayCriado) return;
                var w = DBDOverlay.Core.WindowControllers.Streak.StreakController.Overlay;
                passo++;
                if (passo == 2) { antes = s.LayoutCartao; s.LayoutCartao = diagIdaVolta; w.TrocarArranjo(); }
                else if (passo == 5) { s.LayoutCartao = antes; w.TrocarArranjo(); t.Stop(); }
                else return;
                Logger.Info($"diag 3h-8c3: layout {s.LayoutCartao} janela {w.Left:0},{w.Top:0},{w.Width:0},{w.Height:0}");
            };
            t.Start();
        }

        private static string diagArquivoFrente, diagJogo;
        public static string DiagPastaObs { get; private set; }
        public static bool EhJogoDeTeste(string processo) => diagJogo != null && string.Equals(processo, diagJogo, StringComparison.OrdinalIgnoreCase);

        // null = sem o sinal de teste (le a janela da frente de verdade). "erro" no arquivo = erro qualquer dentro da volta
        public static uint? PidDaFrenteDeTeste()
        {
            if (diagArquivoFrente == null) return null;
            string t;
            try { t = System.IO.File.ReadAllText(diagArquivoFrente).Trim(); }
            catch (Exception) { return 0; }
            if (t == "erro") throw new FormatException("diag 3h-8c3: erro no vigia");
            return uint.TryParse(t, out var pid) ? pid : 0;
        }

        // 3h-8c parte 2: o passo do rodizio do streak em ms (null = 1 s, o normal)
        public static int? DiagRodizioMs { get; private set; }

        // 3h-8c (roda o app normal): --diag-excecao-repetida N lanca e TRATA a mesma excecao N vezes (o log nao pode crescer
        // junto); --diag-erro-ui solta um erro NAO tratado na thread da tela 2 s depois de abrir (o app tem que seguir vivo)
        private static int diagRepetida;
        private static bool diagErroUi;
        public static void RodarDiagErros()
        {
            for (int i = 0; i < diagRepetida; i++)
            {
                try { throw new InvalidOperationException("diag 3h-8c: erro tratado e repetido"); }
                catch (InvalidOperationException) { }
            }
            if (diagRepetida > 0) Logger.Info("diag 3h-8c: " + diagRepetida + " excecoes tratadas");
            if (diagErroUi)
            {
                var t = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
                t.Tick += (s, e) => { t.Stop(); throw new InvalidOperationException("diag 3h-8c: erro nao tratado na tela"); };
                t.Start();
            }
        }

        // --diag-aba-x1 (roda o app normal): abre na aba do X1 e mostra o overlay do X1 so na memoria (sem Save), pro print
        public static bool DiagAbaX1 { get; private set; }
        public static bool DiagAbaStreak { get; private set; }
        // --diag-overlays (3h-8a, roda o app normal): liga todos os overlays so na memoria (sem Save), pro teste de fechar
        public static bool DiagOverlays { get; private set; }

        // Para cada TextBlock da janela: a família pedida e o arquivo de fonte que o WPF achou de fato.
        // Família que não existe no pack dá "achou=nao" (o WPF cai na fonte de reserva, Segoe UI).
        public static void GravarDiagFonte(Window janela)
        {
            if (DiagFonte == null) return;
            var sb = new StringBuilder();
            void Linha(string onde, FontFamily fam, FontWeight peso)
            {
                var tf = new Typeface(fam, FontStyles.Normal, peso, FontStretches.Normal);
                bool achou = tf.TryGetGlyphTypeface(out var gt);
                sb.Append(onde).Append('\t').Append(fam.Source).Append('\t').Append(peso)
                  .Append("\tachou=").Append(achou ? "sim" : "nao")
                  .Append('\t').Append(achou ? gt.FontUri.ToString() : "-")
                  .Append('\t').Append(achou ? string.Join("|", gt.FamilyNames.Values) : "-").Append('\n');
            }
            foreach (var tb in Filhos<TextBlock>(janela))
                Linha("texto:" + (tb.Text ?? "").Replace('\t', ' ').Replace('\n', ' '), tb.FontFamily, tb.FontWeight);
            // par negativo, no mesmo processo: família que não existe no pack
            Linha("controle-negativo", new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Familia Que Nao Existe"), FontWeights.Normal);
            File.WriteAllText(DiagFonte, sb.ToString(), new UTF8Encoding(false));
        }

        private static IEnumerable<T> Filhos<T>(DependencyObject pai) where T : DependencyObject
        {
            int n = VisualTreeHelper.GetChildrenCount(pai);
            for (int i = 0; i < n; i++)
            {
                var f = VisualTreeHelper.GetChild(pai, i);
                if (f is T t) yield return t;
                foreach (var g in Filhos<T>(f)) yield return g;
            }
        }

        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
