using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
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
    // Modo de teste da etapa 3h-4a (layout Compacto). Desenha e sai, sem Mutex, sem OCR, sem gravar configuracao.
    //   --teste-compacto <pasta retratos> <pasta saida>
    //       desenha o Compacto (fiel e BR) em 1920x1080 no canto de cima a esquerda, como as previas C_a/C_b, nas fases
    //       P. BEST (t = 2,5 s) e WR (t = 7,5 s), a 100% e a 77%, sem WR, com o nome mais longo, sem retrato e sem killer;
    //       grava compacto.json com as caixas de cada parte (px na tela), as fontes de fato (arquivo) e a logica (WR, escala, ciclo)
    public static class ModoTesteCompacto
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-compacto");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            Desenho(args[i + 1], args[i + 2]);
            return true;
        }

        private const int W = 1920, H = 1080;

        private static void Desenho(string pastaRetratos, string pasta)
        {
            Directory.CreateDirectory(pasta);
            var j = new StringBuilder("{");
            j.Append("\"seletor\":").Append(Lista(StreakTabView.Layouts.Select(kv => kv.Key + "=" + kv.Value)));
            j.Append(",\"config_tamanho\":").Append(Settings.Default.CompactoTamanho);
            j.Append(",\"config_wr\":\"").Append(Esc(Settings.Default.WRPorKiller)).Append('"');
            j.Append(",\"escala_de\":\"").Append($"{N(CartaoCompacto.EscalaDe(77))} {N(CartaoCompacto.EscalaDe(100))} {N(CartaoCompacto.EscalaDe(10))} {N(CartaoCompacto.EscalaDe(999))}").Append('"');
            j.Append(",\"normalizar\":\"").Append($"{EstiloOverlay.NormalizarLayout(EstiloOverlay.CompactoFiel)} {EstiloOverlay.NormalizarLayout(EstiloOverlay.CompactoBR)} {EstiloOverlay.NormalizarLayout("Compacto")}").Append('"');

            // ciclo: (opacidade, y) do P. BEST e do WR em alguns instantes
            j.Append(",\"ciclo\":[");
            var ts = new[] { 0.0, 0.25, 2.5, 4.75, 5.0, 5.25, 7.5, 9.75, 10.0, 12.5 };
            j.Append(string.Join(",", ts.Select(t => { var a = CartaoCompacto.Quadro(t, 0); var b = CartaoCompacto.Quadro(t, CartaoCompacto.Atraso);
                return $"[{N(t)},{N(a.opacidade)},{N(a.y)},{N(b.opacidade)},{N(b.y)}]"; }))).Append(']');

            // WR por killer: a logica pura e o caminho do controller (sem gravar)
            var d = new Dictionary<string, int>();
            var w = new[] { Recordes.DefinirWR(d, "the-judgment", "186"), Recordes.DefinirWR(d, "the-judgment", "abc"), Recordes.DefinirWR(d, "the-judgment", "-3"),
                            Recordes.DefinirWR(d, "", "50"), Recordes.DefinirWR(d, "the-nurse", " 42 ") };
            var antesApagar = Recordes.Escrever(d);
            var w2 = new[] { Recordes.DefinirWR(d, "the-judgment", ""), Recordes.DefinirWR(d, "the-nurse", "0") };
            j.Append(",\"wr_logica\":\"").Append(string.Join(" ", w.Concat(w2))).Append(" | ").Append(antesApagar).Append(" | ").Append(Recordes.Escrever(d)).Append('"');
            var c = StreakController.Instance;
            c.EscolherKiller("the-judgment");
            var cw1 = c.DefinirWR("the-judgment", "186"); var wr1 = c.WRDe(c.Killer);
            var cw2 = c.DefinirWR("the-judgment", ""); var wr2 = c.WRDe(c.Killer);
            j.Append(",\"wr_controller\":\"").Append($"{cw1} {wr1?.ToString() ?? "null"} {cw2} {wr2?.ToString() ?? "null"} pb_sem_recorde={c.PBDe(c.Killer, c.Streak)} pb_sem_killer={c.PBDe(null, new StreakLogica(3, 17))}").Append('"');

            // tamanho padrao da janela (largura do nome mais longo) a 100% e a 77%
            var t100 = StreakOverlayWindow.TamanhoPadraoCartao(EstiloOverlay.CompactoFiel, 1);
            var t77 = StreakOverlayWindow.TamanhoPadraoCartao(EstiloOverlay.CompactoFiel, 0.77);
            j.Append(",\"janela_padrao\":\"").Append($"{N(t100.Width)}x{N(t100.Height)} {N(t77.Width)}x{N(t77.Height)}").Append('"');

            // fonte: par negativo (familia que nao existe nao pode dar arquivo da Poppins)
            j.Append(",\"fonte_negativa\":\"").Append(Arquivo(new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#FamiliaQueNaoExiste"), FontWeights.Bold)).Append('"');

            // ---------- pecas ----------
            EstiloOverlay.Aplicar(EstiloOverlay.BR);
            j.Append(",\"pecas\":[");
            var primeiro = true;
            void Peca(string nome, string layout, string slug, int atual, int pb, int? wr, double t, double escala = 1, bool retrato = true, bool contador = true, string pastaUsada = null)
            {
                var k = Killers.PorSlug(slug);
                var arq = Killers.ProcurarRetrato(pastaUsada ?? pastaRetratos, k);
                var janela = new StreakOverlayWindow(false);
                var cartao = (CartaoCompacto)janela.PintarBR(new StreakLogica(atual, pb), k, arq, layout, contador, retrato, pb, wr, escala, wrDoApp: false);
                cartao.MostrarNoTempo(t);
                var conteudo = (FrameworkElement)janela.Content; janela.Content = null;
                var tam = StreakOverlayWindow.TamanhoNatural(cartao);
                var caixas = new Dictionary<string, FrameworkElement>
                {
                    { "cartao", cartao }, { "retrato", cartao.Retrato }, { "titulo", cartao.Titulo }, { "nome", cartao.NomeTexto }, { "numero", cartao.SequenciaNumero },
                    { "linha_pb", cartao.LinhaPB }, { "etiqueta_pb", cartao.EtiquetaPB }, { "valor_pb", cartao.RecordeNumero },
                };
                if (cartao.LinhaWR != null) { caixas["linha_wr"] = cartao.LinhaWR; caixas["etiqueta_wr"] = cartao.EtiquetaWR; caixas["valor_wr"] = cartao.ValorWR; }
                var r = Salvar(nome, pasta, conteudo, 0, 0, tam.Width, tam.Height, caixas);
                if (!primeiro) j.Append(','); primeiro = false;
                j.Append("{\"peca\":\"").Append(nome).Append("\",\"png\":\"").Append(nome).Append(".png\",\"layout\":\"").Append(cartao.Layout)
                 .Append("\",\"escala\":").Append(N(cartao.Escala)).Append(",\"t\":").Append(N(t)).Append(",\"alterna\":").Append(B(cartao.Alterna))
                 .Append(",\"tem_linha_wr\":").Append(B(cartao.LinhaWR != null))
                 .Append(",\"opac_pb\":").Append(N(cartao.LinhaPB.Opacity)).Append(",\"opac_wr\":").Append(cartao.LinhaWR == null ? "null" : N(cartao.LinhaWR.Opacity))
                 .Append(",\"estado_retrato\":\"").Append(cartao.EstadoRetrato).Append("\",\"vista_alinhada\":\"").Append(janela.BRVista.HorizontalAlignment)
                 .Append("\",\"nome\":\"").Append(Esc(cartao.NomeTexto.Text)).Append("\",\"numero\":\"").Append(cartao.SequenciaNumero.Text)
                 .Append("\",\"valor_pb\":\"").Append(cartao.RecordeNumero.Text).Append("\",\"valor_wr\":\"").Append(cartao.ValorWR?.Text ?? "")
                 .Append("\",\"rotulo_pb\":\"").Append(Esc(Rotulo(cartao.EtiquetaPB))).Append("\",\"rotulo_wr\":\"").Append(Esc(Rotulo(cartao.EtiquetaWR)))
                 .Append("\",\"cor_nome\":\"").Append(Cor(cartao.NomeTexto.Foreground)).Append("\",\"cor_etq_pb\":\"").Append(Cor(cartao.EtiquetaPB.Background))
                 .Append("\",\"letra_etq_pb\":\"").Append(Cor(Letra(cartao.EtiquetaPB))).Append("\",\"cor_etq_wr\":\"").Append(Cor(cartao.EtiquetaWR?.Background))
                 .Append("\",\"letra_etq_wr\":\"").Append(Cor(Letra(cartao.EtiquetaWR)))
                 .Append("\",\"base_titulo\":\"").Append(cartao.Titulo.Tag).Append("\",\"largura\":").Append(N(tam.Width)).Append(",\"altura\":").Append(N(tam.Height))
                 .Append(",\"fontes\":{").Append(string.Join(",", new[] { ("nome", (TextBlock)cartao.NomeTexto), ("numero", cartao.SequenciaNumero), ("valor", cartao.RecordeNumero), ("etiqueta", PrimeiroTexto(cartao.EtiquetaPB)) }
                        .Select(x => $"\"{x.Item1}\":\"{Arquivo(x.Item2.FontFamily, x.Item2.FontWeight)}@{x.Item2.FontWeight}@{N(x.Item2.FontSize)}\""))).Append('}')
                 .Append(",\"caixas\":{").Append(string.Join(",", r.Select(kv => $"\"{kv.Key}\":[{N(kv.Value.X)},{N(kv.Value.Y)},{N(kv.Value.Width)},{N(kv.Value.Height)}]"))).Append("}}");
                janela.Close();
            }
            const string F = EstiloOverlay.CompactoFiel, BRc = EstiloOverlay.CompactoBR;
            Peca("c_a_pb", F, "the-judgment", 29, 29, 186, 2.5);
            Peca("c_a_wr", F, "the-judgment", 29, 29, 186, 7.5);
            Peca("c_b_pb", BRc, "the-judgment", 29, 29, 186, 2.5);
            Peca("c_b_wr", BRc, "the-judgment", 29, 29, 186, 7.5);
            Peca("c_a_pb_77", F, "the-judgment", 29, 29, 186, 2.5, 0.77);
            Peca("c_b_wr_77", BRc, "the-judgment", 29, 29, 186, 7.5, 0.77);
            Peca("c_a_sem_wr", F, "the-judgment", 29, 29, null, 7.5);
            Peca("c_b_sem_wr", BRc, "the-judgment", 29, 29, null, 7.5);
            Peca("c_a_longo", F, "the-skull-merchant", 128, 128, 186, 2.5);
            Peca("c_b_longo", BRc, "the-skull-merchant", 128, 128, 186, 7.5);
            Peca("c_a_longo_150", F, "the-skull-merchant", 999, 999, 999, 2.5, 1.5);
            Peca("c_a_sem_retrato", F, "the-wraith", 2, 5, null, 2.5, pastaUsada: Path.Combine(pasta, "pasta_que_nao_existe"));
            Peca("c_b_sem_killer", BRc, "", 1, 1, null, 2.5);
            Peca("c_a_so_placar", F, "the-judgment", 29, 29, 186, 2.5, retrato: false);
            j.Append("]}");
            File.WriteAllText(Path.Combine(pasta, "compacto.json"), j.ToString(), new UTF8Encoding(false));
        }

        private static TextBlock PrimeiroTexto(DependencyObject raiz) =>
            raiz is TextBlock t ? t : LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>().Select(PrimeiroTexto).FirstOrDefault(x => x != null);

        private static string Rotulo(Border b) => b == null ? "" : b.Child is TextBlock t ? t.Text : (b.Child as FrameworkElement)?.Tag as string ?? "";
        private static Brush Letra(Border b) => b == null ? null : PrimeiroTexto(b)?.Foreground;

        // A peca no canto de cima a esquerda, sobre um fundo escuro de 1920x1080; devolve as caixas das partes em px da tela
        private static Dictionary<string, Rect> Salvar(string nome, string pasta, FrameworkElement peca, double x, double y, double w, double h, Dictionary<string, FrameworkElement> partes)
        {
            var tela = new Canvas { Width = W, Height = H, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x23, 0x28)) };
            peca.Width = w; peca.Height = h;
            Canvas.SetLeft(peca, x); Canvas.SetTop(peca, y);
            tela.Children.Add(peca);
            tela.Measure(new Size(W, H)); tela.Arrange(new Rect(0, 0, W, H)); tela.UpdateLayout();
            var caixas = new Dictionary<string, Rect>();
            foreach (var p in partes)
                caixas[p.Key] = p.Value.IsVisible || p.Value.Visibility == Visibility.Visible
                    ? p.Value.TransformToAncestor(tela).TransformBounds(new Rect(p.Value.RenderSize)) : Rect.Empty;
            var rtb = new RenderTargetBitmap(W, H, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(tela);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(Path.Combine(pasta, nome + ".png"))) enc.Save(f);
            tela.Children.Clear();
            return caixas;
        }

        private static string Arquivo(FontFamily f, FontWeight w)
        {
            var tf = new Typeface(f, FontStyles.Normal, w, FontStretches.Normal);
            return tf.TryGetGlyphTypeface(out var gt) ? Path.GetFileName(gt.FontUri.LocalPath) : "-";
        }

        private static string Cor(Brush b) => (b as SolidColorBrush)?.Color.ToString() ?? (b == null ? "-" : b.GetType().Name);
        private static string B(bool v) => v ? "true" : "false";
        private static string N(double v) => double.IsInfinity(v) || double.IsNaN(v) ? "null" : v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string Esc(string s) => (s ?? string.Empty).Replace("\\", "\\\\").Replace("\"", "\\\"");
        private static string Lista(IEnumerable<string> l) => "[" + string.Join(",", l.Select(s => "\"" + Esc(s) + "\"")) + "]";
    }
}
