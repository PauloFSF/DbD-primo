using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using System.Diagnostics;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Globalization;
using DBDOverlay.Core.CustomItems;

namespace DBDOverlay.Core.Utils
{
    // 3h-11 etapa 5 (temas da janela). So teste; nada daqui roda sem um destes argumentos:
    //   --teste-tema-dic <arquivo>   aplica o tema Classico duas vezes por codigo e confere se o StaticResource de DENTRO
    //                                dos dicionarios resolve no dicionario novo (risco 7 do plano); par negativo: um
    //                                dicionario de estilo carregado sozinho, sem o tema no app, tem de falhar
    //   --diag-tema <arquivo>        (roda o app normal) grava o tema da configuracao, o aplicado e o caminho do user.config
    //                                e fecha antes da janela principal; com --diag-tema-janela, fecha so depois de a janela
    //                                principal desenhar (junto com o --diag-fonte)
    //   --foto-temas <pasta>         (etapa 5 parte 2; roda o app normal) depois de a janela desenhar, aplica cada tema e tira
    //                                uma foto de cada aba (<tema>_<aba>.png), conta chave faltando e aviso do WPF, volta pro
    //                                Classico e fecha. Nao grava configuracao (o Aplicar nao mexe no Settings)
    //                                em cada aba mede tambem o TEXTO CORTADO (cortes.txt na mesma pasta, ver Cortes()).
    //   --cortes <pasta>             o mesmo passeio do --foto-temas, so a medida dos cortes, sem PNG
    //   --tema-escolher <tema> <arq> (roda o app normal) depois de a janela desenhar, abre a aba Configuracoes, escolhe o
    //                                tema no seletor como o usuario faria (SelectedIndex), espera e grava o tema antes/depois,
    //                                o valor da configuracao e o caminho do user.config; fecha. O --diag-tema le o que reabriu
    //   --mut-seletor                (junto com --cortes/--foto-temas) MUTANTE: o seletor "Tema do programa" nao acompanha o
    //                                tema aplicado; o fotos.txt grava "seletor <tema> atual escolhido texto valor" na aba Configuracoes
    //   --mut-corte                  (junto com um dos dois) MUTANTE: no Classico, aba Streak, estreita o botao "Set"
    //                                de 1 em 1 DIP ate o 1o corte; o teste tem de achar esse corte e so ele a mais
    public static class ModoTesteTema
    {
        public static bool MutSeletor; // so teste (--mut-seletor): o seletor "Tema do programa" deixa de acompanhar o tema aplicado
        static string diagArq; static bool diagJanela; static string fotoPasta; static bool fotosComecou; static bool soCortes, mutCorte; static string escolherTema, escolherArq;

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-tema-dic");
            if (i < 0 || i + 1 >= args.Length) return false;
            var L = new List<string>();
            try { TesteDicionario(L); } catch (Exception ex) { L.Add("ERRO\t" + ex.GetType().Name + "\t" + ex.Message.Replace('\n', ' ')); }
            L.Add("fim");
            File.WriteAllLines(args[i + 1], L, new UTF8Encoding(false));
            return true;
        }

        static Dictionary<object, string> Valores(List<ResourceDictionary> ds, string rotulo, List<string> chaves)
        {
            var m = new Dictionary<object, string>(new PorReferencia());
            foreach (var md in ds)
                foreach (var k in md.Keys.OfType<string>())
                {
                    var v = md[k]; // realiza o valor adiado
                    if (chaves != null) chaves.Add(k);
                    if (v != null && !(v is ValueType) && !(v is string) && !m.ContainsKey(v)) m[v] = rotulo + ":" + k;
                }
            return m;
        }

        static object Dono(List<ResourceDictionary> ds, string k) => ds.Last(x => x.Contains(k))[k];

        static IEnumerable<object> ValoresDosSetters(Style s)
        {
            for (; s != null; s = s.BasedOn)
            {
                foreach (var b in s.Setters.OfType<Setter>()) yield return b.Value;
                foreach (var t in s.Triggers)
                {
                    var col = t is Trigger tr ? tr.Setters : t is DataTrigger dt ? dt.Setters : t is MultiTrigger mt ? mt.Setters : t is MultiDataTrigger mdt ? mdt.Setters : null;
                    if (col != null) foreach (var b in col.OfType<Setter>()) yield return b.Value;
                }
            }
        }

