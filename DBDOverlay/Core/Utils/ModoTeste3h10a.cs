using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Windows;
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
    // Testes da 3h-10a:
    //   --teste-3h10a <retratos> <saida>  (sem tela, sem gravar) grava <saida>\3h10a.txt: etiqueta BEST nos Compactos
    //        (item 3), nome de cada killer no ranking em PT e EN com recorde de 1, 2 e 3 digitos (L1#4), nomes do processo
    //        do jogo (L1#5), data dos PNGs gravados um atras do outro (L2#1), a conta do "sobra 40 px" (item 4); e PNGs.
    //   --diag-3h10a <arquivo>            (app normal, com --diag-pasta-obs) fila vazia com a barra aberta (L2#2), + e - da
    //        fila pela aba (item 6), foco na janela do ranking no Mover (L1#1) e o WM_MOVING nos overlays (item 4).
    public static class ModoTeste3h10a
    {
        private static string diag;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h10a");
            if (i >= 0 && i + 1 < args.Length) diag = args[i + 1];
        }

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h10a");
            if (i < 0) return false;
            StreakController.SemGravar = true; FilaController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pasta = args[i + 2];
            Directory.CreateDirectory(pasta);
            var o = new StringBuilder();
            try { Rodar(args[i + 1], pasta, o); o.Append("FIM\n"); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(pasta, "3h10a.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static void Png(FrameworkElement e, double w, double h, string arquivo, Color? fundo = null)
        {
            var tela = new Grid { Width = w, Height = h, Background = new SolidColorBrush(fundo ?? Color.FromRgb(0x22, 0x23, 0x28)) };
            var pai = e.Parent as Panel; pai?.Children.Remove(e);
            tela.Children.Add(e);
            tela.Measure(new Size(w, h)); tela.Arrange(new Rect(0, 0, w, h)); tela.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(w), (int)Math.Ceiling(h), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(tela);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        // O texto que o TextBlock desenhou de fato (com reticencia, se cortou)
        public static string Desenhado(TextBlock tb)
        {
            var sb = new StringBuilder();
            void Andar(Drawing d)
            {
                if (d is DrawingGroup g) foreach (var c in g.Children) Andar(c);
                else if (d is GlyphRunDrawing gr && gr.GlyphRun?.Characters != null) sb.Append(new string(gr.GlyphRun.Characters.ToArray()));
            }
            var dr = VisualTreeHelper.GetDrawing(tb);
            if (dr != null) Andar(dr);
            return sb.ToString();
        }

        private static IEnumerable<T> Todos<T>(DependencyObject raiz) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (c is T t) yield return t;
                foreach (var x in Todos<T>(c)) yield return x;
            }
        }

        private static void Rodar(string retratos, string pasta, StringBuilder o)
        {
            Settings.Default.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            Settings.Default.NomeDoStreak = "4K";
            Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
            var nurse = Killers.PorSlug("the-nurse");
            string Achar(Killer k) => Killers.ProcurarRetrato(retratos, k);

            // ---- item 3: os 4 layouts (BEST em 2,5 s, WR em 7,5 s nos Compactos) e a etiqueta medida
            foreach (var lay in new[] { EstiloOverlay.Classico, EstiloOverlay.Lateral, EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
            {
                foreach (var t in new[] { 2.5, 7.5 })
                {
                    var arq = Achar(nurse);
                    var c = StreakOverlayWindow.CriarCartao(lay, new StreakLogica(12, 34), nurse, arq, arq == null ? null : StreakOverlayWindow.Carregar(arq), true, true, 34, 186, 1, 1, 1, "");
                    var cc = c as CartaoCompacto;
                    cc?.MostrarNoTempo(t);
                    var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, 1, 1, 1);
                    var vb = new Viewbox { Stretch = Stretch.Uniform, Width = jan.Width, Height = jan.Height, VerticalAlignment = VerticalAlignment.Top, Child = c };
                    Png(vb, jan.Width, jan.Height, Path.Combine(pasta, $"layout_{lay}_{(t < 5 ? "best" : "wr")}.png"));
                    if (cc == null) { if (t < 5) o.Append($"layout {lay} sem_etiqueta\n"); continue; }
                    var ePB = cc.EtiquetaPB; var eWR = cc.EtiquetaWR;
                    Rect Caixa(FrameworkElement e) => e.TransformToAncestor(cc).TransformBounds(new Rect(e.RenderSize));
                    var rotulos = Todos<TextBlock>(ePB).Select(x => x.Text).ToList();
                    o.Append($"etiqueta {lay} t={N(t)} rotulo=\"{ePB.Tag}\" letras=\"{string.Join("", rotulos)}\" pb={RectS(Caixa(ePB))} pb_valor={RectS(Caixa(cc.RecordeNumero))} " +
                             $"pb_opac={N(cc.LinhaPB.Opacity)} wr={RectS(Caixa(eWR))} wr_valor={RectS(Caixa(cc.ValorWR))} wr_opac={N(cc.LinhaWR.Opacity)}\n");
                }
            }

            // ---- L1#4: nome de cada killer no ranking, PT e EN, recorde 1, 12 e 123
            foreach (var idioma in new[] { Killers.IdiomaPt, Killers.IdiomaEn })
            {
                Killers.AplicarIdiomaDosNomes(idioma);
                foreach (var rec in new[] { 1, 12, 123 })
                    foreach (var k in Killers.Todos)
                    {
                        var rk = new RankingBR(new List<ItemRanking> { new ItemRanking(k.Slug, k, rec) }, Achar);
                        rk.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); rk.Arrange(new Rect(rk.DesiredSize)); rk.UpdateLayout();
                        var rtb = new RenderTargetBitmap((int)Math.Ceiling(rk.DesiredSize.Width), (int)Math.Ceiling(rk.DesiredSize.Height), 96, 96, PixelFormats.Pbgra32);
                        rtb.Render(rk);
                        var tb = Todos<TextBlock>(rk).FirstOrDefault(x => x.Text == k.NomeExibido);
                        if (tb == null) { o.Append($"rk idioma={idioma} killer={k.Slug} rec={rec} SEM_NOME\n"); continue; }
                        var des = Desenhado(tb);
                        o.Append($"rk idioma={idioma} killer={k.Slug} rec={rec} fonte={N(tb.FontSize)} largura={N(tb.ActualWidth)} cortado={(des != tb.Text ? 1 : 0)} texto=\"{tb.Text}\" desenhado=\"{des}\"\n");
                    }
                // PNG: os 3 nomes longos do pedido (PT) ou o Skull Merchant (EN), com 1, 2 e 3 digitos
                var longos = Killers.Todos.Where(k => new[] { "Negociante de Crânios", "O Senhor das Trevas", "A Mestra da Matilha", "The Skull Merchant" }.Contains(k.NomeExibido)).ToList();
                foreach (var rec in new[] { 1, 12, 123 })
                {
                    var itens = longos.Select(k => new ItemRanking(k.Slug, k, rec)).ToList();
                    if (itens.Count == 0) continue;
                    var rk = new RankingBR(itens, Achar);
                    rk.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    Png(rk, rk.DesiredSize.Width, rk.DesiredSize.Height, Path.Combine(pasta, $"ranking_{idioma}_{rec}.png"));
                }
            }
            Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);

            // ---- L1#5: nomes do processo do jogo
            foreach (var n in new[] { "DeadByDaylight-Win64-Shipping", "DeadByDaylight-EGS-Shipping", "DeadByDaylight-WinGDK-Shipping", "DeadByDaylight-WinGDK", "deadbydaylight-wingdk-shipping", "python" })
                o.Append($"jogo nome={n} jogo={(WindowsServices.EhNomeDoJogo(n) ? 1 : 0)}\n");

            // ---- L2#1: data de modificacao de PNGs gravados um atras do outro (pasta de teste)
            var dObs = Path.Combine(pasta, "obs_datas"); Directory.CreateDirectory(dObs);
            var img = BitmapSource.Create(4, 4, 96, 96, PixelFormats.Pbgra32, null, new byte[64], 16);
            long Seg(string f) => new DateTimeOffset(File.GetLastWriteTimeUtc(f)).ToUnixTimeSeconds();
            string a1 = Path.Combine(dObs, "streak.png"), a2 = Path.Combine(dObs, "fila.png"), a3 = Path.Combine(dObs, "solto.png");
            var ini = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
            var seq = new List<string>();
            for (int i = 0; i < 4; i++) { ExportadorObs.GravarAtomico(img, a1); seq.Add(Seg(a1).ToString()); }
            o.Append($"obs gravar seq={string.Join(",", seq)} agora={ini}\n");
            seq.Clear();
            ExportadorObs.GravarAtomico(img, a2); seq.Add(Seg(a2).ToString());
            var png = File.ReadAllBytes(a2);
            for (int i = 0; i < 3; i++) { ExportadorObs.GravarBytesAtomico(png, a2); seq.Add(Seg(a2).ToString()); } // o "congelado ao fechar": mesmo caminho do Limpar
            o.Append($"obs fechar seq={string.Join(",", seq)}\n");
            seq.Clear();
            for (int i = 0; i < 3; i++) { File.WriteAllBytes(a3, png); seq.Add(Seg(a3).ToString()); } // par negativo: gravar sem o conserto
            o.Append($"obs solto seq={string.Join(",", seq)} fim={DateTimeOffset.UtcNow.ToUnixTimeSeconds()}\n");

            // ---- item 4: a conta (tela 1920x1080 e outra a direita 1280x1024), 40 px
            var telas = new List<Rect> { new Rect(0, 0, 1920, 1080), new Rect(1920, 0, 1280, 1024) };
            var casos = new (string, Rect)[] {
                ("canto_exato", new Rect(0, 0, 300, 150)), ("canto_dir_baixo_exato", new Rect(1620, 930, 300, 150)),
                ("sobra_40_esq", new Rect(-260, 100, 300, 150)), ("sobra_10_esq", new Rect(-290, 100, 300, 150)),
                ("sobra_40_cima", new Rect(100, -110, 300, 150)), ("muito_acima", new Rect(100, -900, 300, 150)),
                ("sobra_40_baixo", new Rect(100, 1040, 300, 150)), ("fora_baixo", new Rect(100, 1300, 300, 150)),
                ("muito_dir", new Rect(5000, 100, 300, 150)), ("na_tela2", new Rect(2000, 900, 300, 150)), ("entre_telas", new Rect(1800, 100, 300, 150)),
                ("pequeno_20x20", new Rect(-50, -50, 20, 20)) };
            foreach (var (nome, r) in casos)
                o.Append($"limite caso={nome} de={RectS(r)} para={RectS(PosicaoSalva.PeloMenosVisivel(r, telas, 40))}\n");
            // PosicaoSalva.Ler nas telas de verdade: 40 px visiveis vale, 39 vai pro padrao
            var t0 = PosicaoSalva.Telas()[0];
            foreach (var (nome, x) in new[] { ("ler_sobra_40", t0.Right - 40), ("ler_sobra_39", t0.Right - 39), ("ler_sobra_200", t0.Right - 200), ("ler_esq_40", t0.Left - 260), ("ler_esq_39", t0.Left - 261) })
                o.Append($"ler caso={nome} x={N(x)} vale={(PosicaoSalva.Ler($"{(int)x},100,300,150", "teste", out _) ? 1 : 0)}\n");
            // o gancho do WM_MOVING, chamado com um RECT de verdade (memoria nao gerenciada), na tela principal
            var prim = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
            foreach (var (nome, x, y) in new[] { ("gancho_borda", prim.Left, prim.Top), ("gancho_fora", prim.Left - 1000, prim.Top), ("gancho_baixo", prim.Left + 10, prim.Bottom + 500) })
            {
                var res = Gancho(x, y, 300, 150);
                o.Append($"gancho caso={nome} de={x},{y} para={res.Item1},{res.Item2} mudou={res.Item3} tela={prim.Left},{prim.Top},{prim.Width},{prim.Height} k={N(SystemParameters.PrimaryScreenWidth / prim.Width)}\n");
            }
        }

        public static (int, int, bool) Gancho(int x, int y, int w, int h)
        {
            var r = new ArrastoLimitado.RECT { Left = x, Top = y, Right = x + w, Bottom = y + h };
            var p = Marshal.AllocHGlobal(Marshal.SizeOf<ArrastoLimitado.RECT>());
            try
            {
                Marshal.StructureToPtr(r, p, false);
                bool handled = false;
                ArrastoLimitado.Gancho(IntPtr.Zero, ArrastoLimitado.WM_MOVING, IntPtr.Zero, p, ref handled);
                var n = Marshal.PtrToStructure<ArrastoLimitado.RECT>(p);
                return (n.Left, n.Top, handled);
            }
            finally { Marshal.FreeHGlobal(p); }
        }

        private static string RectS(Rect r) => r.IsEmpty ? "-" : $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        // ================= diag no app normal =================
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int n);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out ArrastoLimitado.RECT r);
        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        private static string Frente() { var sb = new StringBuilder(256); GetWindowText(GetForegroundWindow(), sb, 256); return sb.ToString(); }

        public static void Rodar()
        {
            if (diag == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diag, log.ToString(), new UTF8Encoding(false)); }
            var pastaDiag = Path.GetDirectoryName(diag);
            int fase = -1;
            Window outra = null;
            var mostrei = new List<Window>();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow) || !Application.Current.MainWindow.IsLoaded) return;
                    var sd = Settings.Default;
                    var aba = typeof(MainWindow).GetField("streakTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(Application.Current.MainWindow) as StreakTabView;
                    ToggleButton Tg(string n) => aba?.FindName(n) as ToggleButton;
                    var w = StreakController.Overlay;
                    var fw = FilaController.Overlay;
                    var fc = FilaController.Instance;
                    Button Bt(string slug, string nome) => aba.FilaLinhas.FirstOrDefault(g => (string)g.Tag == slug)?.Children.OfType<Button>().FirstOrDefault(b => b.Name == nome);
                    string Linha(string slug) { var p = fc.Fila.De(slug); var m = Bt(slug, "Fila_mais"); var n = Bt(slug, "Fila_menos"); return $"feitos={p?.Feitos} total={p?.Total} mais_ativo={m?.IsEnabled} menos_ativo={n?.IsEnabled}"; }
                    void Clicar(Button b) => b?.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b));
                    string Pilula()
                    {
                        var b = fw.BarraAtual;
                        var r = b.PilulaFila.TransformToAncestor(fw).TransformBounds(new Rect(b.PilulaFila.RenderSize));
                        return $"pilula_tela={N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)} escala={N(FilaOverlayWindow.EscalaTotal)} janela={N(fw.Width)}x{N(fw.Height)} visivel={fw.IsVisible} na_barra={b.Pilulas.Count}";
                    }
                    switch (fase++)
                    {
                        case -1:
                            sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao(); sd.LayoutCartao = EstiloOverlay.Classico;
                            sd.RankingRodizio = true; sd.StreakRankingPos = "";
                            StreakController.Instance.RecordesKiller["the-nurse"] = 5;
                            if (Tg("AbertoToggleButton") is ToggleButton ab && ab.IsChecked != true) ab.IsChecked = true;
                            w.TrocarArranjo();
                            fc.Fila.Limpar(); fc.Avisar();
                            if (Tg("FilaBarraToggleButton") is ToggleButton fb && fb.IsChecked != true) fb.IsChecked = true;
                            break;
                        case 0: // L2#2: fila vazia, barra aberta
                            L($"fila_vazia {Pilula()}");
                            SalvarJanela(fw, Path.Combine(pastaDiag, "fila_vazia.png"));
                            fc.Adicionar("the-nurse", 8);
                            break;
                        case 1:
                            L($"fila_com_killer {Pilula()}");
                            SalvarJanela(fw, Path.Combine(pastaDiag, "fila_com_killer.png"));
                            // item 6: + e - da aba
                            L($"fila_inicio {Linha("the-nurse")}");
                            Clicar(Bt("the-nurse", "Fila_mais")); Clicar(Bt("the-nurse", "Fila_mais")); Clicar(Bt("the-nurse", "Fila_mais"));
                            L($"fila_mais3 {Linha("the-nurse")}");
                            Clicar(Bt("the-nurse", "Fila_menos"));
                            L($"fila_menos1 {Linha("the-nurse")}");
                            Clicar(Bt("the-nurse", "Fila_menos")); Clicar(Bt("the-nurse", "Fila_menos"));
                            L($"fila_zero {Linha("the-nurse")} menos_direto={fc.Menos("the-nurse")} depois {Linha("the-nurse")}");
                            fc.Definir("the-nurse", "3", "2"); Clicar(Bt("the-nurse", "Fila_mais"));
                            L($"fila_total {Linha("the-nurse")} mais_direto={fc.Mais("the-nurse")} depois {Linha("the-nurse")}");
                            var tot = aba.FilaLinhas.FirstOrDefault(g => (string)g.Tag == "the-nurse")?.Children.OfType<TextBox>().FirstOrDefault(x => x.Name == "Fila_total");
                            L($"fila_total_editavel existe={(tot != null)} so_leitura={tot?.IsReadOnly} ativo={tot?.IsEnabled} coluna={(tot == null ? -1 : Grid.GetColumn(tot))}");
                            // foto da aba Streak e retrato rolada ate a "Fila de pedidos", com a linha em 1 de 3 (os dois botoes
                            // acesos); no tick seguinte volta pro 3 de 3 do passo acima, pra nada mudar no resto do teste
                            fc.Definir("the-nurse", "3", "1");
                            var mw = (MainWindow)Application.Current.MainWindow;
                            mw.MostrarAbaStreak(); mw.UpdateLayout();
                            var linha = aba.FilaLinhas.FirstOrDefault(g => (string)g.Tag == "the-nurse");
                            linha?.BringIntoView(new Rect(0, -90, Math.Max(1, linha.ActualWidth), linha.ActualHeight + 150)); mw.UpdateLayout();
                            L($"aba_fila aba_streak={(mw.StreakTab.IsChecked == true)} linha={(linha != null)} na_tela={(linha != null && linha.IsVisible)} {Linha("the-nurse")}");
                            break; // a foto sai no proximo tick: a barrinha do menu anima 0,15 s (MenuTabStyle.xaml)
                        case 2: // L1#1: Mover ligado, a janela do ranking abre
                            SalvarJanela(Application.Current.MainWindow, Path.Combine(pastaDiag, "aba_fila.png"));
                            fc.Definir("the-nurse", "3", "3");
                            Tg("MoverToggleButton").IsChecked = true;
                            L($"mover_ligado mover={StreakController.Instance.CanBeMoved} ranking_aberto={(w.RankingMover?.IsVisible == true)} titulo=\"{w.RankingMover?.Title}\"");
                            break;
                        case 3:
                            // o clique ativa a janela e o Windows chama o vigia (EVENT_SYSTEM_FOREGROUND). Activate() de verdade nao
                            // pega o primeiro plano com outro programa na frente (medido: ficou o navegador) e roubaria o foco de quem
                            // usa o PC; entao a janela da frente e fingida e o vigia roda inteiro (titulo, lista, desligar o Mover)
                            var hr = new WindowInteropHelper(w.RankingMover).Handle;
                            WindowsServices.FrenteParaTeste = () => hr.ToInt32();
                            try { WindowsServices.Instance.HandleWindowEvent(0, 3, hr.ToInt32(), 0, 0, 0, 0); } finally { WindowsServices.FrenteParaTeste = null; }
                            break;
                        case 4:
                            L($"foco_no_ranking frente=\"{w.RankingMover?.Title}\" mover={StreakController.Instance.CanBeMoved} botao={Tg("MoverToggleButton").IsChecked} ranking_aberto={(w.RankingMover?.IsVisible == true)}");
                            // par negativo: uma janela de fora da lista do app na frente desliga o Mover (o vigia esta vivo)
                            outra = new Window { Title = "janela de fora 3h10a", Width = 200, Height = 80, Left = 0, Top = 0, ShowInTaskbar = false, Topmost = true };
                            outra.ShowActivated = false; outra.Show();
                            var ho = new WindowInteropHelper(outra).Handle;
                            WindowsServices.FrenteParaTeste = () => ho.ToInt32();
                            try { WindowsServices.Instance.HandleWindowEvent(0, 3, ho.ToInt32(), 0, 0, 0, 0); } finally { WindowsServices.FrenteParaTeste = null; }
                            break;
                        case 5:
                            L($"foco_em_outra frente=\"{outra.Title}\" mover={StreakController.Instance.CanBeMoved} botao={Tg("MoverToggleButton").IsChecked} ranking_aberto={(w.RankingMover?.IsVisible == true)}");
                            outra.Close();
                            break;
                        case 6: // item 4: o WM_MOVING de verdade em cada overlay
                            {   // e o lugar salvo do ranking: metade fora fica; com a largura de agora menor que 40 visiveis, volta ate 40
                                var tl = PosicaoSalva.Telas()[0]; var cart = new Rect(w.Left, w.Top, w.Width, w.Height);
                                sd.StreakRankingPos = $"{(int)tl.Right - 50},{(int)tl.Bottom - 60},400,400";
                                var r1 = w.LugarRanking(400, 400, cart);
                                sd.StreakRankingPos = $"{(int)tl.Left - 300},100,400,400";
                                var r2 = w.LugarRanking(330, 400, cart);
                                sd.StreakRankingPos = "";
                                L($"ranking_salvo tela={N(tl.X)},{N(tl.Y)},{N(tl.Width)},{N(tl.Height)} meio_fora={N(r1.X)},{N(r1.Y)} esq_estreito={N(r2.X)},{N(r2.Y)}");
                            }
                            var prim = System.Windows.Forms.Screen.PrimaryScreen.Bounds;
                            Tg("MoverToggleButton").IsChecked = true; // pra ter a janela do ranking
                            var janelas = new List<(string, Window)> { ("streak", w), ("ranking", w.RankingMover), ("fila", fw),
                                ("mapa", MapOverlayController.Overlay), ("ganchos", KillerOverlayController.Overlay), ("x1", DueloController.Overlay) };
                            foreach (var (nome, j) in janelas)
                            {
                                try
                                {
                                    if (j == null) { L($"mov janela={nome} NULA"); continue; }
                                    if (!j.IsVisible) { j.Show(); mostrei.Add(j); }
                                    var h = new WindowInteropHelper(j).Handle;
                                    GetWindowRect(h, out var wr);
                                    int W = wr.Right - wr.Left, H = wr.Bottom - wr.Top;
                                    foreach (var (caso, x, y) in new[] { ("borda", prim.Left, prim.Top), ("fora_esq", prim.Left - W - 500, prim.Top + 50), ("fora_dir_baixo", prim.Right + 500, prim.Bottom + 500) })
                                    {
                                        var r = new ArrastoLimitado.RECT { Left = x, Top = y, Right = x + W, Bottom = y + H };
                                        var p = Marshal.AllocHGlobal(Marshal.SizeOf<ArrastoLimitado.RECT>());
                                        Marshal.StructureToPtr(r, p, false);
                                        SendMessage(h, ArrastoLimitado.WM_MOVING, IntPtr.Zero, p);
                                        var n = Marshal.PtrToStructure<ArrastoLimitado.RECT>(p);
                                        Marshal.FreeHGlobal(p);
                                        L($"mov janela={nome} caso={caso} W={W} H={H} tela={prim.Left},{prim.Top},{prim.Width},{prim.Height} k={N(SystemParameters.PrimaryScreenWidth / prim.Width)} de={x},{y} para={n.Left},{n.Top}");
                                    }
                                }
                                catch (Exception ex) { L($"mov janela={nome} ERRO_JANELA {ex.GetType().Name} {ex.Message}"); }
                            }
                            break;
                        case 7:
                            foreach (var j in mostrei) j.Hide();
                            Tg("MoverToggleButton").IsChecked = false;
                            fc.Fila.Limpar(); fc.Avisar();
                            L("FIM"); t.Stop(); Application.Current.Shutdown();
                            break;
                    }
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }

        private static void SalvarJanela(Window j, string arquivo)
        {
            if (!(j.Content is FrameworkElement raiz) || raiz.ActualWidth < 1) return;
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }
    }
}
