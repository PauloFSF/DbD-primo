using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Obs;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StreakLogica = DBDOverlay.Core.WindowControllers.Streak.Streak;

namespace DBDOverlay.Core.Utils
{
    // Teste da 3h-10c: --diag-3h10c <log> <frente>  (app normal, com --diag-primeiro-plano <frente> e --diag-pasta-obs)
    //   Este modo escreve o pid do proprio app em <frente>: o vigia ve o app "na frente" (foco so logico; nada rouba o foco
    //   nem o cursor de quem usa o PC). Registra: item 3 (controles do topo da aba viraram linha dos cartoes), item 2 (marca
    //   do escolhido na lista da fila, contada nos pixels do desenho), L2#3 (fila atualizada no lugar), L2#4 (falha do OBS no
    //   log), L1#10 (limites do mapa), L1#6 (fim do laco de tamanho no Mover) e L1#8 (largura do cartao a 100%).
    public static class ModoTeste3h10c
    {
        private static string diag, frente;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h10c");
            if (i < 0 || i + 2 >= args.Length) return;
            diag = args[i + 1]; frente = args[i + 2];
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private const int WM_ENTERSIZEMOVE = 0x0231, WM_EXITSIZEMOVE = 0x0232;
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        private static IEnumerable<T> Todos<T>(DependencyObject raiz) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (c is T t) yield return t;
                foreach (var x in Todos<T>(c)) yield return x;
            }
        }

        private static RenderTargetBitmap Desenhar(Window j)
        {
            var raiz = (FrameworkElement)j.Content;
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz);
            return rtb;
        }

        private static RenderTargetBitmap Salvar(Window j, string arquivo)
        {
            var rtb = Desenhar(j);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
            return rtb;
        }

        // Pixels da cor c (tolerancia 16 por canal) no anel de 2 px por dentro do retangulo r
        private static int Anel(RenderTargetBitmap rtb, Rect r, Color c)
        {
            int w = rtb.PixelWidth, h = rtb.PixelHeight; var px = new byte[w * h * 4]; rtb.CopyPixels(px, w * 4, 0);
            int x0 = (int)Math.Round(r.X), y0 = (int)Math.Round(r.Y), x1 = (int)Math.Round(r.Right) - 1, y1 = (int)Math.Round(r.Bottom) - 1, n = 0;
            for (int y = Math.Max(0, y0); y <= Math.Min(h - 1, y1); y++)
                for (int x = Math.Max(0, x0); x <= Math.Min(w - 1, x1); x++)
                {
                    if (!(x - x0 < 2 || x1 - x < 2 || y - y0 < 2 || y1 - y < 2)) continue;
                    int i = (y * w + x) * 4;
                    if (Math.Abs(px[i + 2] - c.R) <= 16 && Math.Abs(px[i + 1] - c.G) <= 16 && Math.Abs(px[i] - c.B) <= 16) n++;
                }
            return n;
        }

        private static Rect Retangulo(FrameworkElement e, Window j) =>
            e.TransformToAncestor((Visual)j.Content).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        private static string R(Rect r) => $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        // A linha (Border) do cartao onde o controle mora
        private static Border LinhaDe(FrameworkElement x)
        {
            DependencyObject p = x;
            while (p != null && !(p is Border b && b.Parent is StackPanel)) p = LogicalTreeHelper.GetParent(p);
            return p as Border;
        }

        private static string Textos(FrameworkElement e) => e == null ? "" : string.Join(" / ", Todos<TextBlock>(e).Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x)));

        private static string LerLog()
        {
            var f = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Logs", "overlay-primo.log");
            if (!File.Exists(f)) return "";
            using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
            using (var r = new StreamReader(fs)) return r.ReadToEnd();
        }

        public static void Rodar()
        {
            if (diag == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diag, log.ToString(), new UTF8Encoding(false)); }
            var pastaDiag = Path.GetDirectoryName(diag);
            try { File.WriteAllText(frente, Process.GetCurrentProcess().Id.ToString()); } catch (Exception) { }
            int passo = -1;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            // estado entre os passos
            TextBox nomeTb = null; Slider sl = null; Border linhaNome = null, linhaFila = null;
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow mw) || !mw.IsLoaded) return;
                    var sd = Settings.Default;
                    var aba = typeof(MainWindow).GetField("streakTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(mw) as StreakTabView;
                    ToggleButton Tg(string n) => aba.FindName(n) as ToggleButton;
                    var w = StreakController.Overlay;
                    var fila = FilaController.Instance;
                    Grid Linha(string slug) => aba.FilaLista.Children.OfType<Grid>().FirstOrDefault(g => (string)g.Tag == slug);
                    TextBox Cx(Grid g, string n) => g?.Children.OfType<TextBox>().First(x => x.Name == n);
                    string Fl() => string.Join(";", fila.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total));
                    switch (++passo)
                    {
                        case 0: // preparo
                            {
                                sd.OcultarNaMinhaTela = false;
                                sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao(); sd.LayoutCartao = EstiloOverlay.Classico;
                                sd.RankingRodizio = false; sd.CompactoTamanho = 100;
                                Killers.AplicarIdiomaDosNomes(Killers.IdiomaPt);
                                if (Tg("AbertoToggleButton") is ToggleButton ab && ab.IsChecked != true) ab.IsChecked = true;
                                if (Tg("FilaBarraToggleButton") is ToggleButton fb && fb.IsChecked != true) fb.IsChecked = true;
                                fila.Fila.Limpar(); fila.Adicionar("the-nurse", 3);
                                w.TrocarArranjo();
                                L($"inicio pid={Process.GetCurrentProcess().Id}");
                                break;
                            }
                        case 1: // item 3: onde moram e com que estilo
                            {
                                nomeTb = Todos<TextBox>(aba).FirstOrDefault(x => x.Name == "NomeDoStreakTextBox");
                                sl = Todos<Slider>(aba).FirstOrDefault(x => x.Name == "EscalaFilaSlider");
                                linhaNome = LinhaDe(nomeTb); linhaFila = LinhaDe(sl);
                                var la = LinhaDe(Tg("AbertoToggleButton")); var lf = LinhaDe(Tg("FilaBarraToggleButton"));
                                var pn = linhaNome?.Parent as StackPanel; var pf = linhaFila?.Parent as StackPanel;
                                int iN = pn?.Children.IndexOf(linhaNome) ?? -1, iF = pf?.Children.IndexOf(linhaFila) ?? -1;
                                var anterior = pn != null && iN > 0 ? pn.Children[iN - 1] as FrameworkElement : null;
                                var seguinte = pf != null && iF + 1 < pf.Children.Count ? pf.Children[iF + 1] as FrameworkElement : null;
                                object Rs(string k) => aba.TryFindResource(k);
                                L($"i3_nome achado={(nomeTb != null ? 1 : 0)} cartao_streak={(la != null && la.Parent == pn ? 1 : 0)} estilo_caixa={(nomeTb?.Style == Rs("TextBoxInputStyle") ? 1 : 0)} estilo_linha={(linhaNome?.Style == Rs("CfgLinhaStyle") ? 1 : 0)} " +
                                  $"textos=\"{Textos(linhaNome)}\" anterior=\"{Textos(anterior)}\"");
                                L($"i3_fila achado={(sl != null ? 1 : 0)} cartao_fila={(lf != null && lf.Parent == pf ? 1 : 0)} logo_antes_da_barra={(seguinte != null && seguinte == lf ? 1 : 0)} estilo_slider={(sl?.Style == Rs("Horizontal_Slider") ? 1 : 0)} " +
                                  $"estilo_linha={(linhaFila?.Style == Rs("CfgLinhaStyle") ? 1 : 0)} tag={linhaFila?.Tag} textos=\"{Textos(linhaFila)}\"");
                                var filhos = aba.StreakSecoes.Children.OfType<FrameworkElement>().ToList();
                                L($"i3_secoes filhos={filhos.Count} nao_cartao={filhos.Count(f => !(f is Border))} escala_solta={filhos.Count(f => (f.Tag as string)?.StartsWith("escala:") == true)} " +
                                  $"nome_solto={(filhos.Any(f => f == nomeTb || (f is Panel p && p.Children.Contains(nomeTb))) ? 1 : 0)}");
                                // os mesmos eventos e chaves: escreve, move o slider, confere a configuracao e o arquivo gravado
                                string nome0 = sd.NomeDoStreak; double larg0 = FilaController.Overlay.Width; int esc0 = EscalaOverlay.Porcento(EscalaOverlay.Fila);
                                nomeTb.Text = "T3H10C"; sl.Value = 130;
                                string cfgPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
                                sd.Save();
                                string txt = File.Exists(cfgPath) ? File.ReadAllText(cfgPath) : "";
                                var m = System.Text.RegularExpressions.Regex.Match(txt, "name=\"FilaEscala\"[^>]*>\\s*<value>(\\d+)</value>");
                                L($"i3_funciona nome_chave={sd.NomeDoStreak} nome_no_arquivo={(txt.Contains("T3H10C") ? 1 : 0)} escala_fila={EscalaOverlay.Porcento(EscalaOverlay.Fila)} escala_no_arquivo={(m.Success ? m.Groups[1].Value : "?")} " +
                                  $"barra_antes={N(larg0)} barra_depois={N(FilaController.Overlay.Width)} esc_antes={esc0}");
                                nomeTb.Text = nome0 ?? ""; sl.Value = esc0;
                                L($"i3_volta nome=\"{sd.NomeDoStreak}\" escala_fila={EscalaOverlay.Porcento(EscalaOverlay.Fila)} barra={N(FilaController.Overlay.Width)}");
                                mw.MostrarAbaStreak(); mw.UpdateLayout(); aba.StreakScroll.ScrollToTop(); mw.UpdateLayout();
                                break;
                            }
                        case 2:
                            Salvar(mw, Path.Combine(pastaDiag, "aba_streak_topo.png"));
                            linhaFila.BringIntoView(new Rect(0, -120, 10, 300)); mw.UpdateLayout();
                            break;
                        case 3:
                            Salvar(mw, Path.Combine(pastaDiag, "aba_fila_tamanho.png"));
                            // item 2: busca "the", escolhe a Trapper; a foto sai no passo seguinte
                            aba.FilaBuscaTextBox.Text = "the";
                            {
                                var b = aba.FilaKillers.First(x => (string)x.Tag == "the-trapper");
                                b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));
                                mw.UpdateLayout(); b.BringIntoView(new Rect(0, -60, 10, 120)); mw.UpdateLayout(); // o escolhido tem que estar na foto
                            }
                            break;
                        case 4:
                            {
                                var rtb = Salvar(mw, Path.Combine(pastaDiag, "aba_fila_marcado.png"));
                                var cor = StreakTabView.MarcaBrush.Color;
                                var esc = aba.FilaKillers.First(x => (string)x.Tag == "the-trapper");
                                var outro = aba.FilaKillers.First(x => (string)x.Tag == "the-nurse");
                                var vis = aba.FilaKillers.Where(x => x.Visibility == Visibility.Visible).ToList(); int ie = vis.IndexOf(esc);
                                var viz = vis[ie > 0 ? ie - 1 : ie + 1]; // o vizinho de cima na lista, na foto junto com o escolhido
                                Rect re = Retangulo(esc, mw), ro = Retangulo(viz, mw);
                                bool Dentro(Rect r) => r.X >= 0 && r.Y >= 0 && r.Right <= rtb.PixelWidth && r.Bottom <= rtb.PixelHeight;
                                L($"i2_marca dentro_escolhido={(Dentro(re) ? 1 : 0)} dentro_outro={(Dentro(ro) ? 1 : 0)} escolhido={aba.FilaEscolhido} vizinho={viz.Tag} px_escolhido={Anel(rtb, re, cor)} px_outro={Anel(rtb, ro, cor)} rect_escolhido={R(re)} rect_outro={R(ro)} " +
                                  $"imagem={rtb.PixelWidth}x{rtb.PixelHeight} cor=#{cor.R:X2}{cor.G:X2}{cor.B:X2} perimetro={N(2 * (re.Width + re.Height))}");
                                // par: escolher outro muda a marca de lugar
                                outro.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, outro)); mw.UpdateLayout();
                                outro.BringIntoView(new Rect(0, -60, 10, 120)); mw.UpdateLayout();
                                var rtb2 = Desenhar(mw);
                                L($"i2_troca escolhido={aba.FilaEscolhido} px_trapper={Anel(rtb2, Retangulo(esc, mw), cor)} px_nurse={Anel(rtb2, Retangulo(outro, mw), cor)}");
                                break;
                            }
                        case 5: // L2#3: a fila atualizada no lugar (foco so logico: o LostFocus e o que o Tab dispara)
                            {
                                fila.Fila.Limpar(); fila.Adicionar("the-nurse", 5); fila.Adicionar("the-trapper", 3);
                                var g0 = Linha("the-nurse"); var fe = Cx(g0, "Fila_feitos"); var to = Cx(g0, "Fila_total");
                                fe.Text = "2"; fe.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent, fe));
                                L($"l23_tab fila={Fl()} linha_na_tela={(aba.FilaLista.Children.Contains(g0) ? 1 : 0)} total_na_tela={(to.Parent == g0 && aba.FilaLista.Children.Contains(g0) ? 1 : 0)} mesmo_campo={(ReferenceEquals(Cx(Linha("the-nurse"), "Fila_total"), to) ? 1 : 0)}");
                                var g1 = Linha("the-trapper"); var x1 = g1.Children.OfType<Button>().First(b => (string)b.Content == "×");
                                var fe1 = Cx(g1, "Fila_feitos"); fe1.Text = "1"; fe1.RaiseEvent(new RoutedEventArgs(UIElement.LostFocusEvent, fe1));
                                L($"l23_x fila={Fl()} x_na_tela={(x1.Parent == g1 && aba.FilaLista.Children.Contains(g1) ? 1 : 0)}");
                                x1.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, x1));
                                L($"l23_x_clicado fila={Fl()}");
                                fila.Adicionar("the-trapper", 3);
                                var tt = Cx(Linha("the-nurse"), "Fila_total"); tt.Text = "7"; // digitado, sem Enter
                                fila.Mais("the-trapper"); // atalho chega
                                L($"l23_atalho fila={Fl()} total_nurse_texto={Cx(Linha("the-nurse"), "Fila_total").Text} feitos_trapper_texto={Cx(Linha("the-trapper"), "Fila_feitos").Text}");
                                aba.GravarLinha("the-nurse", Cx(Linha("the-nurse"), "Fila_total"));
                                L($"l23_atalho_gravou fila={Fl()}");
                                // par: edicao recusada volta pro gravado
                                var tv = Cx(Linha("the-nurse"), "Fila_total"); tv.Text = "";
                                var erro = aba.GravarLinha("the-nurse", tv);
                                L($"l23_recusada erro=\"{erro}\" fila={Fl()} total_texto={Cx(Linha("the-nurse"), "Fila_total").Text}");
                                // par: killer novo refaz a lista
                                var antes = Linha("the-nurse"); fila.Adicionar("the-huntress", 2);
                                L($"l23_refaz fila={Fl()} linhas={aba.FilaLista.Children.OfType<Grid>().Count()} refeita={(aba.FilaLista.Children.Contains(antes) ? 0 : 1)}");
                                // sem nada digitado, o atalho atualiza o campo
                                fila.Mais("the-huntress");
                                L($"l23_atalho_sem_texto feitos_huntress_texto={Cx(Linha("the-huntress"), "Fila_feitos").Text} fila={Fl()}");
                                break;
                            }
                        case 6: // L2#4: falha do OBS vai pro log
                            {
                                var ex = ExportadorObs.Instance; var orig = ex.Pasta;
                                var f0 = ex.Fontes.First(f => f.Janela() != null);
                                ex.Passo();
                                var falso = Path.Combine(pastaDiag, "nao_e_pasta.txt"); File.WriteAllText(falso, "x");
                                int n0 = LerLog().Length; ex.Pasta = Path.Combine(falso, "sub"); ex.Passo(); ex.Pasta = orig;
                                L($"l24_pasta tem={(LerLog().Substring(n0).Contains("a pasta dos PNGs nao pode ser criada") ? 1 : 0)}");
                                var tmpDir = f0.Arquivo + ".tmp"; Directory.CreateDirectory(tmpDir);
                                n0 = LerLog().Length; f0.Pendente = true; ex.Passo(); Directory.Delete(tmpDir);
                                L($"l24_gravar fonte={f0.Nome} tem={(LerLog().Substring(n0).Contains("nao foi gravado") ? 1 : 0)}");
                                int rf = f0.RenameFalhou;
                                using (new FileStream(f0.Arquivo, FileMode.Open, FileAccess.Read, FileShare.Read))
                                { n0 = LerLog().Length; f0.Pendente = true; ex.Passo(); }
                                L($"l24_troca tem={(LerLog().Substring(n0).Contains("a troca do PNG") ? 1 : 0)} rename_falhou={f0.RenameFalhou - rf}");
                                int esc0 = f0.Escritas; n0 = LerLog().Length; f0.Pendente = true; ex.Passo();
                                L($"l24_normal aviso_obs={(LerLog().Substring(n0).Contains("OBS:") ? 1 : 0)} gravou={f0.Escritas - esc0}");
                                break;
                            }
                        case 7: // L1#10: mapa aberto com 450x495 salvo, Restaurar tamanho
                            {
                                var mapa = MapOverlayController.Overlay;
                                sd.IsMapOverlayOpened = true; mapa.Show();
                                sd.MapOverlayRect = "100,100,450,495";
                                mapa.MinWidth = 0; mapa.MinHeight = 0; mapa.MaxWidth = double.PositiveInfinity; mapa.MaxHeight = double.PositiveInfinity; // como na janela nova (o construtor chama com os limites de fabrica)
                                typeof(MapOverlayWindow).GetMethod("SetOverlaySettings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mapa, null);
                                mapa.UpdateLayout();
                                L($"l110_abriu {N(mapa.ActualWidth)}x{N(mapa.ActualHeight)} min={N(mapa.MinWidth)}x{N(mapa.MinHeight)} max={N(mapa.MaxWidth)}x{N(mapa.MaxHeight)}");
                                mapa.ResetSize(); mapa.UpdateLayout();
                                break;
                            }
                        case 8:
                            {
                                var mapa = MapOverlayController.Overlay;
                                L($"l110_restaurar {N(mapa.ActualWidth)}x{N(mapa.ActualHeight)} salvo={sd.MapOverlayRect}");
                                sd.MapOverlayRect = "100,100,90,99";
                                mapa.MinWidth = 0; mapa.MinHeight = 0; mapa.MaxWidth = double.PositiveInfinity; mapa.MaxHeight = double.PositiveInfinity; // como na janela nova (o construtor chama com os limites de fabrica)
                                typeof(MapOverlayWindow).GetMethod("SetOverlaySettings", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(mapa, null);
                                mapa.UpdateLayout();
                                break;
                            }
                        case 9:
                            {
                                var mapa = MapOverlayController.Overlay;
                                L($"l110_pequeno {N(mapa.ActualWidth)}x{N(mapa.ActualHeight)} min={N(mapa.MinWidth)}x{N(mapa.MinHeight)}");
                                mapa.ResetSize();
                                // L1#6: no Mover, o laco de tamanho do Windows (puxar a borda) termina com WM_EXITSIZEMOVE
                                Tg("MoverToggleButton").IsChecked = true;
                                break;
                            }
                        case 10:
                            {
                                var h = new WindowInteropHelper(w).Handle;
                                double nl = w.Left + 37, nt = w.Top + 23, nw = w.Width + 41, nh = w.Height + 19;
                                SendMessage(h, WM_ENTERSIZEMOVE, IntPtr.Zero, IntPtr.Zero);
                                w.Left = nl; w.Top = nt; w.Width = nw; w.Height = nh;
                                SendMessage(h, WM_EXITSIZEMOVE, IntPtr.Zero, IntPtr.Zero);
                                L($"l16_mover mover={(StreakController.Instance.CanBeMoved ? 1 : 0)} salvo={sd.StreakOverlayRect} esperado={Math.Round(nl)},{Math.Round(nt)},{Math.Round(nw)},{Math.Round(nh)}");
                                Tg("MoverToggleButton").IsChecked = false;
                                w.VoltarCartao();
                                L($"l16_depois janela={Math.Round(w.Left)},{Math.Round(w.Top)},{Math.Round(w.Width)},{Math.Round(w.Height)} esperado={Math.Round(nl)},{Math.Round(nt)},{Math.Round(nw)},{Math.Round(nh)}");
                                // par: sem o Mover, o fim do laco nao grava
                                var r1 = sd.StreakOverlayRect; w.Width = w.Width + 25;
                                SendMessage(h, WM_EXITSIZEMOVE, IntPtr.Zero, IntPtr.Zero);
                                L($"l16_par_sem_mover mover={(StreakController.Instance.CanBeMoved ? 1 : 0)} gravou={(sd.StreakOverlayRect != r1 ? 1 : 0)}");
                                w.VoltarCartao();
                                break;
                            }
                        case 11: // L1#8: largura do cartao a 100% x todo killer, PT e EN, 4 layouts
                            {
                                var nenhum = new StreakLogica(888, 888);
                                double esc = CartaoCompacto.EscalaDe(100);
                                foreach (var idioma in new[] { Killers.IdiomaPt, Killers.IdiomaEn })
                                {
                                    Killers.AplicarIdiomaDosNomes(idioma);
                                    foreach (var lay in EstiloOverlay.Layouts)
                                    {
                                        // 3h-11 e4p4: desde a etapa 4 a janela tambem cabe os survivors (medido no conferir_3h11c W1/W2); o L1#8 segue medindo a conta dos killers
                                        StreakOverlayWindow.JanelaSoKillers = true; var pad = StreakOverlayWindow.TamanhoPadraoCartao(lay, esc, 1, 1); StreakOverlayWindow.JanelaSoKillers = false;
                                        // o calculo de antes (3h-10b): so o "SEM KILLER" (o Compacto ja usava o nome mais longo)
                                        var kAntigo = EstiloOverlay.EhCompacto(lay) ? Killers.PorSlug(StreakOverlayWindow.MaisLongo) : null;
                                        var ant = StreakOverlayWindow.TamanhoNatural(StreakOverlayWindow.CriarCartao(lay, nenhum, kAntigo, null, null, true, true, 888, 888, esc, 1, 1));
                                        Size maior = new Size(0, 0); string quem = ""; int passam = 0, passamAntes = 0;
                                        foreach (var k in Killers.Todos)
                                        {
                                            var nat = StreakOverlayWindow.TamanhoNatural(StreakOverlayWindow.CriarCartao(lay, nenhum, k, null, null, true, true, 888, 888, esc, 1, 1));
                                            if (nat.Width > maior.Width) { maior = nat; quem = k.Slug; }
                                            if (nat.Width > pad.Width + 0.5 || nat.Height > pad.Height + 0.5) passam++;
                                            if (nat.Width > ant.Width + 0.5 || nat.Height > ant.Height + 0.5) passamAntes++;
                                        }
                                        L($"l18 idioma={idioma} layout={lay} padrao={N(pad.Width)}x{N(pad.Height)} antes={N(ant.Width)}x{N(ant.Height)} maior={N(maior.Width)}x{N(maior.Height)} maior_killer={quem} passam={passam} passavam={passamAntes}");
                                    }
                                }
                                Killers.AplicarIdiomaDosNomes(Killers.IdiomaPt);
                                sd.LayoutCartao = EstiloOverlay.Lateral;
                                StreakController.Instance.EscolherKiller(StreakOverlayWindow.MaisLongo);
                                w.TrocarArranjo(); w.UpdateLayout();
                                break;
                            }
                        case 12:
                            {
                                w.UpdateLayout();
                                Salvar(w, Path.Combine(pastaDiag, "lateral_pt_negociante.png"));
                                var vb = (Viewbox)w.FindName("BRVista"); var filho = vb.Child as FrameworkElement;
                                double k = filho == null || filho.ActualWidth < 1 ? 0 : Math.Min(vb.ActualWidth / filho.ActualWidth, vb.ActualHeight / filho.ActualHeight);
                                L($"l18_janela layout={sd.LayoutCartao} janela={N(w.Width)}x{N(w.Height)} vista={N(vb.ActualWidth)}x{N(vb.ActualHeight)} cartao={N(filho?.ActualWidth ?? 0)}x{N(filho?.ActualHeight ?? 0)} escala={k.ToString("0.###", CultureInfo.InvariantCulture)} " +
                                  $"textos=\"{(filho == null ? "" : string.Join(" / ", Todos<TextBlock>(filho).Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x))))}\"");
                                sd.LayoutCartao = EstiloOverlay.Classico; w.TrocarArranjo();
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
