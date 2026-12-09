using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.ImageProcessing;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Images.SurvivorStates;
using DBDOverlay.Properties;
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
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using Rectangle = System.Drawing.Rectangle;
using Size = System.Windows.Size;

namespace DBDOverlay.Core.Utils
{
    // Modos de teste da etapa 3c. Como o --teste-grade: sem Mutex, sem OCR, sem gravar configuracao
    // (a escala e o 2v8 sao trocados so na memoria, nunca Save()).
    //   --teste-partida <entrada.txt> <saida.txt>
    //       alimenta a logica de Partida.cs com uma sequencia de amostras e grava eventos e estados
    //   --teste-icones <pasta>
    //       monta telas sinteticas com os moldes de icone em varias resolucoes e escalas da HUD e roda o mesmo
    //       ImageReader.AnalisarArea do jogo; grava icones.json (e a comparacao do jeito do original, pra par negativo)
    //   --teste-hud <pasta> <escala>...
    //       desenha a janela de ganchos/timer (a mesma KillerOverlayWindow) com estados de exemplo, em cada escala
    public static class ModoTestePartida
    {
        public static bool Tentar(string[] args)
        {
            int i;
            if ((i = Array.IndexOf(args, "--teste-partida")) >= 0) { Partida(args[i + 1], args[i + 2]); return true; }
            if ((i = Array.IndexOf(args, "--teste-icones")) >= 0) { Icones(args[i + 1]); return true; }
            if ((i = Array.IndexOf(args, "--teste-hud")) >= 0) { Hud(args[i + 1], args.Skip(i + 2).Select(int.Parse).ToList()); return true; }
            return false;
        }

        // Formato da entrada, uma ordem por linha ('#' comenta):
        //   modo 4|8                      recria a partida (4 = normal, 8 = 2v8, com as regras de cada um)
        //   a <ms> <slot> <gancho> <terminal|-> <simTerminal>   uma amostra
        //   tique <ms>                    o pintor passando (zera no fim, se a partida acabou)
        //   nova                          mapa novo reconhecido (NovaPartidaDetectada)
        //   ver <ms> <slot>               grava o estado do sobrevivente
        private static void Partida(string entrada, string saida)
        {
            var p = new Partida(4, RegrasPartida.Padrao(false));
            var o = new StringBuilder();
            foreach (var bruta in File.ReadAllLines(entrada))
            {
                var l = bruta.Split('#')[0].Trim();
                if (l.Length == 0) continue;
                var c = l.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries);
                switch (c[0])
                {
                    case "modo":
                        var oito = c[1] == "8";
                        p = new Partida(oito ? 8 : 4, RegrasPartida.Padrao(oito));
                        break;
                    case "a":
                        {
                            long ms = long.Parse(c[1]);
                            int s = int.Parse(c[2]);
                            var evs = p.Amostra(s, D(c[3]), c[4] == "-" ? null : c[4], D(c[5]), ms);
                            foreach (var ev in evs) o.Append("ev ").Append(ms).Append(' ').Append(s).Append(' ').Append(ev).Append('\n');
                            break;
                        }
                    case "tique":
                        {
                            long ms = long.Parse(c[1]);
                            if (p.Tique(ms, true)) o.Append("ev ").Append(ms).Append(" * ").Append(EventoPartida.FimDaPartida).Append('\n');
                            break;
                        }
                    case "nova":
                        if (p.AlgumaCoisaMarcada()) { p.Zerar(); o.Append("ev - * ").Append(EventoPartida.NovaPartida).Append('\n'); }
                        break;
                    case "ver":
                        {
                            long ms = long.Parse(c[1]);
                            int s = int.Parse(c[2]);
                            var e = p.Ler(s);
                            var t = p.Timer(s, ms);
                            o.Append("ver ").Append(ms).Append(' ').Append(s)
                             .Append(" estado=").Append(e.Estado)
                             .Append(" ganchos=").Append(e.Ganchos)
                             .Append(" fim=").Append(e.ComoTerminou ?? "-")
                             .Append(" timer=").Append(t.Fase).Append(':').Append(t.Segundos.ToString("0.0", CultureInfo.InvariantCulture))
                             .Append('\n');
                            break;
                        }
                    default:
                        throw new InvalidDataException("linha desconhecida: " + bruta);
                }
            }
            File.WriteAllText(saida, o.ToString(), new UTF8Encoding(false));
        }

        private static double D(string s) => double.Parse(s, CultureInfo.InvariantCulture);

