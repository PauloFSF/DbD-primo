using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Teste da 3h-10d: --diag-3h10d <log> <frente>  (app normal, com --diag-primeiro-plano <frente> e --diag-pasta-obs)
    //   Escreve o pid do proprio app em <frente> (o vigia ve o app "na frente"; nada rouba o foco nem o cursor).
    //   Registra a grade de retratos da fila: retratos (pixels de imagem em cada celula), mesmo cartao da grade do streak
    //   (molde, tamanho, foto, nome, ordem e pixels), busca, clique e marca (pixels da moldura), escolhas independentes
    //   (fila x streak, nos dois sentidos), Enter adiciona, idioma PT/EN, killer sem retrato e as 3 fotos pro visual.
    public static class ModoTeste3h10d
    {
        private static string diag, frente;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h10d");
            if (i < 0 || i + 2 >= args.Length) return;
            diag = args[i + 1]; frente = args[i + 2];
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static IEnumerable<T> Todos<T>(DependencyObject raiz) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (c is T t) yield return t;
                foreach (var x in Todos<T>(c)) yield return x;
            }
        }

        private static RenderTargetBitmap Salvar(Window j, string arquivo)
        {
            var raiz = (FrameworkElement)j.Content;
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
            return rtb;
        }

        // O desenho de UM elemento, sem o deslocamento dele na tela (VisualBrush num DrawingVisual do tamanho dele)
        private static byte[] Px(FrameworkElement el, out int w, out int h)
        {
            w = Math.Max(1, (int)Math.Ceiling(el.ActualWidth)); h = Math.Max(1, (int)Math.Ceiling(el.ActualHeight));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var px = new byte[w * h * 4]; rtb.CopyPixels(px, w * 4, 0);
            return px;
        }

        private static int Diferentes(byte[] a, byte[] b)
        {
            if (a.Length != b.Length) return -1;
            int n = 0;
            for (int i = 0; i < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 30) n++;
            return n;
        }

        private static Image ImagemDe(Button b) => Todos<Image>(b).FirstOrDefault(i => i.Source != null);

        // Pixels que a foto pinta na celula: o desenho com a foto menos o desenho com a foto escondida. Sem foto: 0
        private static int PixelsDeImagem(Button b)
        {
            var img = ImagemDe(b);
            if (img == null || !b.IsVisible) return 0;
            var com = Px(b, out _, out _);
            img.Visibility = Visibility.Hidden; b.UpdateLayout();
            var sem = Px(b, out _, out _);
            img.Visibility = Visibility.Visible; b.UpdateLayout();
            return Diferentes(com, sem);
        }

        // Pixels da cor c (tolerancia 16 por canal) no anel de 2 px por dentro da celula (a moldura do cartao)
        private static int Anel(Button b, Color c)
        {
            var px = Px(b, out int w, out int h); int n = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!(x < 2 || w - 1 - x < 2 || y < 2 || h - 1 - y < 2)) continue;
                    int i = (y * w + x) * 4;
                    if (Math.Abs(px[i + 2] - c.R) <= 16 && Math.Abs(px[i + 1] - c.G) <= 16 && Math.Abs(px[i] - c.B) <= 16) n++;
                }
            return n;
        }

        // A celula da grade pelo que ela e: o botao com o slug na Tag e o nome embaixo da foto (a lista antiga tinha o nome no Content)
        private static string NomeDaCelula(Button b) =>
            b == null ? "(nenhuma)" : b.Content is string s ? s : (b.Content as StackPanel)?.Children.OfType<TextBlock>().Select(x => x.Text).FirstOrDefault() ?? "(sem nome)";
        private static string TextoNoLugarDaFoto(Button b) =>
            (b?.Content as StackPanel)?.Children.OfType<Grid>().SelectMany(g => g.Children.OfType<TextBlock>()).Select(x => x.Text).FirstOrDefault() ?? "";

        private static Rect Retangulo(FrameworkElement e, Window j) =>
            e.TransformToAncestor((Visual)j.Content).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        private static string R(Rect r) => $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        public static void Rodar()
        {
            if (diag == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diag, log.ToString(), new UTF8Encoding(false)); }
            var pastaDiag = Path.GetDirectoryName(diag);
            try { File.WriteAllText(frente, Process.GetCurrentProcess().Id.ToString()); } catch (Exception) { }
            int passo = -1;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow mw) || !mw.IsLoaded) return;
                    var sd = Settings.Default;
                    var aba = typeof(MainWindow).GetField("streakTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(mw) as StreakTabView;
                    var fila = FilaController.Instance;
                    var cor = StreakTabView.MarcaBrush.Color;
                    Button Fc(string slug) => aba.FilaKillers.FirstOrDefault(b => (string)b.Tag == slug);
                    Button Sc(string slug) => aba.Cartoes.FirstOrDefault(b => (string)b.Tag == slug);
                    void Clicar(Button b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b)); mw.UpdateLayout(); }
                    void Busca(string x) { aba.FilaBuscaTextBox.Text = x; mw.UpdateLayout(); }
                    string Vis() => string.Join("|", aba.FilaKillers.Where(b => b.Visibility == Visibility.Visible).Select(b => (string)b.Tag));
                    int NVis() => aba.FilaKillers.Count(b => b.Visibility == Visibility.Visible);
                    string MarcFila() => string.Join("|", aba.FilaKillers.Where(b => b.BorderBrush == StreakTabView.MarcaBrush).Select(b => (string)b.Tag));
                    int NMarcFila() => aba.FilaKillers.Count(b => b.BorderBrush == StreakTabView.MarcaBrush);
                    string Fl() => string.Join(";", fila.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total));
                    string Estado() => $"escolhido={(aba.FilaEscolhido.Length == 0 ? "(nenhum)" : aba.FilaEscolhido)} marcados_fila={NMarcFila()} marcado_fila={MarcFila()} streak_killer={sd.RetratoKiller} marcado_streak={aba.Marcado} " +
                                       $"marcados_streak={aba.CartoesMarcados} texto=\"{aba.FilaEscolhidoTextBlock.Text}\"";
                    void Tecla(Key k)
                    {
                        var tb = aba.FilaBuscaTextBox;
                        tb.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, PresentationSource.FromVisual(tb), 0, k) { RoutedEvent = Keyboard.KeyDownEvent });
                        mw.UpdateLayout();
                    }
                    switch (++passo)
                    {
                        case 0: // preparo: como a pessoa ve de primeira (idioma padrao EN, fila vazia, nada escolhido na fila)
                            sd.OcultarNaMinhaTela = false;
                            Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
                            fila.Fila.Limpar(); fila.Avisar();
                            StreakController.Instance.EscolherKiller("the-huntress");
                            Busca(""); aba.EscolherNaFila("");
                            mw.MostrarAbaStreak(); mw.UpdateLayout();
                            aba.FilaKillersScroll.ScrollToTop();
                            aba.FilaEscolhidoTextBlock.BringIntoView(new Rect(0, -60, 10, 400)); mw.UpdateLayout();
                            L($"inicio pid={Process.GetCurrentProcess().Id} pasta=\"{StreakController.Instance.PastaRetratos}\"");
                            break;
                        case 1:
                            {
                                Salvar(mw, Path.Combine(pastaDiag, "fila_busca_vazia.png"));
                                var fc = aba.FilaKillers.ToList();
                                var sc = aba.Cartoes.Where(b => (string)b.Tag != "").ToList();
                                int comImagem = fc.Count(b => ImagemDe(b) != null), streakComImagem = sc.Count(b => ImagemDe(b) != null);
                                int molde = 0, tamanho = 0, foto = 0, nome = 0, pixels = 0;
                                foreach (var b in fc)
                                {
                                    var o = Sc((string)b.Tag); if (o == null) continue;
                                    if (b.Template == o.Template && b.Template == aba.FindResource("CartaoKillerTemplate")) molde++;
                                    if (Math.Abs(b.ActualWidth - o.ActualWidth) < 0.01 && Math.Abs(b.ActualHeight - o.ActualHeight) < 0.01 && b.ActualWidth > 0) tamanho++;
                                    var u1 = (ImagemDe(b)?.Source as BitmapImage)?.UriSource; var u2 = (ImagemDe(o)?.Source as BitmapImage)?.UriSource;
                                    if (u1 == u2) foto++;
                                    if (NomeDaCelula(b) == NomeDaCelula(o) && TextoNoLugarDaFoto(b) == TextoNoLugarDaFoto(o)) nome++;
                                }
                                // pixels: a celula da fila e a do streak (nenhuma das duas marcada) desenhadas iguais
                                foreach (var slug in new[] { "the-trapper", "the-nurse", "the-wraith" })
                                    if (Diferentes(Px(Fc(slug), out _, out _), Px(Sc(slug), out _, out _)) == 0) pixels++;
                                var px = fc.Select(PixelsDeImagem).ToList();
                                L($"g_grade n={fc.Count} todos={Killers.Todos.Count} visiveis={NVis()} sem_killer={fc.Count(b => (string)b.Tag == "")} com_imagem={comImagem} streak_com_imagem={streakComImagem} " +
                                  $"mesmo_molde={molde} mesmo_tamanho={tamanho} mesma_foto={foto} mesmo_nome={nome} pixels_iguais_3={pixels} " +
                                  $"ordem_igual={(fc.Select(b => (string)b.Tag).SequenceEqual(sc.Select(b => (string)b.Tag)) ? 1 : 0)} celula={N(fc[0].ActualWidth)}x{N(fc[0].ActualHeight)} " +
                                  $"wrap={(aba.FilaKillersPanel is WrapPanel ? 1 : 0)}");
                                L($"g_pixels celulas={px.Count} com_pixels_de_imagem={px.Count(v => v >= 500)} min={px.Min()} max={px.Max()} sem_imagem_com_pixels={fc.Where(b => ImagemDe(b) == null).Count(b => PixelsDeImagem(b) > 0)}");
                                var rs = Retangulo(aba.FilaKillersScroll, mw); var rb = Retangulo(aba.FilaBuscaTextBox, mw); var ra = Retangulo(aba.FilaAdicionarButton, mw);
                                L($"g_altura fila={N(aba.FilaKillersScroll.ActualHeight)} streak={N(aba.GradeScroll.ActualHeight)} rola={(aba.FilaKillersScroll.ExtentHeight > aba.FilaKillersScroll.ViewportHeight + 1 ? 1 : 0)} " +
                                  $"extent={N(aba.FilaKillersScroll.ExtentHeight)} busca_ate_adicionar={N(ra.Top - rb.Bottom)} grade={R(rs)} busca_acima={(rb.Bottom <= rs.Top ? 1 : 0)}");
                                L($"g_inicio {Estado()} dica={(aba.FilaBuscaDicaTextBlock.IsVisible ? 1 : 0)} fila={Fl()}");
                                Busca("nur");
                                L($"b_nur visiveis={Vis()} {Estado()}");
                                aba.FilaEscolhidoTextBlock.BringIntoView(new Rect(0, -60, 10, 400)); mw.UpdateLayout();
                                break;
                            }
                        case 2:
                            {
                                Salvar(mw, Path.Combine(pastaDiag, "fila_busca_nur.png"));
                                Busca("the"); L($"b_varios n={NVis()} {Estado()}");
                                Busca("xyzw"); L($"b_nada visiveis=[{Vis()}] n={NVis()} {Estado()}");
                                Busca("espect"); L($"b_pt visiveis={Vis()} {Estado()}"); // nome em PT com o idioma EN, sem acento
                                Busca(""); L($"b_vazia n={NVis()} {Estado()}");
                                // clique na fila: escolhe e marca so a fila
                                Clicar(Fc("the-trapper"));
                                L($"c_trapper {Estado()} anel_escolhido={Anel(Fc("the-trapper"), cor)} anel_nurse={Anel(Fc("the-nurse"), cor)} anel_wraith={Anel(Fc("the-wraith"), cor)}");
                                Clicar(Fc("the-wraith"));
                                L($"c_wraith {Estado()} anel_trapper={Anel(Fc("the-trapper"), cor)} anel_wraith={Anel(Fc("the-wraith"), cor)}");
                                // o streak muda; a fila fica
                                StreakController.Instance.EscolherKiller("the-nurse"); mw.UpdateLayout();
                                L($"i_streak_atalho {Estado()}");
                                Clicar(Sc("the-trapper"));
                                L($"i_streak_clique {Estado()}");
                                Clicar(Fc("the-hillbilly"));
                                L($"i_fila_clique {Estado()}");
                                // Enter na busca adiciona o escolhido; outra tecla nao
                                fila.Fila.Limpar(); fila.Avisar();
                                aba.FilaQuantidadeTextBox.Text = "2";
                                Tecla(Key.A); L($"e_outra_tecla fila=[{Fl()}]");
                                Tecla(Key.Enter); L($"e_enter fila=[{Fl()}] {Estado()}");
                                Busca("nurs"); Tecla(Key.Enter); L($"e_enter_busca fila=[{Fl()}] {Estado()}");
                                // idioma
                                Killers.AplicarIdiomaDosNomes(Killers.IdiomaPt); mw.UpdateLayout();
                                var kn = Killers.PorSlug("the-nurse");
                                L($"l_pt nome_fila=\"{NomeDaCelula(Fc("the-nurse"))}\" nome_streak=\"{NomeDaCelula(Sc("the-nurse"))}\" pt=\"{kn.NomePt}\" en=\"{kn.NomeEn}\" n={aba.FilaKillers.Count} {Estado()}");
                                Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn); mw.UpdateLayout();
                                L($"l_en nome_fila=\"{NomeDaCelula(Fc("the-nurse"))}\" nome_streak=\"{NomeDaCelula(Sc("the-nurse"))}\" n={aba.FilaKillers.Count} {Estado()}");
                                // killer sem retrato: pasta plantada sem os arquivos da Nurse
                                Busca(""); Clicar(Fc("the-trapper")); // escolhido fora da Nurse: as duas celulas da Nurse sem marca
                                var origem = StreakController.Instance.PastaRetratos; var plantada = Path.Combine(pastaDiag, "retratos_sem_nurse");
                                Directory.CreateDirectory(plantada);
                                foreach (var f in Directory.GetFiles(origem)) File.Copy(f, Path.Combine(plantada, Path.GetFileName(f)), true);
                                string achado;
                                while ((achado = Killers.ProcurarRetrato(plantada, kn)) != null) File.Delete(achado);
                                sd.RetratosPasta = plantada; StreakController.Instance.Avisar(); mw.UpdateLayout();
                                L($"s_sem_retrato pasta_fila_refeita={(ImagemDe(Fc("the-nurse")) == null ? 1 : 0)} img_fila={(ImagemDe(Fc("the-nurse")) != null ? 1 : 0)} img_streak={(ImagemDe(Sc("the-nurse")) != null ? 1 : 0)} " +
                                  $"no_lugar_fila=\"{TextoNoLugarDaFoto(Fc("the-nurse"))}\" no_lugar_streak=\"{TextoNoLugarDaFoto(Sc("the-nurse"))}\" pt=\"{kn.NomePt}\" nome_fila=\"{NomeDaCelula(Fc("the-nurse"))}\" " +
                                  $"px_nurse={PixelsDeImagem(Fc("the-nurse"))} px_trapper={PixelsDeImagem(Fc("the-trapper"))} pixels_iguais={(Diferentes(Px(Fc("the-nurse"), out _, out _), Px(Sc("the-nurse"), out _, out _)) == 0 ? 1 : 0)} " +
                                  $"com_imagem={aba.FilaKillers.Count(b => ImagemDe(b) != null)} {Estado()}");
                                sd.RetratosPasta = string.Empty; StreakController.Instance.Avisar(); mw.UpdateLayout();
                                L($"s_volta img_fila={(ImagemDe(Fc("the-nurse")) != null ? 1 : 0)} com_imagem={aba.FilaKillers.Count(b => ImagemDe(b) != null)} {Estado()}");
                                // foto 3: um escolhido marcado e 2 killers adicionados pela grade
                                fila.Fila.Limpar(); fila.Avisar();
                                Clicar(Fc("the-trapper")); aba.FilaQuantidadeTextBox.Text = "3"; aba.FilaAdicionar_Click(null, null);
                                Clicar(Fc("the-nurse")); aba.FilaQuantidadeTextBox.Text = "2"; aba.FilaAdicionar_Click(null, null);
                                aba.FilaQuantidadeTextBox.Text = "1";
                                aba.FilaKillersScroll.ScrollToTop(); mw.UpdateLayout();
                                var r0 = Retangulo(aba.FilaEscolhidoTextBlock, mw); var r1 = Retangulo(aba.FilaLista, mw);
                                aba.FilaEscolhidoTextBlock.BringIntoView(new Rect(0, -8, 10, r1.Bottom - r0.Top + 16)); mw.UpdateLayout();
                                L($"f_adicionados fila=[{Fl()}] {Estado()}");
                                break;
                            }
                        case 3:
                            {
                                var rtb = Salvar(mw, Path.Combine(pastaDiag, "fila_escolhido_2_adicionados.png"));
                                bool Dentro(Rect r) => r.X >= 0 && r.Y >= 0 && r.Right <= rtb.PixelWidth && r.Bottom <= rtb.PixelHeight;
                                var rn = Retangulo(Fc("the-nurse"), mw); var rl = Retangulo(aba.FilaLista, mw);
                                L($"f_foto dentro_escolhido={(Dentro(rn) ? 1 : 0)} dentro_lista={(Dentro(rl) ? 1 : 0)} linhas={aba.FilaLista.Children.Count} imagem={rtb.PixelWidth}x{rtb.PixelHeight} escolhido={R(rn)} lista={R(rl)}");
                                L("FIM"); t.Stop(); Application.Current.Shutdown();
                                break;
                            }
                    }
                }
                catch (Exception ex) { L("ERRO passo=" + passo + " " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }
    }
}
