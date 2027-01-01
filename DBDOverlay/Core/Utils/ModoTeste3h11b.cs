using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Configuration;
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
    // Testes da 3h-11 etapa 2 (itens 3 e 8).
    // --teste-3h11b <retratos> <saida>: sem gravar, monta o cartao dos 4 layouts em cada caso de texto/tamanho do BEST (posto
    //   na configuracao so na memoria, o caminho do app) e grava <saida>\<layout>\<caso>.png e <saida>\3h11b.txt com as medidas.
    // --diag-3h11b <arquivo> (app normal): escreve o estado da bandeja em <arquivo> a cada 150 ms e executa os comandos de
    //   <arquivo>.cmd (uma linha: sair | abrir | xbandeja 0/1 | best <texto>|<tamanho> | foto_streak <png> | foto_config <png>).
    // --diag-sem-balao: o aviso conta, mas o balao nao aparece. --diag-bandeja-x 0/1: o interruptor so na memoria.
    // Parte 4: comando "x" = o Click do botao X de verdade (o mesmo caminho do clique). --diag-menu-escondido: nenhuma janela
    //   aparece e nada toma o foco (sem a tela de carga, o menu so ganha o handle, overlays desligados na memoria, "Abrir"
    //   so tira o icone, e segunda instancia sai sem chamar a primeira): mede o icone na bandeja da area padrao.
    //   O --teste-3h11b grava tambem as linhas "fila" (N7: a fila inteira para em 99999, no adicionar e no editar).
    public static class ModoTeste3h11b
    {
        private static string diag; private static bool semBalao; private static int? bandejaX;
        public static bool MenuEscondido { get; private set; } // so teste (parte 4)

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h11b");
            if (i >= 0 && i + 1 < args.Length) diag = args[i + 1];
            semBalao = args.Contains("--diag-sem-balao");
            MenuEscondido = args.Contains("--diag-menu-escondido");
            int j = Array.IndexOf(args, "--diag-bandeja-x");
            if (j >= 0 && j + 1 < args.Length && int.TryParse(args[j + 1], out var v)) bandejaX = v;
        }

        private static string N(double v) => v.ToString("0.###", CultureInfo.InvariantCulture);
        private static string R(Rect r) => $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        // ---------- cartoes ----------
        public static readonly (string id, string texto, int tam)[] Casos =
        {
            ("padrao", "", 100), ("best100", "BEST", 100), ("vazio", "   ", 100), ("longo", "MEU RECORDE!", 100),
            ("excesso", "ABCDEFGHIJKLMNOP", 100), ("t50", "BEST", 50), ("t200", "BEST", 200), ("longo200", "MEU RECORDE!", 200),
            ("acento200", "RECORDÃO É", 200), ("t150", "Melhor", 150),
            // 3h-11 etapa 2 parte 3 (N1): emoji (2 unidades UTF-16 cada), limite em letras, letra que nenhuma fonte desenha
            ("emoji", string.Concat(Enumerable.Repeat("\U0001F525", 6)), 100), ("emoji13", string.Concat(Enumerable.Repeat("\U0001F525", 13)), 100),
            ("semdesenho", "\u0378\uD83DA\u0379B", 100), ("misto", "MAX\U0001F525", 100),
        };

        // 3h-11 etapa 2 parte 3 (N1): glifos que o WPF desenhou nos TextBlock de d; o quadrado vazio e o glifo 0 (.notdef)
        public static void Glifos(DependencyObject d, ref int notdef, ref int glifos)
        {
            if (d is Visual v) Contar(VisualTreeHelper.GetDrawing(v), ref notdef, ref glifos);
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) Glifos(VisualTreeHelper.GetChild(d, k), ref notdef, ref glifos);
        }
        private static void Contar(Drawing dr, ref int notdef, ref int glifos)
        {
            if (dr is GlyphRunDrawing g && g.GlyphRun != null) { foreach (var i in g.GlyphRun.GlyphIndices) { glifos++; if (i == 0) notdef++; } }
            else if (dr is DrawingGroup grp) foreach (var c in grp.Children) Contar(c, ref notdef, ref glifos);
        }
        private static string Controle(string id, FrameworkElement el)
        {
            el.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); el.Arrange(new Rect(el.DesiredSize)); el.UpdateLayout();
            int nd = 0, gl = 0; Glifos(el, ref nd, ref gl);
            return $"controle id={id} notdef={nd} glifos={gl}\n";
        }

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h11b");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pasta = args[i + 2];
            Directory.CreateDirectory(pasta);
            var o = new StringBuilder();
            try { Cartoes(args[i + 1], pasta, o); Fila(o); o.Append("FIM\n"); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(pasta, "3h11b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static Rect Em(FrameworkElement e, Visual raiz) => e.TransformToAncestor(raiz).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));

        // a tinta de cada letra da etiqueta (geometria do texto), no espaco da raiz
        private static Rect Tinta(DependencyObject d, Visual raiz)
        {
            var r = Rect.Empty;
            if (d is TextBlock tb && tb.Visibility == Visibility.Visible && !string.IsNullOrEmpty(tb.Text))
            {
                var ft = new FormattedText(tb.Text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                    new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.White, 1.0);
                var b = ft.BuildGeometry(new Point(0, 0)).Bounds;
                if (!b.IsEmpty) r.Union(tb.TransformToAncestor(raiz).TransformBounds(b));
            }
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) { var c = Tinta(VisualTreeHelper.GetChild(d, k), raiz); if (!c.IsEmpty) r.Union(c); }
            return r;
        }

        private static string Letras(DependencyObject d)
        {
            var s = d is TextBlock tb ? tb.Text : "";
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) s += Letras(VisualTreeHelper.GetChild(d, k));
            return s;
        }

        private static double PrimeiraFonte(DependencyObject d)
        {
            if (d is TextBlock tb) return tb.FontSize;
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) { var f = PrimeiraFonte(VisualTreeHelper.GetChild(d, k)); if (f > 0) return f; }
            return 0;
        }

        private static void Cartoes(string retratos, string pasta, StringBuilder o)
        {
            Settings.Default.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            Settings.Default.NomeDoStreak = "4K";
            var k = Killers.PorSlug("the-nurse");
            var arq = Killers.ProcurarRetrato(retratos, k);
            var img = arq == null ? null : StreakOverlayWindow.Carregar(arq);
            foreach (var lay in new[] { EstiloOverlay.Classico, EstiloOverlay.Lateral, EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
            {
                Directory.CreateDirectory(Path.Combine(pasta, lay));
                foreach (var (id, texto, tam) in Casos)
                {
                    Settings.Default.StreakTextoBest = texto; Settings.Default.StreakBestTamanho = tam; // so memoria (sem Save)
                    var c = StreakOverlayWindow.CriarCartao(lay, new StreakLogica(12, 345), k, arq, img, true, true, 345, null, 1, 1, 1, "");
                    if (c is CartaoCompacto cc0) cc0.MostrarNoTempo(2.5);
                    var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, 1, 1, 1);
                    var nat = StreakOverlayWindow.TamanhoNatural(c);
                    var vb = new Viewbox { Stretch = Stretch.Uniform, Width = jan.Width, Height = jan.Height, VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left, Child = c };
                    var tela = new Grid { Width = jan.Width, Height = jan.Height, Background = new SolidColorBrush(Color.FromRgb(0x22, 0x23, 0x28)) };
                    tela.Children.Add(vb);
                    tela.Measure(new Size(jan.Width, jan.Height)); tela.Arrange(new Rect(0, 0, jan.Width, jan.Height)); tela.UpdateLayout();
                    var rtb = new RenderTargetBitmap((int)Math.Ceiling(jan.Width), (int)Math.Ceiling(jan.Height), 96, 96, PixelFormats.Pbgra32);
                    rtb.Render(tela);
                    var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
                    using (var f = File.Create(Path.Combine(pasta, lay, id + ".png"))) enc.Save(f);
                    var s = $"caso layout={lay} id={id} janela={N(jan.Width)},{N(jan.Height)} natural={N(nat.Width)},{N(nat.Height)}";
                    if (c is CartaoCompacto cc)
                    {
                        var etq = Em(cc.EtiquetaPB, tela); var tinta = Tinta(cc.EtiquetaPB.Child, tela);
                        var valor = Em(cc.RecordeNumero, tela);
                        var nome = cc.NomeTexto; var nomeX = Em(nome, tela).X + CartaoCompacto.TintaEsquerda(nome) * (Em(nome, tela).Width / Math.Max(1e-9, nome.ActualWidth));
                        s += $" rotulo=\"{cc.LinhaPB.Tag}\" visivel=\"{Letras(cc.EtiquetaPB.Child)}\" fonte={N(PrimeiraFonte(cc.EtiquetaPB.Child))} valor_fonte={N(cc.RecordeNumero.FontSize)} nome_fonte={N(nome.FontSize)}" +
                             $" etq={R(etq)} tinta={R(tinta)} valor={R(valor)} nome_x={N(nomeX)} linha={N(cc.LinhaPB.ActualHeight)} titulo={R(Em(cc.Titulo, tela))}";
                        int nd = 0, gl = 0; Glifos(cc.EtiquetaPB, ref nd, ref gl); s += $" notdef={nd} glifos={gl}";
                        s += " " + Caixa(cc.EtiquetaPB, cc.LinhaPB); // 3h-11 etapa 2 parte 5 (por ultimo: mede o texto de novo)
                    }
                    o.Append(s).Append('\n');
                    vb.Child = null;
                }
            }
            Settings.Default.StreakTextoBest = ""; Settings.Default.StreakBestTamanho = 100;
            // par negativo do contador: o emoji partido por unidade UTF-16 (o Espacado de antes), uma TextBlock por unidade
            var partido = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var ch in "\U0001F525\U0001F525") partido.Children.Add(new TextBlock { Text = ch.ToString(), FontFamily = CartaoCompacto.Oswald, FontWeight = FontWeights.Bold, FontSize = 16.4 });
            o.Append(Controle("partido", partido));
            o.Append(Controle("inteiro_sem_reserva", new TextBlock { Text = "\U0001F525\U0001F525", FontFamily = CartaoCompacto.Poppins, FontWeight = FontWeights.SemiBold, FontSize = 16.4 }));
            // 3h-11 etapa 2 parte 5: pares negativos da caixa. "espremido" = linha presa em LinhaAltura com a letra a 200%
            // (a linha que nao cresce); "folga11" = folga de 11 dos lados com texto mais largo que o minimo
            o.Append("controle_caixa id=espremido ").Append(CaixaControle("BEST", CartaoCompacto.EtqPx * 2, CartaoCompacto.EtqPadH)).Append('\n');
            o.Append("controle_caixa id=folga11 ").Append(CaixaControle("MEU RECORDE!", CartaoCompacto.EtqPx, CartaoCompacto.EtqPadH + 1)).Append('\n');
            // 3h-11 etapa 2 parte 5: o que a funcao do texto devolve (a aba Streak mostra isso na caixa de texto); "meu" e o par
            foreach (var (id, t) in new[] { ("vazio", ""), ("espacos", "   "), ("controle", "\u0001\u0002"), ("semdesenho", "\u0378"), ("meu", "MEU") })
                o.Append($"textobest id={id} saida=\"{PartesCartao.TextoBest(t)}\"\n");
        }

        // a caixa do BEST no espaco dela (sem a escala da janela): tamanho posto, tamanho natural do texto, altura da linha
        // e quantos elementos da linha o WPF cortou (layout clip). Mede o texto de novo: chamar por ultimo
        private static string Caixa(Border etq, FrameworkElement linha)
        {
            int cortes = Cortes(linha);
            var txt = (FrameworkElement)etq.Child;
            txt.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return $"etq_local={N(etq.ActualWidth)},{N(etq.ActualHeight)} txt_nat={N(txt.DesiredSize.Width)},{N(txt.DesiredSize.Height)} linha_local={N(linha.ActualHeight)} cortes={cortes}";
        }
        private static int Cortes(DependencyObject d)
        {
            int n = d is FrameworkElement fe && System.Windows.Controls.Primitives.LayoutInformation.GetLayoutClip(fe) != null ? 1 : 0;
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) n += Cortes(VisualTreeHelper.GetChild(d, k));
            return n;
        }
        private static string CaixaControle(string texto, double px, double padH)
        {
            var tb = new TextBlock { Text = texto, FontSize = px, FontFamily = CartaoCompacto.Poppins, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            var etq = new Border { Padding = new Thickness(padH, CartaoCompacto.EtqPadV, padH, CartaoCompacto.EtqPadV), Child = tb, MinWidth = CartaoCompacto.EtqMinW };
            var g = new Grid(); g.Children.Add(etq);
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Height = CartaoCompacto.LinhaAltura }; sp.Children.Add(g);
            sp.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); sp.Arrange(new Rect(sp.DesiredSize)); sp.UpdateLayout();
            return Caixa(etq, sp);
        }

        // ---------- N7: a fila inteira (o "N na fila") para em 99999, no adicionar e no editar ----------
        private static string F(string id, bool r, FilaPedidos f, string aviso = null) =>
            $"fila id={id} ok={(r ? 1 : 0)} nafila={f.NaFila} itens={f.Escrever()}" + (aviso == null ? "" : $" aviso=\"{aviso}\"") + "\n";
        private static void Fila(StringBuilder o)
        {
            var f = new FilaPedidos();
            o.Append(F("a_limite", f.Adicionar("the-nurse", 99999), f));
            o.Append(F("a_passa1", f.Adicionar("the-trapper", 1), f));
            f = new FilaPedidos(); f.Adicionar("the-nurse", 99999);
            o.Append(F("a_nova", f.Adicionar("the-trapper", 9), f)); // o caso da testadora (chegou a 100008)
            f = new FilaPedidos(); f.Adicionar("the-nurse", 50000);
            o.Append(F("a_exato", f.Adicionar("the-trapper", 49999), f));
            o.Append(F("a_exato_mais1", f.Adicionar("the-hag", 1), f));
            f = new FilaPedidos(); f.Adicionar("the-nurse", 99999); f.Definir("the-nurse", "99999", "10");
            o.Append(F("a_feitos", f.Adicionar("the-trapper", 10), f));
            o.Append(F("a_feitos_mais1", f.Adicionar("the-hag", 1), f));
            f = new FilaPedidos(); f.Adicionar("the-nurse", 99999); f.Definir("the-nurse", "99999", "99999");
            o.Append(F("a_concluido", f.Adicionar("the-trapper", 99999), f));
            f = new FilaPedidos(); f.Adicionar("the-nurse", 50000); f.Adicionar("the-trapper", 49999);
            var a = f.Definir("the-trapper", "50000", "0"); o.Append(F("d_passa", a == null, f, a));
            a = f.Definir("the-trapper", "50000", "1"); o.Append(F("d_exato", a == null, f, a));
            a = f.Definir("the-nurse", "50001", "0"); o.Append(F("d_outro", a == null, f, a));
            a = f.Definir("the-nurse", "10", "0"); o.Append(F("d_baixa", a == null, f, a));
        }

        // ---------- app normal: bandeja, fotos das abas ----------
        private static void Salvar(FrameworkElement el, string arquivo)
        {
            int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Color.FromRgb(0x16, 0x17, 0x1B)), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
            }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            Directory.CreateDirectory(Path.GetDirectoryName(arquivo));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        private static T Achar<T>(DependencyObject d, string nome) where T : FrameworkElement
        {
            if (d is T t && t.Name == nome) return t;
            for (int k = 0; k < VisualTreeHelper.GetChildrenCount(d); k++) { var r = Achar<T>(VisualTreeHelper.GetChild(d, k), nome); if (r != null) return r; }
            return null;
        }

        private static FrameworkElement Cartao(FrameworkElement e)
        {
            DependencyObject d = e;
            while (d != null) { d = VisualTreeHelper.GetParent(d); if (d is Border b && b.Style != null && b.Style == (Style)b.TryFindResource("CfgCartaoStyle")) return b; }
            return null;
        }

        public static void Rodar()
        {
            if (bandejaX.HasValue) Settings.Default.XParaBandeja = bandejaX.Value != 0; // so memoria
            Bandeja.SemBalao = semBalao;
            if (diag == null) return;
            var cmdArq = diag + ".cmd";
            var mw = Application.Current.MainWindow as MainWindow;
            string configArq = "?";
            try { configArq = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath; } catch (Exception) { }
            string fotoPendente = null; string fotoAba = null; int espera = 0; string ultimo = "";
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(150) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (fotoPendente != null)
                    {
                        if (++espera < 10) return; // a aba carrega e as bolinhas dos interruptores param (1,5 s)
                        FrameworkElement alvo = fotoAba == "streak" ? Cartao(Achar<TextBox>(mw, "BestTextBox")) : fotoAba == "atalhos" ? Achar<FrameworkElement>(mw, "VariacaoProximaPainel")?.Parent as FrameworkElement
                            : Achar<FrameworkElement>(mw, "XBandejaButton")?.Parent as FrameworkElement;
                        if (fotoAba == "config" && alvo != null) alvo = alvo.Parent as FrameworkElement ?? alvo;
                        if (alvo != null) Salvar(alvo, fotoPendente);
                        File.AppendAllText(diag + ".log", $"foto {fotoAba} {(alvo != null ? "ok" : "SEM ALVO")} {fotoPendente}\n");
                        fotoPendente = null;
                    }
                    else if (File.Exists(cmdArq))
                    {
                        var linha = File.ReadAllText(cmdArq).Trim(); File.Delete(cmdArq);
                        var p = linha.Split(new[] { ' ' }, 2); var arg = p.Length > 1 ? p[1] : "";
                        File.AppendAllText(diag + ".log", "cmd " + linha + "\n");
                        switch (p[0])
                        {
                            case "sair": Bandeja.ItemSair?.PerformClick(); break;
                            case "x": mw.Exit.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); break;
                            case "abrir": Bandeja.ItemAbrir?.PerformClick(); break;
                            case "xbandeja": SettingsTabView.DefinirXBandeja(arg == "1"); break;
                            case "best": { var q = arg.Split('|'); StreakTabView.DefinirTextoBest(q[0]); if (q.Length > 1) StreakTabView.DefinirTamanhoBest(int.Parse(q[1])); break; }
                            case "foto_streak": mw.MostrarAbaStreak(); fotoAba = "streak"; fotoPendente = arg; espera = 0; break;
                            case "foto_config": mw.SettingsTab.IsChecked = true; fotoAba = "config"; fotoPendente = arg; espera = 0; break;
                            case "foto_atalhos": mw.SettingsTab.IsChecked = true; fotoAba = "atalhos"; fotoPendente = arg; espera = 0; break; // 3h-11 etapa 4 (N3)
                            case "var_conflito": // 3h-11 etapa 4 (N3): a variacao com a mesma tecla do "ler o mapa" tem de dar conflito; desfeito, some
                                {
                                    var sd = Settings.Default; uint m0 = sd.NextMapModifier, k0 = sd.NextMapKey;
                                    sd.NextMapModifier = sd.ReadModifier; sd.NextMapKey = sd.ReadKey; DBDOverlay.Core.Hotkeys.ConflitoAtalhos.Conferir();
                                    var com = DBDOverlay.Core.Hotkeys.ConflitoAtalhos.Texto;
                                    sd.NextMapModifier = m0; sd.NextMapKey = k0; DBDOverlay.Core.Hotkeys.ConflitoAtalhos.Conferir();
                                    var sem = DBDOverlay.Core.Hotkeys.ConflitoAtalhos.Texto;
                                    File.AppendAllText(diag + ".log", $"var_conflito com={(com.Contains("próxima variação do mapa") ? 1 : 0)} sem={(sem.Contains("próxima variação do mapa") ? 1 : 0)} texto=\"{com.Replace('\n', '|')}\"\n");
                                    break;
                                }
                        }
                    }
                    var (h, id) = Bandeja.Identificador();
                    var tg = Achar<System.Windows.Controls.Primitives.ToggleButton>(mw, "XBandejaButton");
                    // 3h-11 etapa 4 (N3): as linhas da variacao do mapa na Configuracoes, e se mostram o que esta na configuracao
                    string Var(string painel, string combo, string caixa, uint mod, uint tecla)
                    {
                        var pn = Achar<FrameworkElement>(mw, painel); var cb = Achar<ComboBox>(mw, combo); var tx = Achar<TextBox>(mw, caixa);
                        if (pn == null || cb == null || tx == null) return "?";
                        bool igual = (string)cb.SelectedItem == (mod == 0 ? "-Nenhum-" : mod == 1 ? "Alt" : mod == 2 ? "Ctrl" : mod == 4 ? "Shift" : "?")
                                     && tx.Text == DBDOverlay.Core.Hotkeys.KeyboardHook.Instance.GetCharFromKey((System.Windows.Forms.Keys)tecla).ToString().ToUpper();
                        return $"{(pn.IsVisible ? 1 : 0)}{(igual ? 1 : 0)}";
                    }
                    var sdv = Settings.Default;
                    var varEst = $"var_prox={Var("VariacaoProximaPainel", "NextModifierComboBox", "NextKeyTextBox", sdv.NextMapModifier, sdv.NextMapKey)} " +
                                 $"var_ant={Var("VariacaoAnteriorPainel", "PreviousModifierComboBox", "PreviousKeyTextBox", sdv.PreviousMapModifier, sdv.PreviousMapKey)} ";
                    var est = $"icone={(Bandeja.Visivel ? 1 : 0)} hwnd={h.ToInt64()} id={id} menu={(Bandeja.ItemAbrir?.Text ?? "-")}|{(Bandeja.ItemSair?.Text ?? "-")} " +
                              $"avisos={Bandeja.AvisosMostrados} principal={(mw.IsVisible ? 1 : 0)} xbandeja={(Settings.Default.XParaBandeja ? 1 : 0)} " +
                              $"aviso_visto={(Settings.Default.AvisoBandejaVisto ? 1 : 0)} toggle={(tg == null ? "?" : tg.IsChecked == true ? "1" : "0")} " +
                              varEst + $"best=\"{Settings.Default.StreakTextoBest}\" best_tam={Settings.Default.StreakBestTamanho} pid={System.Diagnostics.Process.GetCurrentProcess().Id}\nconfig={configArq}\n";
                    if (est != ultimo) { File.WriteAllText(diag + ".tmp", est, new UTF8Encoding(false)); File.Copy(diag + ".tmp", diag, true); ultimo = est; }
                }
                catch (Exception ex) { try { File.AppendAllText(diag + ".log", "ERRO " + ex.GetType().Name + " " + ex.Message + "\n"); } catch (Exception) { } }
            };
            t.Start();
        }
    }
}