        private static void Icones(string pasta)
        {
            Directory.CreateDirectory(pasta);
            var casos = new List<(int w, int h, int pct, bool oito)>
            {
                (1920, 1080, 100, false), (2560, 1440, 100, false), (1920, 1080, 80, false), (1920, 1080, 70, false),
                (2560, 1440, 85, false), (3840, 2160, 100, false), (1920, 1080, 100, true), (2560, 1440, 90, true)
            };
            // o que vai em cada fatia: nome do molde ou vazio
            var json = new StringBuilder("{\"casos\":[");
            bool primeiro = true;
            foreach (var cs in casos)
            {
                Settings.Default.EscalaHud = cs.pct; // so memoria
                var leitor = ImageReader.Instance;
                var area = leitor.GetRect(cs.oito ? RectType.Survivors2v8 : RectType.Survivors, cs.w, cs.h);
                var conteudo = cs.oito
                    ? new[] { "Hooked2v8_0", "-", "Sacrificed_2v8_1", "Escaped_2v8_2", "Hooked2v8_3", "-", "-", "Hooked2v8_4" }
                    : new[] { "Hooked", "-", "Dead", "Escaped" };
                using (var tela = new Bitmap(area.Width, area.Height))
                {
                    int fatia = area.Height / conteudo.Length;
                    var est = leitor.GetRect(new RectMultiplier(cs.oito ? 0.134 : 0.32, cs.oito ? 0.236 : 0.25, cs.oito ? 0.64 : 0.31, cs.oito ? 0.522 : 0.5), area.Width, fatia);
                    using (var g = Graphics.FromImage(tela))
                    {
                        g.Clear(System.Drawing.Color.Black);
                        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                        for (int s = 0; s < conteudo.Length; s++)
                        {
                            if (conteudo[s] == "-") continue;
                            var molde = (Bitmap)SurvivorStates.ResourceManager.GetObject(conteudo[s]);
                            g.DrawImage(molde, new Rectangle(est.X, est.Y + s * fatia, est.Width, est.Height));
                        }
                    }
                    var nome = $"icones_{cs.w}x{cs.h}_{cs.pct}{(cs.oito ? "_2v8" : "")}.png";
                    tela.Save(Path.Combine(pasta, nome), System.Drawing.Imaging.ImageFormat.Png);

                    var pb = new Bitmap(tela).PreProcess(threshold: Settings.Default.HooksThreshold);
                    var amostras = leitor.AnalisarArea(pb, cs.oito);
                    var original = ComparacaoDoOriginal(pb, cs.oito, est, fatia);
                    pb.Dispose();

                    if (!primeiro) json.Append(',');
                    primeiro = false;
                    json.Append("{\"tela\":\"").Append(cs.w).Append('x').Append(cs.h).Append("\",\"escala\":").Append(cs.pct)
                        .Append(",\"modo2v8\":").Append(cs.oito ? "true" : "false").Append(",\"png\":\"").Append(nome)
                        .Append("\",\"area\":[").Append(area.X).Append(',').Append(area.Y).Append(',').Append(area.Width).Append(',').Append(area.Height)
                        .Append("],\"icone\":[").Append(est.Width).Append(',').Append(est.Height).Append("],\"fatias\":[");
                    for (int s = 0; s < amostras.Count; s++)
                    {
                        if (s > 0) json.Append(',');
                        json.Append("{\"posto\":\"").Append(conteudo[s]).Append("\",\"gancho\":").Append(N(amostras[s].Gancho));
                        foreach (var kv in amostras[s].Finais) json.Append(",\"").Append(kv.Key).Append("\":").Append(N(kv.Value));
                        json.Append(",\"gancho_original\":").Append(N(original[s])).Append('}');
                    }
                    json.Append("]}");
                }
            }
            json.Append("]}");
            File.WriteAllText(Path.Combine(pasta, "icones.json"), json.ToString(), new UTF8Encoding(false));
        }

        // O jeito do original, so pra comparacao: pedaco no tamanho da tela comparado pixel a pixel com o molde 33x44.
        private static double[] ComparacaoDoOriginal(Bitmap pb, bool oito, Rectangle est, int fatia)
        {
            var r = new double[oito ? 8 : 4];
            var src = est;
            for (int s = 0; s < r.Length; s++)
            {
                using (var piece = new Bitmap(est.Width, est.Height))
                {
                    using (var g = Graphics.FromImage(piece))
                        g.DrawImage(pb, new Rectangle(0, 0, est.Width, est.Height), src, GraphicsUnit.Pixel);
                    r[s] = oito
                        ? new[] { SurvivorStates.Hooked2v8_0, SurvivorStates.Hooked2v8_1, SurvivorStates.Hooked2v8_2, SurvivorStates.Hooked2v8_3, SurvivorStates.Hooked2v8_4 }.Max(m => piece.Compare(m))
                        : new[] { SurvivorStates.Hooked, SurvivorStates.Hooked2, SurvivorStates.Hooked3 }.Max(m => piece.Compare(m));
                }
                src.Y += fatia;
            }
            return r;
        }