        static void TesteDicionario(List<string> L)
        {
            var lista = Application.Current.Resources.MergedDictionaries;
            var d0 = TemaJanela.Dicionarios();
            L.Add("inicio\t" + d0.Count + "\t" + string.Join("|", d0.Select(d => d.Source.OriginalString)) + "\t" + lista.Count + "\t" + TemaJanela.Atual);
            var chaves = new List<string>();
            var m0 = Valores(d0, "d0", chaves);
            L.Add("chaves\t" + chaves.Count + "\t" + chaves.Distinct().Count());
            int c0 = 0;
            foreach (var st in chaves.Distinct().Select(k => Dono(d0, k)).OfType<Style>())
                foreach (var v in ValoresDosSetters(st)) if (v != null && m0.ContainsKey(v)) c0++;
            L.Add("controle_d0\t" + c0);

            TemaJanela.Aplicar(TemaJanela.Classico); var d1 = TemaJanela.Dicionarios(); var m1 = Valores(d1, "d1", null);
            TemaJanela.Aplicar(TemaJanela.Classico); var d2 = TemaJanela.Dicionarios();
            bool todosNovos = d2.Count == d0.Count && d2.All(d => !d0.Contains(d) && !d1.Contains(d)) && d1.All(d => !d0.Contains(d));
            bool mesmaOrdem = d2.Select(d => d.Source.OriginalString.Replace("pack://application:,,,/", "")).SequenceEqual(d0.Select(d => d.Source.OriginalString), StringComparer.OrdinalIgnoreCase);
            L.Add("trocas\t" + todosNovos + "\t" + mesmaOrdem + "\t" + lista.IndexOf(d2[0]) + "\t" + lista.Count + "\t" + TemaJanela.Atual);
            var c2 = new List<string>(); var m2 = Valores(d2, "d2", c2);
            L.Add("chaves_d2\t" + c2.Count + "\t" + c2.Distinct().Count());
            int achouNoNovo = 0; var fora = new List<string>();
            foreach (var k in c2.Distinct())
            {
                var v = Application.Current.TryFindResource(k); var dono = Dono(d2, k);
                if (v != null && (ReferenceEquals(v, dono) || v is ValueType && v.Equals(dono))) achouNoNovo++; else fora.Add(k);
            }
            L.Add("app_acha_no_novo\t" + achouNoNovo + "\t" + string.Join(",", fora));
            int noNovo = 0, noVelho = 0; var velhos = new List<string>();
            foreach (var st in c2.Distinct().Select(k => Dono(d2, k)).OfType<Style>())
                foreach (var v in ValoresDosSetters(st))
                {
                    if (v == null) continue;
                    if (m2.ContainsKey(v)) noNovo++;
                    else if (m0.ContainsKey(v) || m1.ContainsKey(v)) { noVelho++; velhos.Add(m0.ContainsKey(v) ? m0[v] : m1[v]); }
                }
            L.Add("setters_d2\t" + noNovo + "\t" + noVelho + "\t" + string.Join(",", velhos.Distinct().Take(10)));

            // Par negativo: sem o tema no app, um dicionario de estilo sozinho nao acha as chaves do JanelaBR
            int idx = lista.IndexOf(d2[0]); foreach (var d in d2) lista.Remove(d);
            string neg;
            try
            {
                var so = new ResourceDictionary { Source = new Uri("pack://application:,,,/UI/Styles/ButtonStyle.xaml") };
                int n = 0, ruins = 0;
                foreach (var k in so.Keys.OfType<string>().ToList())
                    if (so[k] is Style st) foreach (var v in ValoresDosSetters(st)) { n++; if (v == null || v == DependencyProperty.UnsetValue) ruins++; }
                neg = "sem_erro\t" + n + "\t" + ruins;
            }
            catch (Exception ex) { neg = "erro\t" + ex.GetType().Name + "\t" + (ex.InnerException?.Message ?? ex.Message).Replace('\n', ' '); }
            foreach (var d in d2) lista.Insert(idx++, d);
            L.Add("negativo\t" + neg);
            L.Add("volta\t" + TemaJanela.Dicionarios().SequenceEqual(d2) + "\t" + (Application.Current.TryFindResource("CfgTextoBrush") != null));
        }

