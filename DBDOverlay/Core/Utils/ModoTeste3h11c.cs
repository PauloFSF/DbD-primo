using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Teste da 3h-11 etapa 3 (survivors): --diag-3h11c <log> <frente> <fase>  (app normal, com --diag-primeiro-plano <frente>
    // e --diag-pasta-obs <pasta>). fase "tudo" = a rodada inteira; fase "reaberta" = o mesmo exe aberto de novo, so le a
    // configuracao que a 1a rodada gravou (survivor escolhido) e o cartao. Escreve o pid do app em <frente> (nada rouba o foco).
    // Registra: a lista dos survivors, a alternancia Killers/Survivors nas duas grades, a busca, o clique (so a foto troca nos
    // 4 layouts; nome, contador e BEST do killer), "Sem survivor", "Sem killer" com foto de survivor, a escolha de killer
    // apagando o survivor, a fila com survivor (pilula, lista, Escrever/Ler), o atalho da fila nos 4 degraus, o PNG do OBS,
    // e as fotos pro visual. Cada regra com o seu par negativo (o conferir_3h11c le).
    public static class ModoTeste3h11c
    {
        private static string diag, frente, fase;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h11c");
            if (i < 0 || i + 3 >= args.Length) return;
            diag = args[i + 1]; frente = args[i + 2]; fase = args[i + 3];
        }

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_HOTKEY = 0x0312;

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);

        private static IEnumerable<T> Todos<T>(DependencyObject raiz) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (c is T t) yield return t;
                foreach (var x in Todos<T>(c)) yield return x;
            }
        }

        private static void Salvar(Window j, string arquivo)
        {
            var raiz = (FrameworkElement)j.Content;
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        private static byte[] Px(FrameworkElement el)
        {
            int w = Math.Max(1, (int)Math.Ceiling(el.ActualWidth)), h = Math.Max(1, (int)Math.Ceiling(el.ActualHeight));
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
                dc.DrawRectangle(new VisualBrush(el) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top }, null, new Rect(0, 0, w, h));
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            var px = new byte[w * h * 4]; rtb.CopyPixels(px, w * 4, 0);
            return px;
        }

        // 3h-11 etapa 4 parte 3: os pixels diferentes so dentro de um retangulo do quadro 1920 de largura (a area da foto no PNG do OBS)
        private static int DiferentesEm(byte[] a, byte[] b, Int32Rect r, int larg = 1920)
        {
            if (a == null || b == null || a.Length != b.Length || r.Width <= 0 || r.Height <= 0) return -1;
            int alt = a.Length / 4 / larg, n = 0;
            for (int y = Math.Max(0, r.Y); y < Math.Min(alt, r.Y + r.Height); y++)
                for (int x = Math.Max(0, r.X); x < Math.Min(larg, r.X + r.Width); x++)
                {
                    int i = (y * larg + x) * 4;
                    if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 30) n++;
                }
            return n;
        }
        private static Int32Rect Uniao(Int32Rect a, Int32Rect b)
        {
            if (a.Width <= 0 || a.Height <= 0) return b; if (b.Width <= 0 || b.Height <= 0) return a;
            int x0 = Math.Min(a.X, b.X), y0 = Math.Min(a.Y, b.Y), x1 = Math.Max(a.X + a.Width, b.X + b.Width), y1 = Math.Max(a.Y + a.Height, b.Y + b.Height);
            return new Int32Rect(x0, y0, x1 - x0, y1 - y0);
        }
        private static System.Collections.Generic.IEnumerable<TextBlock> TextosDe(DependencyObject raiz)
        {
            if (raiz == null) yield break;
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(raiz); i++)
            {
                var f = VisualTreeHelper.GetChild(raiz, i);
                if (f is TextBlock tb) yield return tb;
                foreach (var x in TextosDe(f)) yield return x;
            }
        }
        // o Diferentes (soma RGB > 30) serve pra "mudou muito", nunca pra "ficou igual"; o exato conta 1 unidade em qualquer canal
        private static int DiferentesExato(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return -1;
            int n = 0;
            for (int i = 0; i < a.Length; i += 4)
                if (a[i] != b[i] || a[i + 1] != b[i + 1] || a[i + 2] != b[i + 2] || a[i + 3] != b[i + 3]) n++;
            return n;
        }
        private static string ParExato(byte[] a)
        {
            if (a == null || a.Length < 8) return "par_ex=-1 par_lim=-1";
            var c = (byte[])a.Clone(); c[4] = (byte)(c[4] ^ 1); // 1 unidade so no azul do 2o pixel (BGRA)
            return $"par_ex={DiferentesExato(a, c)} par_lim={Diferentes(a, c)} par_igual={DiferentesExato(a, (byte[])a.Clone())}";
        }
        private static int Diferentes(byte[] a, byte[] b)
        {
            if (a == null || b == null || a.Length != b.Length) return -1;
            int n = 0;
            for (int i = 0; i < a.Length; i += 4)
                if (Math.Abs(a[i] - b[i]) + Math.Abs(a[i + 1] - b[i + 1]) + Math.Abs(a[i + 2] - b[i + 2]) > 30) n++;
            return n;
        }

        // Os pixels de uma imagem (pra dizer de QUEM e a foto: igual pixel a pixel ao PNG carregado do arquivo)
        private static byte[] Bytes(BitmapSource b)
        {
            if (b == null) return null;
            var c = new FormatConvertedBitmap(b, PixelFormats.Pbgra32, null, 0);
            var px = new byte[c.PixelWidth * 4 * c.PixelHeight]; c.CopyPixels(px, c.PixelWidth * 4, 0);
            return px;
        }
        private static int Igual(ImageSource a, string arquivo)
        {
            var b = arquivo == null ? null : StreakOverlayWindow.Carregar(arquivo);
            if (!(a is BitmapSource x) || b == null || x.PixelWidth != b.PixelWidth || x.PixelHeight != b.PixelHeight) return 0;
            return Bytes(x).SequenceEqual(Bytes(b)) ? 1 : 0;
        }
        private static byte[] PngPixels(string arquivo)
        {
            if (!File.Exists(arquivo)) return null;
            using (var f = new MemoryStream(File.ReadAllBytes(arquivo)))
                return Bytes(BitmapDecoder.Create(f, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad).Frames[0]);
        }

        public static void Rodar()
        {
            if (diag == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diag, log.ToString(), new UTF8Encoding(false)); }
            var pastaDiag = System.IO.Path.GetDirectoryName(diag);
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
                    var c = StreakController.Instance; var fila = FilaController.Instance;
                    var S1 = Survivors.Todos[0]; var S2 = Survivors.Todos[1]; var S3 = Survivors.Todos[2];
                    string ArqS(Killer k) => Survivors.ProcurarRetrato(c.PastaRetratos, k);
                    string ArqK(string slug) => Killers.ProcurarRetrato(c.PastaRetratos, Killers.PorSlug(slug));
                    Button Fc(string slug) => aba.FilaKillers.FirstOrDefault(b => (string)b.Tag == slug);
                    Button Fs(string slug) => aba.FilaSurvivors.FirstOrDefault(b => (string)b.Tag == slug);
                    Button Sc(string slug) => aba.Cartoes.FirstOrDefault(b => (string)b.Tag == slug);
                    Button Ss(string slug) => aba.CartoesSurvivors.FirstOrDefault(b => (string)b.Tag == slug);
                    void Clicar(Button b) { b.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, b)); mw.UpdateLayout(); }
                    void Busca(string x) { aba.BuscaTextBox.Text = x; mw.UpdateLayout(); }
                    void BuscaFila(string x) { aba.FilaBuscaTextBox.Text = x; mw.UpdateLayout(); }
                    string Vis(IEnumerable<Button> l) => string.Join("|", l.Where(b => b.Visibility == Visibility.Visible).Select(b => (string)b.Tag));
                    int NVis(IEnumerable<Button> l) => l.Count(b => b.Visibility == Visibility.Visible);
                    string Fl() => string.Join(";", fila.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total));
                    string V(string x) => x == null ? "(nenhum)" : x.Length == 0 ? "(sem)" : x;
                    int Marca(Button b) => b != null && b.BorderBrush == StreakTabView.MarcaBrush ? 1 : 0;
                    string Estado() => $"killer={(sd.RetratoKiller.Length == 0 ? "(nenhum)" : sd.RetratoKiller)} survivor={(sd.RetratoSurvivor.Length == 0 ? "(nenhum)" : sd.RetratoSurvivor)} " +
                                       $"arquivo=\"{System.IO.Path.GetFileName(c.ArquivoRetrato ?? "")}\" marcado_k={V(aba.Marcado)} marcados_k={aba.CartoesMarcados} marcado_s={V(aba.MarcadoSurvivor)} " +
                                       $"marcados_s={aba.CartoesSurvivorsMarcados} em_s={(aba.GradeEmSurvivors ? 1 : 0)} texto=\"{aba.KillerEscolhidoTextBlock.Text}\" atual={c.Streak.Atual} recorde={c.Streak.Recorde} titulo=\"{aba.GradeTituloTextBlock.Text}\"";
                    // 3h-11 etapa 3 parte 4: x da esquerda de um elemento na raiz da janela (as medidas da linha da busca)
                    var raizX = (FrameworkElement)mw.Content;
                    double XDe(FrameworkElement el) => el.TransformToAncestor(raizX).Transform(new System.Windows.Point(0, 0)).X;
                    double YDeX(FrameworkElement el) => el.TransformToAncestor(raizX).Transform(new System.Windows.Point(0, 0)).Y;
                    string EstFila() => $"resumo=\"{aba.FilaResumoTextBlock.Text}\" escolhido={(aba.FilaEscolhido.Length == 0 ? "(nenhum)" : aba.FilaEscolhido)} marcados_fila={aba.FilaKillers.Concat(aba.FilaSurvivors).Count(b => Marca(b) == 1)} " +
                                        $"em_s={(aba.FilaEmSurvivors ? 1 : 0)} texto=\"{aba.FilaEscolhidoTextBlock.Text}\" fila=[{Fl()}] na_fila={fila.Fila.NaFila}";
                    var w = StreakController.Overlay;
                    // O cartao do overlay agora: estado, de quem e a foto (pixel a pixel), nome, BEST e o desenho SEM a foto
                    string Cartao(string rot, string lay, Killer survivorEsperado, string killerSlug, out byte[] semFoto)
                    {
                        sd.LayoutCartao = lay; w.TrocarArranjo(); w.PintarAgora(); w.UpdateLayout();
                        var cb = w.CartaoAtual; semFoto = null;
                        if (cb is CartaoCompacto cc0) cc0.MostrarNoTempo(2.5);
                        w.UpdateLayout();
                        var img = cb?.RetratoImagem?.Source;
                        string r = $"{rot} layout={lay} tipo={cb?.GetType().Name ?? "-"} estado={cb?.EstadoRetrato ?? w.EstadoRetrato} img_s={(survivorEsperado == null ? -1 : Igual(img, ArqS(survivorEsperado)))} " +
                                   $"img_k={(killerSlug.Length == 0 ? -1 : Igual(img, ArqK(killerSlug)))} nome=\"{cb?.NomeTexto?.Text}\" best=\"{(cb as CartaoCompacto)?.RecordeNumero?.Text}\"";
                        if (cb?.RetratoImagem != null)
                        {
                            var v = cb.RetratoImagem.Visibility; cb.RetratoImagem.Visibility = Visibility.Hidden; cb.UpdateLayout();
                            semFoto = Px(cb); cb.RetratoImagem.Visibility = v; cb.UpdateLayout();
                        }
                        return r;
                    }
                    var layouts = new[] { EstiloOverlay.Classico, EstiloOverlay.Lateral, EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR };
                    void Atalho(HotKeyType id, string n)
                    {
                        uint mod = (uint)sd[n + "Modificador"], tec = (uint)sd[n + "Tecla"];
                        PostMessage(KeyboardHook.Instance.JanelaDosAtalhos, WM_HOTKEY, (IntPtr)(int)id, (IntPtr)(int)((tec << 16) | mod));
                    }

                    if (fase == "reaberta")
                    {
                        if (++passo == 0)
                        {
                            sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao();
                            sd.StreakOverlayAberto = true; w.Show(); mw.MostrarAbaStreak(); mw.UpdateLayout();
                            L($"inicio pid={Process.GetCurrentProcess().Id} fase=reaberta");
                            L($"r_config {Estado()} paineis={(aba.GradePanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.GradeSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)}");
                            L(Cartao("r_cartao", EstiloOverlay.CompactoBR, c.Survivor, sd.RetratoKiller, out _) + $" s2={S2.Slug}");
                            L("FIM"); t.Stop(); Application.Current.Shutdown();
                        }
                        return;
                    }

                    switch (++passo)
                    {
                        case 0: // preparo: como a pessoa ve de primeira (config nova do exe copiado)
                            {
                                L($"inicio pid={Process.GetCurrentProcess().Id} fase={fase} nome_segue_survivor={(StreakController.NomeSegueSurvivor ? 1 : 0)} sem_gravar={(StreakController.SemGravar ? 1 : 0)}");
                                L($"g_primeira {Estado()} fila_em_s={(aba.FilaEmSurvivors ? 1 : 0)} config_survivor=\"{sd.RetratoSurvivor}\" paineis={(aba.GradePanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.GradeSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)}");
                                // S1: a lista
                                var slugsK = new HashSet<string>(Killers.Todos.Select(k => k.Slug));
                                int abrem = Survivors.Todos.Count(k => { var a = ArqS(k); return a != null && StreakOverlayWindow.Carregar(a) != null; });
                                L($"s_lista n={Survivors.Todos.Count} distintos={Survivors.Todos.Select(k => k.Slug).Distinct().Count()} colisao_killer={Survivors.Todos.Count(k => slugsK.Contains(k.Slug))} " +
                                  $"com_the={Survivors.Todos.Count(k => k.Slug.StartsWith("the-"))} abrem={abrem} eh_survivor={Survivors.Todos.Count(Survivors.Eh)} killer_eh_survivor={Killers.Todos.Count(Survivors.Eh)} " +
                                  $"pessoa_k={(Survivors.PersonagemPorSlug("the-nurse") == Killers.PorSlug("the-nurse") ? 1 : 0)} pessoa_s={(Survivors.PersonagemPorSlug(S1.Slug) == S1 ? 1 : 0)} pessoa_x={(Survivors.PersonagemPorSlug("xyz") == null ? 1 : 0)} s1={S1.Slug} s1_nome=\"{S1.NomeEn}\"");
                                sd.OcultarNaMinhaTela = false; sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao();
                                Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
                                fila.Fila.Limpar(); fila.Avisar();
                                c.EscolherKiller("the-huntress"); c.Definir("6", "7");
                                sd.StreakOverlayAberto = true; w.Show(); sd.FilaBarraAberta = true; FilaController.Overlay.Show();
                                Busca(""); BuscaFila(""); aba.EscolherNaFila("");
                                mw.MostrarAbaStreak(); mw.UpdateLayout();
                                // alternancia na grade do cartao
                                Clicar(aba.GradeModoSurvivors);
                                L($"a_grade_s paineis={(aba.GradePanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.GradeSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)} n_s={aba.CartoesSurvivors.Count} vis_s={aba.CartoesSurvivorsVisiveis} n_k={aba.Cartoes.Count} " +
                                  $"dica=\"{aba.BuscaDicaTextBlock.Text}\" botao_s={Marca(aba.GradeModoSurvivors)} botao_k={Marca(aba.GradeModoKillers)} sem_survivor=\"{(string)aba.CartoesSurvivors[0].Tag}\" {Estado()}");
                                Busca(S1.NomeEn.Split(' ')[0].ToLowerInvariant());
                                L($"b_grade_s visiveis={Vis(aba.CartoesSurvivors)} vazia={(aba.BuscaVaziaTextBlock.Visibility == Visibility.Visible ? 1 : 0)} {Estado()}");
                                Busca("zzzq"); L($"b_grade_s_nada n={NVis(aba.CartoesSurvivors)} vazia={(aba.BuscaVaziaTextBlock.Visibility == Visibility.Visible ? 1 : 0)} texto_vazia=\"{aba.BuscaVaziaTextBlock.Text}\"");
                                Busca(""); L($"b_grade_s_vazia n={NVis(aba.CartoesSurvivors)} vazia={(aba.BuscaVaziaTextBlock.Visibility == Visibility.Visible ? 1 : 0)}");
                                Clicar(aba.GradeModoKillers);
                                L($"a_grade_k paineis={(aba.GradePanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.GradeSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)} dica=\"{aba.BuscaDicaTextBlock.Text}\" botao_s={Marca(aba.GradeModoSurvivors)} botao_k={Marca(aba.GradeModoKillers)} {Estado()}");
                                Busca(S1.NomeEn.Split(' ')[0].ToLowerInvariant());
                                L($"b_grade_k n_k={NVis(aba.Cartoes)} vazia={(aba.BuscaVaziaTextBlock.Visibility == Visibility.Visible ? 1 : 0)} texto_vazia=\"{aba.BuscaVaziaTextBlock.Text}\" {Estado()}");
                                Busca("");
                                // alternancia na grade da fila
                                Clicar(aba.FilaModoSurvivors);
                                L($"a_fila_s paineis={(aba.FilaKillersPanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.FilaSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)} n_s={aba.FilaSurvivors.Count} vis_s={NVis(aba.FilaSurvivors)} n_k={aba.FilaKillers.Count} " +
                                  $"dica=\"{aba.FilaBuscaDicaTextBlock.Text}\" botao_s={Marca(aba.FilaModoSurvivors)} botao_k={Marca(aba.FilaModoKillers)} {EstFila()}");
                                BuscaFila(S1.NomeEn.Split(' ')[0].ToLowerInvariant());
                                L($"b_fila_s visiveis={Vis(aba.FilaSurvivors)} {EstFila()}");
                                BuscaFila(""); aba.EscolherNaFila("");
                                Clicar(aba.FilaModoKillers);
                                L($"a_fila_k paineis={(aba.FilaKillersPanel.Visibility == Visibility.Visible ? 1 : 0)}{(aba.FilaSurvivorsPanel.Visibility == Visibility.Visible ? 1 : 0)} dica=\"{aba.FilaBuscaDicaTextBlock.Text}\" botao_s={Marca(aba.FilaModoSurvivors)} botao_k={Marca(aba.FilaModoKillers)} {EstFila()}");
                                BuscaFila(S1.NomeEn.Split(' ')[0].ToLowerInvariant()); // par: o lado escondido nao conta pra "sobrou um"
                                L($"b_fila_k n_k={NVis(aba.FilaKillers)} {EstFila()}");
                                BuscaFila("");
                                Clicar(aba.GradeModoSurvivors); aba.GradeScroll.ScrollToTop(); mw.UpdateLayout();
                                // a foto da grade: rola a aba ate os botoes Killers|Survivors e a grade inteira (a foto da c1 saiu no topo da aba)
                                aba.GradeScroll.BringIntoView(new Rect(0, -72, 10, aba.GradeScroll.ActualHeight + 80)); mw.UpdateLayout(); // 3h-11 etapa 4: + a linha do Escolhido
                                break;
                            }
                        case 1:
                            {
                                {
                                    var raizG = (FrameworkElement)mw.Content;
                                    double YDe(FrameworkElement el) => el.TransformToAncestor(raizG).Transform(new System.Windows.Point(0, 0)).Y;
                                    double topoG = YDe(aba.GradeScroll);
                                    L($"g_foto botao={YDe(aba.GradeModoSurvivors):0} topo={topoG:0} base={topoG + aba.GradeScroll.ActualHeight:0} alto={raizG.ActualHeight:0} {Estado()}");
                                }
                                Salvar(mw, System.IO.Path.Combine(pastaDiag, "grade_survivors.png"));
                                // clique no survivor: so a foto
                                Clicar(Ss(S1.Slug)); L($"c_survivor {Estado()}");
                                // pares: slug de killer e desconhecido nao viram survivor; config com lixo = foto do killer
                                c.EscolherSurvivor("the-nurse"); L($"p_killer {Estado()}");
                                c.EscolherSurvivor(S1.Slug); c.EscolherSurvivor("xyz"); L($"p_xyz {Estado()}");
                                sd.RetratoSurvivor = "the-nurse"; c.Avisar(); mw.UpdateLayout();
                                L($"p_lixo survivor_obj={(c.Survivor == null ? "null" : c.Survivor.Slug)} arquivo=\"{System.IO.Path.GetFileName(c.ArquivoRetrato ?? "")}\" k_arquivo=\"{System.IO.Path.GetFileName(ArqK("the-huntress") ?? "")}\"");
                                sd.RetratoSurvivor = string.Empty; c.Avisar();
                                // "Sem survivor" e o clique em killer voltam a foto do killer
                                Clicar(Ss(S1.Slug)); Clicar(Ss(string.Empty)); L($"c_sem_survivor {Estado()}");
                                Clicar(Ss(S1.Slug)); Clicar(aba.GradeModoKillers); Clicar(Sc("the-trapper")); L($"c_killer_apaga {Estado()}");
                                c.EscolherSurvivor(S1.Slug); c.EscolherKiller("the-huntress"); L($"c_escolher_killer_apaga {Estado()}");
                                // os 4 layouts: killer x survivor (o desenho sem a foto tem de ser igual) e as fotos
                                foreach (var lay in layouts)
                                {
                                    c.EscolherKiller("the-huntress");
                                    var lk = Cartao("l_killer", lay, S1, "the-huntress", out var pk);
                                    c.EscolherSurvivor(S1.Slug);
                                    var ls = Cartao("l_survivor", lay, S1, "the-huntress", out var ps);
                                    Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_" + lay + ".png"));
                                    L(lk); L(ls + $" sem_foto_dif={Diferentes(pk, ps)} {Estado()}");
                                    // Sem killer: o nome fica o de sem killer, a foto e a do survivor
                                    c.EscolherKiller(string.Empty);
                                    var lsk = Cartao("l_semkiller", lay, S1, "", out var psk);
                                    c.EscolherSurvivor(S1.Slug);
                                    var lsks = Cartao("l_semkiller_survivor", lay, S1, "", out var psks);
                                    if (lay == layouts[0]) Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_semkiller_survivor.png"));
                                    L(lsk); L(lsks + $" {Estado()}");
                                }
                                // 3h-11 etapa 4: o nome segue o survivor. A janela padrao do cartao tem de caber o cartao de TODOS os killers e
                                // survivors nos 2 idiomas (sem a Viewbox encolher) e o nome nao pode cortar. Par: um nome inventado mais longo passa
                                {
                                    double esc = CartaoCompacto.EscalaDe(sd.CompactoTamanho);
                                    var cheio = new DBDOverlay.Core.WindowControllers.Streak.Streak(888, 888);
                                    double NatTb(TextBlock tb)
                                    {
                                        var x = new TextBlock { Text = tb.Text, FontSize = tb.FontSize, FontFamily = tb.FontFamily, FontWeight = tb.FontWeight, FontStyle = tb.FontStyle, FontStretch = tb.FontStretch };
                                        x.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return x.DesiredSize.Width;
                                    }
                                    double fonteUlt = 0; string motivoUlt = ""; TextBlock ntUlt = null;
                                    bool Ruim(string lay, Killer quem, out double folga)
                                    {
                                        var tam = StreakOverlayWindow.TamanhoPadraoCartao(lay, esc);
                                        var cb = StreakOverlayWindow.CriarCartao(lay, cheio, quem, null, null, true, true, 888, 888, esc);
                                        var nat = StreakOverlayWindow.TamanhoNatural(cb); folga = tam.Width - nat.Width;
                                        cb.Measure(tam); cb.Arrange(new Rect(cb.DesiredSize)); cb.UpdateLayout();
                                        var nt = cb.NomeTexto; double posto = nt == null ? 0 : (nt.ActualWidth > 0 ? nt.ActualWidth : nt.DesiredSize.Width - nt.Margin.Left - nt.Margin.Right); bool corta = nt != null && posto + 0.5 < NatTb(nt);
                                        fonteUlt = nt?.FontSize ?? 0; ntUlt = nt;
                                        motivoUlt = (nat.Width > tam.Width + 0.5 ? "larg" : "") + (nat.Height > tam.Height + 0.5 ? "alt" : "") + (corta ? "corta" + N(posto) + "<" + N(NatTb(nt)) : "");
                                        return nat.Width > tam.Width + 0.5 || nat.Height > tam.Height + 0.5 || corta;
                                    }
                                    var falso = new Killer(999, "Aestri Yazar & Baermar Uraz e Mais Um Nome Bem Comprido", "Aestri Yazar & Baermar Uraz e Mais Um Nome Bem Comprido", "x.png");
                                    var longo = Survivors.PorSlug(StreakOverlayWindow.SurvivorLongo);
                                    foreach (var lay in layouts)
                                    {
                                        int medidos = 0, ruins = 0; string pior = "", lista = ""; double piorFolga = double.MaxValue;
                                        // 3h-11 etapa 4 parte 5: no Compacto, quem encolhe a letra tem de ser exatamente o nome mais largo que o do
                                        // killer mais longo (medido aqui de novo, na letra cheia); o resto fica na letra de sempre. Folga so dos survivors
                                        int enc = 0, encErrados = 0, latPassam = 0, latCusto = 0; string encLista = "", encErrLista = "", piorSv = ""; double piorSvFolga = double.MaxValue;
                                        bool compacto = EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(lay));
                                        double TextoCheio(string nomeCheio, TextBlock modelo)
                                        {
                                            var x = new TextBlock { Text = nomeCheio, FontSize = CartaoCompacto.NomePx, FontFamily = modelo.FontFamily, FontWeight = modelo.FontWeight, FontStyle = modelo.FontStyle, FontStretch = modelo.FontStretch };
                                            x.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return x.DesiredSize.Width;
                                        }
                                        foreach (var idi in new[] { Killers.IdiomaEn, Killers.IdiomaPt })
                                        {
                                            Killers.AplicarIdiomaDosNomes(idi);
                                            foreach (var quem in Killers.Todos.Concat(Survivors.Todos))
                                            {
                                                medidos++; if (Ruim(lay, quem, out var fg)) { ruins++; lista += quem.Slug + "/" + idi + ":" + N(fg) + ":" + motivoUlt + ";"; }
                                                if (fg < piorFolga) { piorFolga = fg; pior = quem.Slug + "/" + idi; }
                                                bool ehSv = Survivors.PorSlug(quem.Slug) != null && Killers.PorSlug(quem.Slug) == null;
                                                if (ehSv && fg < piorSvFolga) { piorSvFolga = fg; piorSv = quem.Slug + "/" + idi; }
                                                if (compacto && ntUlt != null)
                                                {
                                                    // e4p7: o survivor que cabe por menos que a sobra (a 100%) tambem encolhe
                                                    double cheioN = TextoCheio(ntUlt.Text, ntUlt), cheioK = TextoCheio(CartaoCompacto.NomeDe(Killers.PorSlug(StreakOverlayWindow.MaisLongo)), ntUlt);
                                                    bool deve = cheioN > cheioK || (CartaoCompacto.EhSurvivor(quem) && cheioN > cheioK - CartaoCompacto.SobraNome(1, esc));
                                                    bool foi = fonteUlt < CartaoCompacto.NomePx - 1e-9;
                                                    if (foi) { enc++; encLista += quem.Slug + "/" + idi + ":" + N(fonteUlt) + ";"; }
                                                    if (deve != foi || (!foi && Math.Abs(fonteUlt - CartaoCompacto.NomePx) > 1e-9)) { encErrados++; encErrLista += quem.Slug + "/" + idi + ":" + N(fonteUlt) + ";"; }
                                                }
                                                if (lay == EstiloOverlay.Lateral && ehSv)
                                                {
                                                    // custo de por o Lateral na janela dos killers: survivor que passaria dela e quantos desses hoje NAO encolhem
                                                    StreakOverlayWindow.JanelaSoKillers = true; var tk = StreakOverlayWindow.TamanhoPadraoCartao(lay, esc); StreakOverlayWindow.JanelaSoKillers = false;
                                                    var nk = StreakOverlayWindow.TamanhoNatural(StreakOverlayWindow.CriarCartao(lay, cheio, quem, null, null, true, true, 888, 888, esc));
                                                    if (nk.Width > tk.Width + 0.5) { latPassam++; if (fonteUlt >= 24 - 1e-9) latCusto++; }
                                                }
                                            }
                                        }
                                        Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
                                        bool par = Ruim(lay, falso, out var fgPar); var fontePar = fonteUlt;
                                        // a janela de verdade com o survivor mais longo
                                        c.EscolherKiller("the-huntress"); c.EscolherSurvivor(longo.Slug);
                                        var lr = Cartao("l_longo", lay, longo, "the-huntress", out _);
                                        var nr = StreakOverlayWindow.TamanhoNatural(w.CartaoAtual); w.UpdateLayout();
                                        Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_longo_" + lay + ".png"));
                                        if (EstiloOverlay.EhCompacto(EstiloOverlay.NormalizarLayout(lay)))
                                        { w.MostrarMoldura(true); w.UpdateLayout(); Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_longo_" + lay + "_moldura.png")); w.MostrarMoldura(false); w.UpdateLayout(); } // 3h-11 e4p5
                                        L($"l_largura layout={lay} medidos={medidos} ruins={ruins} pior={pior} pior_folga={N(piorFolga)} par_ruim={(par ? 1 : 0)} par_folga={N(fgPar)} par_fonte={N(fontePar)} lista_ruins={(lista == "" ? "-" : lista)} pior_sv={piorSv} pior_sv_folga={N(piorSvFolga)} enc={enc} enc_errados={encErrados} enc_lista={(encLista == "" ? "-" : encLista)} enc_err_lista={(encErrLista == "" ? "-" : encErrLista)} lat_passam={latPassam} lat_custo={latCusto} fonte={N(w.CartaoAtual?.NomeTexto?.FontSize ?? 0)} " +
                                          $"janela={N(w.ActualWidth)}x{N(w.ActualHeight)} cartao={N(nr.Width)}x{N(nr.Height)} longo={longo.Slug} " + lr.Substring(lr.IndexOf("tipo=")));
                                    }
                                    // 3h-11 etapa 4 parte 4 (MW2): quem e o survivor mais largo em cada layout, idioma e tamanho de texto/foto,
                                    // e se so o SurvivorLongo daria a mesma janela. Mesmo cartao cheio (888) do MaiorSurvivor
                                    foreach (var lay in layouts)
                                        foreach (var idi in new[] { Killers.IdiomaEn, Killers.IdiomaPt })
                                        {
                                            Killers.AplicarIdiomaDosNomes(idi);
                                            foreach (var tf in new[] { new[] { 1.0, 1.0 }, new[] { 0.7, 1.5 }, new[] { 0.5, 0.5 }, new[] { 2.0, 2.0 } })
                                            {
                                                double mxW = 0, mxH = 0, soW = 0, soH = 0, sgW = 0, sgH = 0; string quem = "";
                                                foreach (var sv in Survivors.Todos)
                                                {
                                                    var z = StreakOverlayWindow.TamanhoNatural(StreakOverlayWindow.CriarCartao(lay, cheio, sv, null, null, true, true, 888, 888, esc, tf[0], tf[1]));
                                                    if (sv.Slug == StreakOverlayWindow.SurvivorLongo) { soW = z.Width; soH = z.Height; }
                                                    else { sgW = Math.Max(sgW, z.Width); sgH = Math.Max(sgH, z.Height); }
                                                    if (z.Width > mxW + 0.001) { mxW = z.Width; quem = sv.Slug; }
                                                    mxH = Math.Max(mxH, z.Height);
                                                }
                                                // 3h-11 etapa 4 parte 5: a janela de verdade e a so dos killers no mesmo tamanho (o W1 so mede 100%)
                                                var jan = StreakOverlayWindow.TamanhoPadraoCartao(lay, esc, tf[0], tf[1]);
                                                StreakOverlayWindow.JanelaSoKillers = true; var jk = StreakOverlayWindow.TamanhoPadraoCartao(lay, esc, tf[0], tf[1]); StreakOverlayWindow.JanelaSoKillers = false;
                                                L($"l_mw2 layout={lay} idioma={idi} texto={N(tf[0])} foto={N(tf[1])} max={N(mxW)}x{N(mxH)} quem={quem} longo={N(soW)}x{N(soH)} sem_longo={N(sgW)}x{N(sgH)} janela={N(jan.Width)}x{N(jan.Height)} killers={N(jk.Width)}x{N(jk.Height)}");
                                            }
                                        }
                                    Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
                                    // 3h-11 etapa 4 parte 4: o Compacto com um killer de nome curto, sem survivor (a janela e larga pelos
                                    // survivors): foto normal e com a moldura do Mover, e quanto da janela fica vazio a direita
                                    foreach (var lay in new[] { EstiloOverlay.CompactoFiel, EstiloOverlay.CompactoBR })
                                    {
                                        c.EscolherKiller("the-pig");
                                        var lc = Cartao("l_curto", lay, null, "the-pig", out _);
                                        var nc = StreakOverlayWindow.TamanhoNatural(w.CartaoAtual); w.UpdateLayout();
                                        Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_killer_curto_" + lay + ".png"));
                                        w.MostrarMoldura(true); w.UpdateLayout();
                                        Salvar(w, System.IO.Path.Combine(pastaDiag, "cartao_killer_curto_" + lay + "_moldura.png"));
                                        w.MostrarMoldura(false); w.UpdateLayout();
                                        L($"l_curto layout={lay} janela={N(w.ActualWidth)}x{N(w.ActualHeight)} cartao={N(nc.Width)}x{N(nc.Height)} vazio={N(w.ActualWidth - nc.Width)} " + lc.Substring(lc.IndexOf("tipo=")));
                                    }
                                }
                                // 3h-11 etapa 3 parte 4: o texto "Escolhido"/"Foto" com o nome mais largo (todos os killers, depois todos os
                                // survivors com o killer mais largo). Largura natural (TextBlock novo, sem limite) x a posta; a dica tem o texto inteiro
                                {
                                    var tbE = aba.KillerEscolhidoTextBlock;
                                    double Natural(string txt)
                                    {
                                        var x = new TextBlock { Text = txt, FontSize = tbE.FontSize, FontFamily = tbE.FontFamily, FontWeight = tbE.FontWeight, FontStyle = tbE.FontStyle, FontStretch = tbE.FontStretch };
                                        TextOptions.SetTextFormattingMode(x, TextOptions.GetTextFormattingMode(tbE)); x.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); return x.DesiredSize.Width;
                                    }
                                    string Dica() => tbE.ToolTip as string ?? "";
                                    bool DicaInteira() => Dica().StartsWith(tbE.Text + "\n") && Dica().Length > tbE.Text.Length + 1;
                                    string longoK = "", longoS = ""; double largoK = 0, largoS = 0; int cabemK = 0, cabemS = 0, dicaOk = 0, n = 0;
                                    foreach (var k in Killers.Todos)
                                    {
                                        c.EscolherKiller(k.Slug); mw.UpdateLayout(); double v = Natural(tbE.Text); n++;
                                        if (v <= tbE.ActualWidth + 0.5) cabemK++; if (DicaInteira()) dicaOk++; if (v > largoK) { largoK = v; longoK = k.Slug; }
                                    }
                                    c.EscolherKiller(longoK);
                                    foreach (var sv0 in Survivors.Todos)
                                    {
                                        c.EscolherSurvivor(sv0.Slug); mw.UpdateLayout(); double v = Natural(tbE.Text); n++;
                                        if (v <= tbE.ActualWidth + 0.5) cabemS++; if (DicaInteira()) dicaOk++; if (v > largoS) { largoS = v; longoS = sv0.Slug; }
                                    }
                                    var pai = (FrameworkElement)tbE.Parent;
                                    string Linha(string rot)
                                    {
                                        mw.UpdateLayout();
                                        return $"{rot} texto=\"{tbE.Text}\" natural={N(Natural(tbE.Text))} posto={N(tbE.ActualWidth)} trimming={tbE.TextTrimming} dica_inteira={(DicaInteira() ? 1 : 0)} " +
                                               $"dica_tem_longo={(Dica().Contains(Killers.PorSlug(longoK)?.NomeEn ?? "?") ? 1 : 0)} esq={N(XDe(tbE))} dir={N(XDe(tbE) + tbE.ActualWidth)} " +
                                               $"botao_dir={N(XDe(aba.GradeModoSurvivors) + aba.GradeModoSurvivors.ActualWidth)} caixa_esq={N(XDe(aba.BuscaTextBox))} linha_dir={N(XDe(pai) + pai.ActualWidth)} " +
                                               $"topo={N(YDeX(tbE))} base_linha={N(Math.Max(YDeX(aba.BuscaTextBox) + aba.BuscaTextBox.ActualHeight, YDeX(aba.GradeModoSurvivors) + aba.GradeModoSurvivors.ActualHeight))} " +
                                               $"base={N(YDeX(tbE) + tbE.ActualHeight)} grade_topo={N(YDeX(aba.GradeScroll))}";
                                    }
                                    c.EscolherKiller(longoK); L(Linha("e_longo_k") + $" quem={longoK} cabem={cabemK} de={Killers.Todos.Count}");
                                    c.EscolherSurvivor(longoS); L(Linha("e_longo_s") + $" quem={longoS} cabem={cabemS} de={Survivors.Todos.Count} dica_ok={dicaOk} medidos={n}");
                                    c.EscolherKiller(string.Empty); L(Linha("e_curto")); // par: o texto curto cabe e a dica nao e a do anterior
                                    c.EscolherKiller(longoK); c.EscolherSurvivor(longoS); tbE.BringIntoView(new Rect(0, -60, 10, 120)); mw.UpdateLayout(); // foto: o Escolhido mais longo
                                    Salvar(mw, System.IO.Path.Combine(pastaDiag, "streak_escolhido_longo.png"));
                                }
                                c.EscolherKiller("the-huntress");
                                break;
                            }
                        case 2: // fila com survivor
                            {
                                fila.Fila.Limpar(); fila.Avisar();
                                Clicar(aba.FilaModoSurvivors); Clicar(Fs(S1.Slug));
                                L($"f_escolher marca_s1={Marca(Fs(S1.Slug))} {EstFila()}");
                                aba.FilaQuantidadeTextBox.Text = "3"; aba.FilaAdicionar_Click(null, null);
                                aba.FilaQuantidadeTextBox.Text = "2"; aba.FilaAdicionar_Click(null, null);
                                L($"f_adicionar aviso=\"{aba.FilaAvisoTextBlock.Text}\" {EstFila()}");
                                var def = fila.Definir(S1.Slug, "5", "2"); L($"f_editar ret=\"{def ?? ""}\" {EstFila()}");
                                fila.Mais(S1.Slug); L($"f_mais {EstFila()}");
                                fila.Menos(S1.Slug); L($"f_menos {EstFila()}");
                                Clicar(aba.FilaModoKillers); Clicar(Fc("the-trapper")); aba.FilaQuantidadeTextBox.Text = "4"; aba.FilaAdicionar_Click(null, null);
                                L($"f_killer {EstFila()}");
                                var txt = fila.Fila.Escrever(); var lido = FilaPedidos.Ler(txt);
                                L($"f_ida_volta escrito=\"{txt}\" lido=\"{lido.Escrever()}\" lixo_add={(fila.Fila.Adicionar("xyz", 1) ? 1 : 0)} ler_xyz={FilaPedidos.Ler("xyz=1/2").Itens.Count()} " +
                                  $"ler_s={FilaPedidos.Ler(S1.Slug + "=1/2").Itens.Count()} {EstFila()}");
                                FilaController.Overlay.PintarAgora(); FilaController.Overlay.UpdateLayout();
                                var barra = FilaController.Overlay.BarraAtual;
                                Border Pil(string slug) => barra?.Pilulas.FirstOrDefault(p => (string)p.Tag == slug);
                                ImageSource ImgPil(Border p) => p == null ? null : (Todos<Ellipse>(p).Select(x => x.Fill).OfType<ImageBrush>().FirstOrDefault()?.ImageSource);
                                string NomePil(Border p) => p == null ? "" : string.Join("|", Todos<TextBlock>(p).Select(x => x.Text));
                                L($"f_pilula pilulas={barra?.Pilulas.Count ?? -1} s_img_s={Igual(ImgPil(Pil(S1.Slug)), ArqS(S1))} s_img_k={Igual(ImgPil(Pil(S1.Slug)), ArqK("the-trapper"))} " +
                                  $"k_img_k={Igual(ImgPil(Pil("the-trapper")), ArqK("the-trapper"))} k_img_s={Igual(ImgPil(Pil("the-trapper")), ArqS(S1))} s_texto=\"{NomePil(Pil(S1.Slug))}\" na_fila_barra={barra?.NaFila ?? -1}");
                                aba.AtualizarFila(true); mw.UpdateLayout();
                                Grid Lin(string slug) => aba.FilaLinhas.FirstOrDefault(g => (string)g.Tag == slug);
                                ImageSource ImgLin(Grid g) => g == null ? null : Todos<Image>(g).FirstOrDefault()?.Source;
                                L($"f_lista linhas={aba.FilaLinhas.Count} s_img_s={Igual(ImgLin(Lin(S1.Slug)), ArqS(S1))} k_img_k={Igual(ImgLin(Lin("the-trapper")), ArqK("the-trapper"))} s_img_k={Igual(ImgLin(Lin(S1.Slug)), ArqK("the-trapper"))}");
                                Salvar(FilaController.Overlay, System.IO.Path.Combine(pastaDiag, "barra_fila_survivor.png"));
                                Clicar(aba.FilaModoSurvivors); Clicar(Fs(S1.Slug)); aba.FilaQuantidadeTextBox.Text = "1";
                                aba.FilaSurvivorsPanel.BringIntoView(); aba.FilaEscolhidoTextBlock.BringIntoView(new Rect(0, -8, 10, 520)); mw.UpdateLayout();
                                break;
                            }
                        case 3: // foto da fila; atalho, degrau 1 (o survivor da foto na fila) com o Ctrl+F7 de verdade
                            {
                                // 3h-11 etapa 3 parte 4: a caixa da busca da fila termina antes dos botoes (o risco passava por baixo do Killers)
                                {
                                    var cx = aba.FilaBuscaTextBox; var gx = (FrameworkElement)cx.Parent;
                                    L($"f_linha caixa_esq={N(XDe(cx))} caixa_dir={N(XDe(cx) + cx.ActualWidth)} largura={N(cx.ActualWidth)} grade_esq={N(XDe(gx))} dica_esq={N(XDe(aba.FilaBuscaDicaTextBlock))} " +
                                      $"botao_esq={N(XDe(aba.FilaModoKillers))} s_botao_dir={N(XDe(aba.GradeModoSurvivors) + aba.GradeModoSurvivors.ActualWidth)} s_caixa_esq={N(XDe(aba.BuscaTextBox))}");
                                }
                                Salvar(mw, System.IO.Path.Combine(pastaDiag, "fila_com_survivor.png"));
                                {
                                    var tf = aba.FilaEscolhidoTextBlock; int nf = 0, cabemF = 0; double largoF = 0; string quemF = "";
                                    foreach (var q in Killers.Todos.Concat(Survivors.Todos))
                                    {
                                        aba.EscolherNaFila(q.Slug); mw.UpdateLayout(); nf++;
                                        var x = new TextBlock { Text = tf.Text, FontSize = tf.FontSize, FontFamily = tf.FontFamily, FontWeight = tf.FontWeight };
                                        x.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); var v = x.DesiredSize.Width;
                                        if (v <= tf.ActualWidth + 0.5) cabemF++; if (v > largoF) { largoF = v; quemF = q.Slug; }
                                    }
                                    aba.EscolherNaFila(quemF); mw.UpdateLayout();
                                    L($"f_escolhido_longo medidos={nf} cabem={cabemF} quem={quemF} texto=\"{tf.Text}\" natural={N(largoF)} posto={N(tf.ActualWidth)}");
                                    aba.EscolherNaFila(S1.Slug); mw.UpdateLayout();
                                }
                                fila.Fila.Limpar(); fila.Avisar();
                                fila.Adicionar("the-trapper", 4); fila.Adicionar(S1.Slug, 5); fila.Definir(S1.Slug, "5", "2"); fila.Adicionar(S2.Slug, 3); fila.Adicionar("the-nurse", 2);
                                c.EscolherKiller("the-trapper"); c.EscolherSurvivor(S1.Slug); aba.EscolherNaFila(S2.Slug);
                                // os atalhos so sao registrados com o jogo na frente (HotKeysController); o teste registra como o 3h5
                                HotKeysController.RegisterAllHotKeys();
                                L($"d1 alvo={fila.AlvoDoAtalho()} {EstFila()} {Estado()}");
                                Atalho(HotKeyType.FilaMais, "FilaMais");
                                break;
                            }
                        case 4:
                            L($"d1_f7 {EstFila()}");
                            Atalho(HotKeyType.FilaMenos, "FilaMenos");
                            break;
                        case 5:
                            {
                                L($"d1_f8 {EstFila()}");
                                c.EscolherSurvivor(S3.Slug); L($"d1_par alvo={fila.AlvoDoAtalho()} survivor={sd.RetratoSurvivor}"); // survivor fora da fila: cai pro killer
                                c.EscolherKiller("the-trapper"); L($"d2 alvo={fila.AlvoDoAtalho()} survivor=\"{sd.RetratoSurvivor}\"");
                                c.EscolherKiller("the-huntress"); L($"d3_s alvo={fila.AlvoDoAtalho()}"); // escolhido na fila = S2 (survivor)
                                aba.EscolherNaFila("the-nurse"); L($"d3_k alvo={fila.AlvoDoAtalho()}");
                                aba.EscolherNaFila(S3.Slug); L($"d4 alvo={fila.AlvoDoAtalho()} escolhido={aba.FilaEscolhido}"); // fora da fila: o primeiro que falta
                                c.EscolherKiller("the-trapper"); aba.EscolherNaFila(S2.Slug);
                                Atalho(HotKeyType.FilaMais, "FilaMais"); // sem survivor na foto: o killer do streak
                                break;
                            }
                        case 6: // OBS: o PNG do streak com killer, com survivor e com killer de novo
                            {
                                L($"d2_f7 {EstFila()}");
                                HotKeysController.UnregisterAllHotKeys();
                                var ex = ExportadorObs.Instance; ex.LimparAoFechar = false;
                                var fs = ex.Fontes.First(f => f.Nome == "streak"); var ff = ex.Fontes.First(f => f.Nome == "fila");
                                string Copiar(string arq, string nome) { var d = System.IO.Path.Combine(pastaDiag, nome); if (File.Exists(arq)) File.Copy(arq, d, true); return d; }
                                sd.LayoutCartao = EstiloOverlay.CompactoBR; c.EscolherKiller("the-huntress"); w.TrocarArranjo(); w.PintarAgora(); w.UpdateLayout();
                                if (w.CartaoAtual is CartaoCompacto c1) c1.MostrarNoTempo(2.5); w.UpdateLayout();
                                ex.Passo(); var a = Copiar(fs.Arquivo, "obs_killer.png");
                                c.EscolherSurvivor(S1.Slug); w.PintarAgora(); w.UpdateLayout();
                                if (w.CartaoAtual is CartaoCompacto c2) c2.MostrarNoTempo(2.5); w.UpdateLayout();
                                ex.Passo(); var b = Copiar(fs.Arquivo, "obs_survivor.png"); var bf = Copiar(ff.Arquivo, "obs_fila_survivor.png");
                                c.EscolherKiller("the-huntress"); w.PintarAgora(); w.UpdateLayout();
                                if (w.CartaoAtual is CartaoCompacto c3) c3.MostrarNoTempo(2.5); w.UpdateLayout();
                                ex.Passo(); var a2 = Copiar(fs.Arquivo, "obs_killer2.png");
                                // 3h-11 etapa 4 parte 2: o nome segue o survivor; sem o nome nos dois PNGs, so a foto pode mudar (O2, mutante MS1)
                                void SemNome(bool esconder)
                                {
                                    var ntS = w.CartaoAtual?.NomeTexto; if (ntS == null) return;
                                    foreach (var tbS in TextosDe(w.CartaoAtual))
                                        if (tbS == ntS || ((tbS.Tag as string) == "sombra" && tbS.Text == ntS.Text)) tbS.Visibility = esconder ? Visibility.Hidden : Visibility.Visible;
                                    w.UpdateLayout();
                                }
                                // a area do retrato no PNG 1080p (a janela vai pro Retangulo1080 da fonte, na escala dele)
                                Int32Rect FotoRet()
                                {
                                    var imF = w.CartaoAtual?.RetratoImagem; var rF = fs.Retangulo1080;
                                    if (imF == null || imF.ActualWidth <= 0 || w.ActualWidth <= 0 || w.ActualHeight <= 0) return new Int32Rect();
                                    var bxF = imF.TransformToAncestor(w).TransformBounds(new Rect(imF.RenderSize)); double kxF = rF.Width / w.ActualWidth, kyF = rF.Height / w.ActualHeight;
                                    return new Int32Rect(rF.X + (int)Math.Floor(bxF.X * kxF), rF.Y + (int)Math.Floor(bxF.Y * kyF), (int)Math.Ceiling(bxF.Width * kxF), (int)Math.Ceiling(bxF.Height * kyF));
                                }
                                SemNome(true); ex.Passo(); var ksn = Copiar(fs.Arquivo, "obs_killer_sem_nome.png"); var fotoK = FotoRet(); SemNome(false);
                                c.EscolherSurvivor(S1.Slug); w.PintarAgora(); w.UpdateLayout();
                                if (w.CartaoAtual is CartaoCompacto c5) c5.MostrarNoTempo(2.5); w.UpdateLayout();
                                SemNome(true); ex.Passo(); var ssn = Copiar(fs.Arquivo, "obs_survivor_sem_nome.png"); var fotoS = FotoRet(); SemNome(false);
                                var fotoR = Uniao(fotoK, fotoS);
                                // 3h-11 etapa 4: o PNG com o survivor de nome mais longo (o cartao inteiro dentro da janela)
                                c.EscolherSurvivor(StreakOverlayWindow.SurvivorLongo); w.PintarAgora(); w.UpdateLayout();
                                if (w.CartaoAtual is CartaoCompacto c4) c4.MostrarNoTempo(2.5); w.UpdateLayout();
                                ex.Passo(); var bl = Copiar(fs.Arquivo, "obs_survivor_longo.png");
                                var nl = StreakOverlayWindow.TamanhoNatural(w.CartaoAtual); w.UpdateLayout();
                                L($"o_obs_longo existe={(File.Exists(bl) ? 1 : 0)} s_x_longo={Diferentes(PngPixels(b), PngPixels(bl))} nome=\"{w.CartaoAtual?.NomeTexto?.Text}\" janela={N(w.ActualWidth)} cartao={N(nl.Width)}");
                                c.EscolherKiller("the-huntress");
                                var pa = PngPixels(a); var pb = PngPixels(b); var pa2 = PngPixels(a2);
                                L($"o_obs pasta=\"{ex.Pasta}\" arquivo=\"{fs.Arquivo}\" existe={(File.Exists(fs.Arquivo) ? 1 : 0)} k_x_s={Diferentes(pa, pb)} k_x_k2={Diferentes(pa, pa2)} k_x_k2_ex={DiferentesExato(pa, pa2)} {ParExato(pa)} k_x_s_sem_nome={Diferentes(PngPixels(ksn), PngPixels(ssn))} k_x_s_foto={DiferentesEm(PngPixels(ksn), PngPixels(ssn), fotoR)} foto_ret={fotoR.X},{fotoR.Y},{fotoR.Width},{fotoR.Height} foto_k={fotoK.X},{fotoK.Y},{fotoK.Width},{fotoK.Height} " +
                                  $"tamanho={(pb == null ? 0 : pb.Length / 4)} fila_existe={(File.Exists(bf) ? 1 : 0)} escritas={fs.Escritas}");
                                // config: a ultima escolha fica gravada (a fase "reaberta" le); o par e o g_primeira (config nova = sem survivor)
                                c.EscolherKiller("the-wraith"); c.EscolherSurvivor(S2.Slug);
                                L($"g_gravado {Estado()} s2={S2.Slug}");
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