        private static void Hud(string pasta, List<int> escalas)
        {
            Directory.CreateDirectory(pasta);
            Settings.Default.Is2v8Mode = false; // so memoria
            var delim = 0.1.ToString().ReplaceRegex(@"\d", string.Empty).FirstOrDefault();
            var exemplos = new[]
            {
                (0, new VisualTimer { Fase = FaseTimer.Parado }),
                (1, new VisualTimer { Fase = FaseTimer.Contando, Segundos = 23.4 }),
                (2, new VisualTimer { Fase = FaseTimer.Resistencia, Segundos = 4.2 }),
                (1, new VisualTimer { Fase = FaseTimer.Resistencia, Segundos = 11.1 }),
            };
            var json = new StringBuilder("{\"escalas\":[");
            bool primeiro = true;
            foreach (var pct in escalas)
            {
                Settings.Default.EscalaHud = pct; // so memoria
                var area = ImageReader.Instance.GetRect(RectType.Survivors, 1920, 1080);
                int w = area.Width * 2, h = area.Height;
                var janela = new KillerOverlayWindow(false);
                for (int s = 0; s < exemplos.Length; s++)
                    KillerOverlayController.AplicarVisual(janela, s, exemplos[s].Item1, exemplos[s].Item2, pct, false, delim);

                var conteudo = (FrameworkElement)janela.Content;
                janela.Content = null;
                var fundo = new Border { Background = new SolidColorBrush(Color.FromRgb(0x4A, 0x52, 0x5E)), Width = w, Height = h, Child = conteudo };
                fundo.Measure(new Size(w, h));
                fundo.Arrange(new Rect(0, 0, w, h));
                fundo.UpdateLayout();
                var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(fundo);
                var nome = $"hud_{pct}.png";
                var enc = new PngBitmapEncoder();
                enc.Frames.Add(BitmapFrame.Create(rtb));
                using (var f = File.Create(Path.Combine(pasta, nome))) enc.Save(f);

                if (!primeiro) json.Append(',');
                primeiro = false;
                json.Append("{\"escala\":").Append(pct).Append(",\"png\":\"").Append(nome).Append("\",\"janela\":[")
                    .Append(N(area.X - area.Width / 2.0)).Append(',').Append(area.Y).Append(',').Append(w).Append(',').Append(h).Append("],\"plaquinhas\":[");
                for (int s = 0; s < exemplos.Length; s++)
                {
                    if (s > 0) json.Append(',');
                    var g = janela.GetHooksLabel((SurvivorNumber)(s + 1));
                    var t = janela.GetTimerLabel((SurvivorNumber)(s + 1));
                    json.Append("{\"gancho\":").Append(Plaq(g)).Append(",\"timer\":").Append(Plaq(t)).Append('}');
                }
                json.Append("]}");
                fundo.Child = null;
                janela.Close();
            }
            json.Append("]}");
            File.WriteAllText(Path.Combine(pasta, "hud.json"), json.ToString(), new UTF8Encoding(false));
        }

        private static string Plaq(Label l)
        {
            var tb = Filhos<TextBlock>(l).FirstOrDefault();
            var borda = l.GetBorder();
            var fundo = (borda?.Background as SolidColorBrush)?.Color;
            var frente = (l.Foreground as SolidColorBrush)?.Color;
            string arquivo = "-";
            if (tb != null)
            {
                var tf = new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch);
                if (tf.TryGetGlyphTypeface(out var gt)) arquivo = Path.GetFileName(gt.FontUri.LocalPath);
            }
            return new StringBuilder("{\"texto\":\"").Append(l.Content).Append("\",\"fonte\":").Append(N(l.FontSize))
                .Append(",\"fundo\":\"").Append(fundo?.ToString() ?? "-").Append("\",\"frente\":\"").Append(frente?.ToString() ?? "-")
                .Append("\",\"raio\":").Append(N(borda?.CornerRadius.TopLeft ?? -1))
                .Append(",\"folga\":\"").Append(borda == null ? "-" : $"{N(borda.Padding.Left)}x{N(borda.Padding.Top)}")
                .Append("\",\"numerais\":\"").Append(tb == null ? "-" : Typography.GetNumeralAlignment(tb).ToString())
                .Append("\",\"arquivo_fonte\":\"").Append(arquivo)
                .Append("\",\"largura\":").Append(N(l.ActualWidth)).Append(",\"altura\":").Append(N(l.ActualHeight)).Append('}').ToString();
        }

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

        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
    }
}