        // Conta o que o WPF reclama (chave de recurso nao achada, binding quebrado) durante a troca
        class Ouvido : TraceListener
        {
            // N = tudo; Rec = recurso nao achado (ResourceDictionary Warning / ResourceReferenceKeyNotFound); Err = linhas " Error: "
            public int N, Rec, Err; public readonly List<string> Primeiros = new List<string>(); public readonly Dictionary<string, int> Chaves = new Dictionary<string, int>(); string linha = "";
            public override void Write(string m) { linha += m; }
            public override void WriteLine(string m)
            {
                linha += m; N++; var l = linha.Replace('\n', ' ').Replace('\t', ' '); linha = "";
                bool rec = l.IndexOf("Resource not found", StringComparison.OrdinalIgnoreCase) >= 0 || l.IndexOf("ResourceReferenceKeyNotFound", StringComparison.OrdinalIgnoreCase) >= 0 || l.StartsWith("System.Windows.ResourceDictionary");
                if (rec) Rec++; if (l.Contains(" Error: ")) Err++;
                // de onde vem o "recurso nao achado" (medir, nao consertar): conta por chave
                if (rec) { int k0 = l.IndexOf("ResourceKey='"); string ch = k0 < 0 ? "?" : l.Substring(k0 + 13).Split('\'')[0]; Chaves[ch] = (Chaves.TryGetValue(ch, out var n0) ? n0 : 0) + 1; }
                if ((rec || l.Contains(" Error: ")) && Primeiros.Count < 6) Primeiros.Add(l.Length > 300 ? l.Substring(0, 300) : l);
            }
        }
        static Task Ocioso() => Application.Current.Dispatcher.InvokeAsync(() => { }, DispatcherPriority.ApplicationIdle).Task;
        static void Foto(Window w, string arq)
        {
            var raiz = (FrameworkElement)w.Content; raiz.UpdateLayout();
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz); var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var fs = File.Create(arq)) enc.Save(fs);
        }
        static async void FotosDosTemas()
        {
            var L = new List<string>(); var C = new List<string>();
            var ouvido = new Ouvido();
            try
            {
                Directory.CreateDirectory(fotoPasta);
                PresentationTraceSources.Refresh();
                foreach (var src in new[] { PresentationTraceSources.ResourceDictionarySource, PresentationTraceSources.DataBindingSource })
                { src.Switch.Level = SourceLevels.Warning; src.Listeners.Add(ouvido); }
                var w = Application.Current.MainWindow;
                var chaves = TemaJanela.Dicionarios().SelectMany(d => d.Keys.OfType<string>()).Distinct().ToList();
                L.Add("inicio\t" + TemaJanela.Atual + "\tchaves_classico=" + chaves.Count + "\tjanela=" + w.ActualWidth + "x" + w.ActualHeight);
                var abas = new[] { "StreakTab", "SettingsTab", "MapOverlayTab", "KillerOverlayTab", "DueloTab", "AboutTab" };
                foreach (var tema in TemaJanela.Todos)
                {
                  try
                  {
                    int antes = ouvido.N, rec0 = ouvido.Rec, err0 = ouvido.Err;
                    // desempenho da troca (medir, nao supor): o Aplicar sozinho, ate a janela ficar ociosa (layout e render feitos),
                    // a foto de cada aba (o custo de desenhar a textura e o efeito) e a memoria do processo depois de cada tema
                    var sw = System.Diagnostics.Stopwatch.StartNew();
                    TemaJanela.Aplicar(tema); long msAplicar = sw.ElapsedMilliseconds; int rAplicar = ouvido.Rec - rec0; await Ocioso(); long msOcioso = sw.ElapsedMilliseconds;
                    await Task.Delay(300); await Ocioso(); int rEspera = ouvido.Rec - rec0 - rAplicar; long msFoto = 0, msFotoMax = 0;
                    var faltam = chaves.Where(k => Application.Current.TryFindResource(k) == null).ToList();
                    // so teste (B1 dos revisores): a tinta que o Setter do ButtonStyle guardou x a CfgTintaBotaoBrush do tema aplicado
                    L.Add("tinta\t" + tema + "\tsetter=" + TintaDoSetter() + "\trecurso=" + Cor(Application.Current.TryFindResource("CfgTintaBotaoBrush")));
                    foreach (var a in abas)
                    {
                        if (!(w.FindName(a) is RadioButton rb)) { L.Add("sem_aba\t" + a); continue; }
                        rb.IsChecked = true; await Task.Delay(450); await Ocioso();
                        if (mutCorte && tema == TemaJanela.Classico && a == "StreakTab") { Mutante(w, C); TextoEspacado.SemAjuste = true; }
                        var arq = Path.Combine(fotoPasta, tema + "_" + a + ".png");
                        if (!soCortes) { var sf = System.Diagnostics.Stopwatch.StartNew(); Foto(w, arq); msFoto += sf.ElapsedMilliseconds; msFotoMax = Math.Max(msFotoMax, sf.ElapsedMilliseconds); L.Add("foto\t" + tema + "\t" + a + "\t" + Path.GetFileName(arq)); }
                        Cortes(w, tema, a, C);
                        Icones(w, tema, a, C);
                        { // so teste (B1): botao com o ButtonStyle e SEM Foreground local usa a tinta do Setter (os de imagem)
                            var sem = Arvore((DependencyObject)w.Content).OfType<Button>().Where(b => b.IsVisible && b.ReadLocalValue(Control.ForegroundProperty) == DependencyProperty.UnsetValue
                                && b.Style != null && b.Style == Application.Current.TryFindResource("ButtonStyle")).ToList();
                            if (sem.Count > 0) L.Add("tinta_botao\t" + tema + "\t" + a + "\tn=" + sem.Count + "\tcores=" + string.Join(",", sem.Select(b => Cor(b.Foreground)).Distinct()));
                        }
                        if (a == "SettingsTab") // o que o seletor mostra com o tema aplicado por codigo (como a foto aplica)
                        {
                            var cbt = Arvore((DependencyObject)w.Content).OfType<ComboBox>().FirstOrDefault(c => c.Name == "TemaComboBox");
                            L.Add("seletor\t" + tema + "\tatual=" + TemaJanela.Atual + "\tescolhido=" + (cbt == null ? "SEM" : cbt.SelectedIndex.ToString())
                                + "\ttexto=" + cbt?.SelectedItem + "\tvalor=" + Settings.Default.TemaJanela);
                        }
                    }
                    GC.Collect(); GC.WaitForPendingFinalizers();
                    L.Add("tempo\t" + tema + "\taplicar_ms=" + msAplicar + "\tate_ocioso_ms=" + msOcioso + "\tfotos_ms=" + msFoto + "\tfoto_max_ms=" + msFotoMax
                        + "\tmem_mb=" + (System.Diagnostics.Process.GetCurrentProcess().WorkingSet64 >> 20) + "\tgc_mb=" + (GC.GetTotalMemory(false) >> 20));
                    L.Add("fase_wpf\t" + tema + "\taplicar=" + rAplicar + "\tespera=" + rEspera + "\tabas=" + (ouvido.Rec - rec0 - rAplicar - rEspera));
                    L.Add("tema\t" + tema + "\tatual=" + TemaJanela.Atual + "\tfaltando=" + faltam.Count + "\t" + string.Join(",", faltam.Take(8)) + "\trecurso_wpf=" + (ouvido.Rec - rec0) + "\terros_wpf=" + (ouvido.Err - err0) + "\tlinhas_wpf=" + (ouvido.N - antes));
                  }
                  catch (Exception ex) { L.Add("ERRO_TEMA\t" + tema + "\t" + ex.GetType().Name + "\t" + ex.Message.Replace('\n', ' ')); }
                }
                L.AddRange(ouvido.Primeiros.Select(x => "aviso\t" + x));
                L.Add("chaves_wpf\t" + ouvido.Chaves.Count + "\t" + string.Join(",", ouvido.Chaves.OrderByDescending(x => x.Value).ThenBy(x => x.Key).Select(x => x.Key + ":" + x.Value)));
                TemaJanela.Aplicar(TemaJanela.Classico); await Task.Delay(300); await Ocioso();
                // ida e volta: a Streak do Classico depois dos 3 Flyrie, pra comparar com a do comeco (0 px)
                if (w.FindName("StreakTab") is RadioButton rs) { rs.IsChecked = true; await Task.Delay(450); await Ocioso(); Foto(w, Path.Combine(fotoPasta, "ClassicoVolta_StreakTab.png")); }
                L.Add("volta\t" + TemaJanela.Atual);
            }
            catch (Exception ex) { L.Add("ERRO\t" + ex.GetType().Name + "\t" + ex.Message.Replace('\n', ' ')); }
            L.Add("fim"); C.Add("fim");
            File.WriteAllLines(Path.Combine(fotoPasta, "fotos.txt"), L, new UTF8Encoding(false));
            File.WriteAllLines(Path.Combine(fotoPasta, "cortes.txt"), C, new UTF8Encoding(false));
            Application.Current.Shutdown(0);
        }
        // TEXTO CORTADO. Para cada TextBlock e cada TextoEspacado visivel da janela (o conteudo de botao, item de
        // menu e combo vira um desses), compara o tamanho que o texto PEDE (FormattedText com a letra, o peso, o tamanho, o modo
        // de texto e o pixelsPerDip do elemento; com quebra de linha, medido na largura dele) com o pedaco que SOBRA visivel:
        // a caixa do proprio elemento (o corte com "..." do TextTrimming) cruzada com o recorte (VisualTreeHelper.GetClip: layout,
        // Clip e ClipToBounds) de cada ancestral ate a raiz, tudo levado pra coordenada da raiz. Folga < -0,5 DIP = corte.
        // Vertical: igual, mas o recorte do ScrollContentPresenter nao conta (rolar nao e cortar) e texto todo fora dele e pulado.
        // Linhas: "texto" (cada um medido) e "corte" (os que passam), com tema, aba, tipo, dono, texto, pede, sobra e as folgas.
        const double TOL = 0.5;
        static readonly List<string> Extras = new List<string>(); // fonte, espaco e cor do ultimo MedirUm
        static string Cor(object o) => o is SolidColorBrush s ? s.Color.ToString() : o == null ? "SEM" : o.GetType().Name;
        static string TintaDoSetter()
        {
            if (!(Application.Current.TryFindResource("ButtonStyle") is Style st)) return "SEM_ESTILO";
            for (var s = st; s != null; s = s.BasedOn)
                foreach (var x in s.Setters.OfType<Setter>()) if (x.Property == Control.ForegroundProperty) return x.Value is DynamicResourceExtension d ? "dinamico:" + d.ResourceKey : Cor(x.Value);
            return "SEM_SETTER";
        }
        static IEnumerable<DependencyObject> Arvore(DependencyObject d)
        {
            int n = VisualTreeHelper.GetChildrenCount(d);
            for (int i = 0; i < n; i++) { var c = VisualTreeHelper.GetChild(d, i); yield return c; foreach (var x in Arvore(c)) yield return x; }
        }
        static string Dono(FrameworkElement e)
        {
            string tp = e.TemplatedParent?.GetType().Name ?? "";
            for (DependencyObject v = e; v != null; v = VisualTreeHelper.GetParent(v))
                if (v is FrameworkElement f && !string.IsNullOrEmpty(f.Name)) return f.Name + "/" + tp;
            return "?/" + tp;
        }
        static string Limpo(string s) => s.Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');
        // Devolve a folga horizontal (DIP) do elemento de texto, ou NaN quando nao e texto medivel
        static double MedirUm(FrameworkElement raiz, DependencyObject d, out string linha)
        {
            linha = null; string texto, tipo; double pedeW, pedeH, x0; FrameworkElement fe;
            if (d is TextBlock tb)
            {
                texto = tb.Text; fe = tb; tipo = "TextBlock";
                if (string.IsNullOrWhiteSpace(texto)) return double.NaN;
                var ft = new FormattedText(texto, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, null,
                    TextOptions.GetTextFormattingMode(tb), VisualTreeHelper.GetDpi(tb).PixelsPerDip);
                double padW = tb.Padding.Left + tb.Padding.Right;
                if (tb.TextWrapping != TextWrapping.NoWrap) { ft.MaxTextWidth = Math.Max(1, tb.ActualWidth - padW); tipo = "TextBlockQuebra"; }
                if (tb.LineHeight > 0 && !double.IsNaN(tb.LineHeight)) ft.LineHeight = tb.LineHeight;
                pedeW = ft.Width + padW; pedeH = ft.Height + tb.Padding.Top + tb.Padding.Bottom;
                x0 = tb.TextAlignment == TextAlignment.Center ? (tb.ActualWidth - pedeW) / 2 : tb.TextAlignment == TextAlignment.Right ? tb.ActualWidth - pedeW : 0;
            }
            else if (d is TextoEspacado te)
            {
                texto = te.Text; fe = te; tipo = "TextoEspacado";
                if (string.IsNullOrWhiteSpace(texto)) return double.NaN;
                pedeW = te.LarguraDesenhada; pedeH = te.AlturaDesenhada; x0 = 0; tipo = "TextoEspacado" + (te.Escala < 1 ? "@" + te.Escala.ToString("F2", CultureInfo.InvariantCulture) : "");
            }
            else return double.NaN;
            if (!fe.IsVisible || fe.ActualWidth <= 0 || fe.ActualHeight <= 0) return double.NaN;
            for (DependencyObject v = fe; v != null; v = VisualTreeHelper.GetParent(v)) { if (v is UIElement u && u.Opacity <= 0) return double.NaN; if (v == raiz) break; }
            Rect txt = fe.TransformToAncestor(raiz).TransformBounds(new Rect(x0, 0, pedeW, pedeH));
            // a caixa do proprio elemento conta (TextTrimming corta dentro dela)
            Rect caixa = fe.TransformToAncestor(raiz).TransformBounds(new Rect(0, 0, fe.ActualWidth, Math.Max(fe.ActualHeight, pedeH)));
            double l = caixa.Left, r = caixa.Right, t = double.NegativeInfinity, b = double.PositiveInfinity; bool fora = false;
            for (DependencyObject v = fe; v != null; v = VisualTreeHelper.GetParent(v))
            {
                if (v is Visual vis)
                {
                    var g = VisualTreeHelper.GetClip(vis);
                    if (g != null && !g.Bounds.IsEmpty)
                    {
                        Rect cr = vis == raiz ? g.Bounds : vis.TransformToAncestor(raiz).TransformBounds(g.Bounds);
                        l = Math.Max(l, cr.Left); r = Math.Min(r, cr.Right);
                        if (v is ScrollContentPresenter) { if (txt.Bottom <= cr.Top || txt.Top >= cr.Bottom) fora = true; }
                        else { t = Math.Max(t, cr.Top); b = Math.Min(b, cr.Bottom); }
                    }
                }
                if (v == raiz) break;
            }
            l = Math.Max(l, 0); r = Math.Min(r, raiz.ActualWidth);
            double fh = Math.Min(txt.Left - l, r - txt.Right);
            double fv = fora ? 0 : Math.Min(txt.Top - t, b - txt.Bottom);
            if (double.IsInfinity(fv)) fv = 999;
            string s = Limpo(texto); if (s.Length > 60) s = s.Substring(0, 60);
            bool corta = fh < -TOL || fv < -TOL;
            linha = (corta ? "corte" : "texto") + "\t" + tipo + "\t" + Dono(fe) + "\t" + s + "\tpede=" + txt.Width.ToString("F1", CultureInfo.InvariantCulture)
                + "\tsobra=" + Math.Max(0, r - l).ToString("F1", CultureInfo.InvariantCulture) + "\tfh=" + fh.ToString("F1", CultureInfo.InvariantCulture)
                + "\tfv=" + fv.ToString("F1", CultureInfo.InvariantCulture) + (fora ? "\trolado" : "");
            // linhas a mais (o conferir_cortes so le texto/corte/aba/mutante, entao estas nao mexem no que ja existia):
            // "fonte" = o ARQUIVO que o WPF escolheu e o StyleSimulations (T3: negrito falso quando o -Bold.ttf falta);
            // "espaco" = o espacamento do tema e o desenhado (C6: o valor aplicado, que o ajuste de caber esconde do C3);
            // "cor" = a cor da letra (com a opacidade dos pais) e a caixa visivel na coordenada da foto (T4a: contraste na foto)
            Extras.Clear();
            var ff = fe is TextBlock tb3 ? tb3.FontFamily : ((TextoEspacado)fe).FontFamily;
            var fst = fe is TextBlock tb4 ? tb4.FontStyle : ((TextoEspacado)fe).FontStyle;
            var fw = fe is TextBlock tb5 ? tb5.FontWeight : ((TextoEspacado)fe).FontWeight;
            var fsz = fe is TextBlock tb6 ? tb6.FontSize : ((TextoEspacado)fe).FontSize;
            string arqF = "?", simF = "?";
            if (new Typeface(ff, fst, fw, FontStretches.Normal).TryGetGlyphTypeface(out var gt))
            { var u = gt.FontUri.ToString(); arqF = u.Substring(u.LastIndexOf('/') + 1); simF = gt.StyleSimulations.ToString(); }
            string peca = fe.Name == "PaginaTituloEsp" ? "Titulo" : "";
            for (DependencyObject v = VisualTreeHelper.GetParent(fe); v != null && peca == ""; v = VisualTreeHelper.GetParent(v))
            { if (v is System.Windows.Controls.Primitives.ButtonBase bb) peca = bb.GetType().Name; if (v == raiz) break; }
            if (peca == "") peca = "-";
            string dn = Dono(fe);
            Extras.Add("fonte\t" + tipo + "\t" + dn + "\t" + s + "\tfamilia=" + ff.Source + "\tpeso=" + fw + "\tarquivo=" + arqF + "\tsim=" + simF + "\tpeca=" + peca);
            if (fe is TextoEspacado te2)
                Extras.Add("espaco\t" + dn + "\t" + s + "\tpeca=" + peca + "\tesp_tema=" + te2.Espacamento.ToString("0.###", CultureInfo.InvariantCulture)
                    + "\tesp_usado=" + te2.EspUsado.ToString("0.###", CultureInfo.InvariantCulture) + "\tescala=" + te2.Escala.ToString("0.###", CultureInfo.InvariantCulture)
                    + "\tletras=" + Limpo(te2.Text).Length);
            var fg = (fe is TextBlock tb7 ? tb7.Foreground : ((TextoEspacado)fe).Foreground) as SolidColorBrush;
            string fgs = "?";
            if (fg != null)
            {
                double op = fg.Opacity;
                for (DependencyObject v = fe; v != null; v = VisualTreeHelper.GetParent(v)) { if (v is UIElement u2) op *= u2.Opacity; if (v == raiz) break; }
                fgs = "#" + ((byte)Math.Round(fg.Color.A * op)).ToString("X2") + fg.Color.R.ToString("X2") + fg.Color.G.ToString("X2") + fg.Color.B.ToString("X2");
            }
            double bx0 = Math.Max(txt.Left, l), bx1 = Math.Min(txt.Right, r), by0 = Math.Max(txt.Top, Math.Max(t, 0)), by1 = Math.Min(txt.Bottom, Math.Min(b, raiz.ActualHeight));
            if (!fora && bx1 > bx0 && by1 > by0)
                Extras.Add("cor\t" + tipo + "\t" + dn + "\t" + s + "\tfg=" + fgs + "\tcaixa=" + string.Join(",", new[] { bx0, by0, bx1, by1 }.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))
                    + "\ttam=" + fsz.ToString("0.#", CultureInfo.InvariantCulture) + "\tpeso=" + fw + "\tpeca=" + peca + "\tativo=" + fe.IsEnabled);
            return fh;
        }
        static void Cortes(Window w, string tema, string aba, List<string> C)
        {
            var raiz = (FrameworkElement)w.Content; raiz.UpdateLayout(); int n = 0, k = 0;
            foreach (var d in Arvore(raiz))
            {
                if (double.IsNaN(MedirUm(raiz, d, out var linha)) || linha == null) continue;
                n++; if (linha.StartsWith("corte")) k++;
                C.Add(linha.Substring(0, 5) + "\t" + tema + "\t" + aba + linha.Substring(5));
                foreach (var x in Extras) { int p = x.IndexOf('\t'); C.Add(x.Substring(0, p) + "\t" + tema + "\t" + aba + x.Substring(p)); }
            }
            C.Add("aba\t" + tema + "\t" + aba + "\tmedidos=" + n + "\tcortes=" + k);
        }
        // T4b (so teste): ICONE dentro de botao (Image de um tom so, ou Path). Grava a cor do icone (a media dos pixels opacos do
        // bitmap, ou o Fill solido), com a opacidade dos pais, e a caixa visivel dele na coordenada da foto. Image de muitas cores
        // ou sem transparencia (retrato) vai como "icone_foto", fora da regra de contraste. O conferir_contraste le as linhas "icone"
        static void Icones(Window w, string tema, string aba, List<string> C)
        {
            var raiz = (FrameworkElement)w.Content; raiz.UpdateLayout();
            foreach (var d in Arvore(raiz))
            {
                if (!(d is Image || d is System.Windows.Shapes.Path)) continue;
                var fe = (FrameworkElement)d;
                if (!fe.IsVisible || fe.ActualWidth <= 0 || fe.ActualHeight <= 0) continue;
                System.Windows.Controls.Primitives.ButtonBase bb = null; double op = 1;
                for (DependencyObject v = fe; v != null; v = VisualTreeHelper.GetParent(v))
                { if (v is UIElement u) op *= u.Opacity; if (bb == null) bb = v as System.Windows.Controls.Primitives.ButtonBase; if (v == raiz) break; }
                if (bb == null || op <= 0 || !Visivel(fe, raiz, out Rect ci)) continue;
                string tipo = "icone", cor = "?", fonte = fe.Name;
                if (fe is Image im)
                {
                    if (!(im.Source is BitmapSource bs)) continue;
                    var cv = new FormatConvertedBitmap(bs, PixelFormats.Bgra32, null, 0); int W = cv.PixelWidth, H = cv.PixelHeight;
                    var px = new byte[W * H * 4]; cv.CopyPixels(px, W * 4, 0);
                    double sr = 0, sg = 0, sb = 0, sl = 0, sl2 = 0; int nOp = 0, nTr = 0;
                    for (int i = 0; i < px.Length; i += 4)
                    {
                        if (px[i + 3] < 32) nTr++;
                        if (px[i + 3] < 128) continue;
                        nOp++; sb += px[i]; sg += px[i + 1]; sr += px[i + 2];
                        double l = 0.2126 * px[i + 2] + 0.7152 * px[i + 1] + 0.0722 * px[i]; sl += l; sl2 += l * l;
                    }
                    if (nOp == 0) continue;
                    double dp = Math.Sqrt(Math.Max(0, sl2 / nOp - (sl / nOp) * (sl / nOp)));
                    if ((double)nTr / (W * H) < 0.2 || dp >= 30) tipo = "icone_foto";
                    cor = "#" + ((byte)Math.Round(255 * op)).ToString("X2") + ((byte)Math.Round(sr / nOp)).ToString("X2") + ((byte)Math.Round(sg / nOp)).ToString("X2") + ((byte)Math.Round(sb / nOp)).ToString("X2");
                    var u0 = (bs as BitmapImage)?.UriSource?.ToString() ?? bs.ToString(); fonte += "|" + u0.Substring(u0.LastIndexOf('/') + 1);
                }
                else
                {
                    var p = (System.Windows.Shapes.Path)fe;
                    var br = (p.Fill as SolidColorBrush) ?? (p.Stroke as SolidColorBrush);
                    if (br != null) { double o2 = op * br.Opacity; cor = "#" + ((byte)Math.Round(br.Color.A * o2)).ToString("X2") + br.Color.R.ToString("X2") + br.Color.G.ToString("X2") + br.Color.B.ToString("X2"); }
                    fonte += "|Path";
                }
                C.Add(tipo + "\t" + tema + "\t" + aba + "\t" + fe.GetType().Name + "\t" + (string.IsNullOrEmpty(bb.Name) ? Dono(bb) : bb.Name) + "\tfg=" + cor
                    + "\tcaixa=" + string.Join(",", new[] { ci.Left, ci.Top, ci.Right, ci.Bottom }.Select(x => x.ToString("F1", CultureInfo.InvariantCulture)))
                    + "\tpeca=" + bb.GetType().Name + "\tativo=" + fe.IsEnabled + "\tfonte=" + Limpo(fonte));
            }
        }
        // a caixa do elemento na coordenada da raiz, cortada pelos clips dos pais (vazia = fora da vista, ex.: rolado pra fora)
        static bool Visivel(FrameworkElement fe, FrameworkElement raiz, out Rect r)
        {
            r = fe.TransformToAncestor(raiz).TransformBounds(new Rect(0, 0, fe.ActualWidth, fe.ActualHeight));
            for (DependencyObject v = fe; v != null; v = VisualTreeHelper.GetParent(v))
            {
                if (v is Visual vis)
                {
                    var g = VisualTreeHelper.GetClip(vis);
                    if (g != null && !g.Bounds.IsEmpty) r.Intersect(vis == raiz ? g.Bounds : vis.TransformToAncestor(raiz).TransformBounds(g.Bounds));
                }
                if (r.IsEmpty) return false;
                if (v == raiz) break;
            }
            r.Intersect(new Rect(0, 0, raiz.ActualWidth, raiz.ActualHeight));
            return !r.IsEmpty && r.Width >= 1 && r.Height >= 1;
        }
        // Mutante do --mut-corte: o botao "Set" da Streak (Width 56 no XAML) estreita ate o 1o corte medido
        static void Mutante(Window w, List<string> C)
        {
            var raiz = (FrameworkElement)w.Content; raiz.UpdateLayout();
            foreach (var d in Arvore(raiz))
            {
                if (!(d is TextBlock fe) || fe.Text != "Set") continue;
                Button bt = null; for (DependencyObject v = fe; v != null && bt == null; v = VisualTreeHelper.GetParent(v)) bt = v as Button;
                if (bt == null) continue;
                double fh0 = MedirUm(raiz, d, out _); if (double.IsNaN(fh0)) continue;
                // estreita de 1 em 1 DIP ate o 1o corte medido: o mutante fica na beira, o mais dificil de pegar
                double w0 = bt.ActualWidth, fh = fh0; int passos = 0;
                while (fh >= -TOL && passos < 80) { bt.Width = bt.ActualWidth - 1; raiz.UpdateLayout(); fh = MedirUm(raiz, d, out _); passos++; }
                C.Add("mutante\tSet\tlargura " + w0.ToString("F1", CultureInfo.InvariantCulture) + " -> " + bt.ActualWidth.ToString("F1", CultureInfo.InvariantCulture)
                    + "\tfolga " + fh0.ToString("F1", CultureInfo.InvariantCulture) + " -> " + fh.ToString("F1", CultureInfo.InvariantCulture) + "\tpassos=" + passos);
                return;
            }
            C.Add("mutante\tSet\tNAO ACHADO");
        }
        static async void Escolher()
        {
            var L = new List<string>();
            try
            {
                var w = Application.Current.MainWindow;
                L.Add("antes\t" + TemaJanela.Atual + "\tvalor=" + Settings.Default.TemaJanela);
                if (w.FindName("SettingsTab") is RadioButton rb) { rb.IsChecked = true; await Task.Delay(450); await Ocioso(); }
                var cb = Arvore((DependencyObject)w.Content).OfType<ComboBox>().FirstOrDefault(c => c.Name == "TemaComboBox");
                if (cb == null) L.Add("ERRO\tsem TemaComboBox");
                else
                {
                    L.Add("itens\t" + string.Join("|", cb.Items.Cast<object>()) + "\tescolhido=" + cb.SelectedIndex);
                    cb.SelectedIndex = Array.IndexOf(TemaJanela.Todos, escolherTema);
                    await Task.Delay(500); await Ocioso();
                    L.Add("depois\t" + TemaJanela.Atual + "\tvalor=" + Settings.Default.TemaJanela + "\tescolhido=" + cb.SelectedIndex + "\ttexto=" + cb.SelectedItem);
                }
                string cfg; try { cfg = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath; } catch (Exception ex) { cfg = "?" + ex.Message; }
                L.Add("cfg\t" + cfg);
            }
            catch (Exception ex) { L.Add("ERRO\t" + ex.GetType().Name + "\t" + ex.Message.Replace('\n', ' ')); }
            L.Add("fim");
            File.WriteAllLines(escolherArq, L, new UTF8Encoding(false));
            Application.Current.Shutdown(0);
        }
        class PorReferencia : IEqualityComparer<object>
        {
            public new bool Equals(object a, object b) => ReferenceEquals(a, b);
            public int GetHashCode(object o) => System.Runtime.CompilerServices.RuntimeHelpers.GetHashCode(o);
        }

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-tema");
            if (i >= 0 && i + 1 < args.Length) diagArq = args[i + 1];
            diagJanela = Array.IndexOf(args, "--diag-tema-janela") >= 0;
            int f = Array.IndexOf(args, "--foto-temas");
            if (f >= 0 && f + 1 < args.Length) fotoPasta = args[f + 1];
            int c = Array.IndexOf(args, "--cortes");
            if (c >= 0 && c + 1 < args.Length) { fotoPasta = args[c + 1]; soCortes = true; }
            mutCorte = Array.IndexOf(args, "--mut-corte") >= 0;
            MutSeletor = Array.IndexOf(args, "--mut-seletor") >= 0;
            int k = Array.IndexOf(args, "--tema-escolher");
            if (k >= 0 && k + 2 < args.Length) { escolherTema = args[k + 1]; escolherArq = args[k + 2]; }
        }

        // Chamado no FinishLoading logo depois de aplicar o tema. Devolve true quando o app deve fechar ja (sem a janela)
        public static bool DepoisDoTema()
        {
            if (diagArq == null) return false;
            string cfg; try { cfg = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath; } catch (Exception ex) { cfg = "?" + ex.Message; }
            var L = new List<string>
            {
                "cfg\t" + cfg,
                "valor\t" + Settings.Default.TemaJanela,
                "atual\t" + TemaJanela.Atual,
                "estilo\t" + Settings.Default.EstiloOverlay,
                "idioma\t" + Settings.Default.NomeKillerIdioma,
                "dicionarios\t" + string.Join("|", Application.Current.Resources.MergedDictionaries.Select(d => d.Source?.OriginalString ?? "?")),
            };
            if (!diagJanela) L.Add("fim");
            File.WriteAllLines(diagArq, L, new UTF8Encoding(false));
            return !diagJanela;
        }

        public static void JanelaPronta()
        {
            if (escolherArq != null && !fotosComecou) { fotosComecou = true; Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(Escolher)); return; }
            if (fotoPasta != null && !fotosComecou) { fotosComecou = true; Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(FotosDosTemas)); return; }
            if (diagArq == null || !diagJanela) return;
            Application.Current.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, new Action(() =>
            {
                File.AppendAllText(diagArq, "fim\r\n", new UTF8Encoding(false));
                Application.Current.Shutdown(0);
            }));
        }
    }
}
