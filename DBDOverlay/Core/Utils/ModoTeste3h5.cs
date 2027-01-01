using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Modo de teste da etapa 3h-5 (fila de pedidos: logica, gravar/reabrir, texto estragado, barra, aba e os 2 atalhos).
    // Como os outros: sem Mutex, sem OCR, sem gravar configuracao (SemGravar; rodar numa copia do exe).
    //   --teste-3h5 <pasta retratos> <pasta saida>   grava <saida>\3h5.txt (linhas "chave valor") e os prints da barra e da aba
    public static class ModoTeste3h5
    {
        // O exemplo do print de referencia: Freddy 645/673, Legion 45/90, Clown 15/34, Pyramid Head 2/32, Blight 132/240
        public static readonly (string slug, int feitos, int total)[] Exemplo =
        {
            ("the-nightmare", 645, 673), ("the-legion", 45, 90), ("the-clown", 15, 34), ("the-executioner", 2, 32), ("the-blight", 132, 240),
        };

        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h5");
            if (i < 0) return false;
            FilaController.SemGravar = true;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var o = new StringBuilder();
            try { Rodar(args[i + 1], args[i + 2], o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append('\n'); }
            Directory.CreateDirectory(args[i + 2]);
            File.WriteAllText(Path.Combine(args[i + 2], "3h5.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static void L(StringBuilder o, string chave, object valor) => o.Append(chave).Append(' ').Append(valor).Append('\n');

        private static FilaPedidos DoExemplo()
        {
            var f = new FilaPedidos();
            foreach (var (slug, feitos, total) in Exemplo) { f.Adicionar(slug, total); f.Definir(slug, total.ToString(), feitos.ToString()); }
            return f;
        }

        private static string Estado(FilaPedidos f) => f.Escrever() + " | " + f.NaFila;

        private static void Rodar(string pasta, string saida, StringBuilder o)
        {
            Directory.CreateDirectory(saida);
            var s = Settings.Default;
            s.RetratosPasta = pasta;
            s.RetratoKiller = string.Empty;

            // ---------- texto estragado no caminho real do app (o controller carrega da configuracao) ----------
            s.FilaPedidos = "lixo;;=;the-nurse=2/5;the-nurse=9/9;x=1/2;the-wraith=abc/3;\u0000ÿ;the-hag=7/3;the-pig=1/0;the-oni=1/99999999999";
            var c = FilaController.Instance;
            L(o, "carregou_estragado", Estado(c.Fila));

            // ---------- logica ----------
            var f = DoExemplo();
            L(o, "soma_exemplo", f.NaFila);
            L(o, "exemplo", f.Escrever());
            L(o, "barra_exemplo", string.Join(",", f.NaBarra.Select(p => p.Slug)));

            var g = new FilaPedidos();
            g.Adicionar("the-nurse", 3);
            L(o, "mais_3x", $"{g.Mais("the-nurse")} {g.Mais("the-nurse")} {g.Mais("the-nurse")} {g.De("the-nurse").Feitos}");
            L(o, "mais_no_total", $"{g.Mais("the-nurse")} {g.De("the-nurse").Feitos}/{g.De("the-nurse").Total}");
            L(o, "concluido_na_barra", $"{g.De("the-nurse").Concluido} {g.NaBarra.Count} {g.Itens.Count} {g.NaFila}");
            L(o, "menos_3x", $"{g.Menos("the-nurse")} {g.Menos("the-nurse")} {g.Menos("the-nurse")} {g.De("the-nurse").Feitos}");
            L(o, "menos_em_zero", $"{g.Menos("the-nurse")} {g.De("the-nurse").Feitos}");
            L(o, "mais_fora_da_fila", $"{g.Mais("the-trapper")} {g.Menos("the-trapper")} {Estado(g)}");
            L(o, "somar_existente", $"{g.Adicionar("the-nurse", 4)} {g.De("the-nurse").Total} {g.Itens.Count}");
            L(o, "adicionar_invalido", $"{g.Adicionar("the-nurse", 0)} {g.Adicionar("nao-existe", 2)} {g.Adicionar("the-nurse", 100000)} {Estado(g)}");
            var antes = Estado(g);
            var erros = new[] { ("7", "8"), ("0", "0"), ("abc", "1"), ("5", "-1"), ("", "1"), ("100000", "1") }
                .Select(x => g.Definir("the-nurse", x.Item1, x.Item2) == null ? "aceitou" : "recusou");
            L(o, "definir_invalidos", $"{string.Join(",", erros)} {Estado(g) == antes}");
            L(o, "definir_valido", $"{g.Definir("the-nurse", " 10 ", "10") == null} {Estado(g)}");

            // concluido sai da barra e fica na lista; -1 traz de volta
            f.Definir("the-legion", "90", "90");
            L(o, "legion_concluido", $"{f.De("the-legion").Concluido} {f.NaBarra.Any(p => p.Slug == "the-legion")} {f.Itens.Count} {f.NaFila}");
            f.Menos("the-legion");
            L(o, "legion_menos", $"{f.NaBarra.Any(p => p.Slug == "the-legion")} {f.NaFila}");
            f.Mais("the-legion");
            L(o, "limpar_concluidos", $"{f.LimparConcluidos()} {f.Itens.Count} {f.NaFila}");

            // gravar e reabrir (arquivo de verdade)
            var h = DoExemplo();
            var arq = Path.Combine(saida, "fila_salva.txt");
            File.WriteAllText(arq, h.Escrever(), new UTF8Encoding(false));
            var r = FilaPedidos.Ler(File.ReadAllText(arq));
            L(o, "reabrir", $"{r.Escrever() == h.Escrever()} {r.NaFila} {string.Join(",", r.Itens.Select(p => p.Slug))}");

            // arquivo estragado: bytes soltos, texto cortado no meio, vazio, null
            var lixo = Path.Combine(saida, "fila_estragada.bin");
            var rnd = new Random(35); var bytes = new byte[4096]; rnd.NextBytes(bytes);
            File.WriteAllBytes(lixo, bytes);
            var casos = new[] { File.ReadAllText(lixo), h.Escrever().Substring(0, 40), "", null, new string(';', 5000), "the-nurse=1/2/3;the-nurse==1/2" };
            L(o, "estragados", string.Join(",", casos.Select(x => { try { return FilaPedidos.Ler(x).Itens.Count.ToString(); } catch (Exception e) { return "EXC:" + e.GetType().Name; } })));

            // ---------- barra ----------
            var achar = (Func<Killer, string>)(k => Killers.ProcurarRetrato(pasta, k));
            var jan = new FilaOverlayWindow(false);
            Barra(o, jan, DoExemplo(), achar, saida, "barra_5");
            var com12 = new FilaPedidos();
            foreach (var k in Killers.Todos.Take(12)) { com12.Adicionar(k.Slug, 10 + k.Numero); com12.Definir(k.Slug, (10 + k.Numero).ToString(), k.Numero.ToString()); }
            Barra(o, jan, com12, achar, saida, "barra_12");
            var leg = DoExemplo(); leg.Definir("the-legion", "90", "90");
            Barra(o, jan, leg, achar, saida, "barra_5_legion_concluido");
            var faltando = Path.Combine(saida, "retratos_vazio");
            Directory.CreateDirectory(faltando);
            Barra(o, jan, DoExemplo(), k => Killers.ProcurarRetrato(faltando, k), saida, "barra_5_sem_retrato");
            Barra(o, jan, new FilaPedidos(), achar, saida, "barra_vazia");

            // ---------- aba ----------
            c.Limpar(() => true);
            var aba = new StreakTabView();
            var caixa = Mostrar(aba, 488, 2400);
            aba.EscolherNaFila(string.Empty); // 3h-10b (item 5): a fila tem killer proprio, separado do RetratoKiller do streak
            aba.FilaQuantidadeTextBox.Text = "3"; aba.FilaAdicionar_Click(null, null);
            L(o, "aba_sem_killer", $"[{aba.FilaAvisoTextBlock.Text}] {c.Fila.Itens.Count}");
            aba.EscolherNaFila("the-nurse");
            aba.FilaQuantidadeTextBox.Text = "3"; aba.FilaAdicionar_Click(null, null);
            aba.FilaQuantidadeTextBox.Text = "2"; aba.FilaAdicionar_Click(null, null);
            L(o, "aba_adicionar_somar", $"{Estado(c.Fila)} {aba.FilaLinhas.Count}");
            aba.FilaQuantidadeTextBox.Text = "0"; aba.FilaAdicionar_Click(null, null);
            L(o, "aba_qtd_zero", $"[{aba.FilaAvisoTextBlock.Text != string.Empty}] {Estado(c.Fila)}");
            aba.EscolherNaFila("the-trapper");
            aba.FilaQuantidadeTextBox.Text = "4"; aba.FilaAdicionar_Click(null, null);
            L(o, "aba_dois", $"{Estado(c.Fila)} {aba.FilaLinhas.Count}");
            var feitosNurse = Campo(aba, "the-nurse", "Fila_feitos");
            feitosNurse.Text = "9"; aba.GravarLinha("the-nurse", feitosNurse);
            L(o, "aba_feitos_passa", $"[{aba.FilaAvisoTextBlock.Text != string.Empty}] {Estado(c.Fila)}");
            feitosNurse = Campo(aba, "the-nurse", "Fila_feitos");
            feitosNurse.Text = "5"; aba.GravarLinha("the-nurse", feitosNurse);
            L(o, "aba_feitos_ok", $"{Estado(c.Fila)} {Texto(aba, "the-nurse")}");
            Salvar(caixa, Path.Combine(saida, "aba_fila.png"));
            // 3h-10a3: a linha ganhou "-" e "+" com a mesma Tag (3h-10a, item 6); o 1o botao com a Tag deixou de ser o x.
            // Acha o x pelo que ele e (Content "×" + Tag), e loga o que a busca antiga (1o pela Tag) pegaria, como prova.
            var linhaTrapper = aba.FilaLinhas.First(x => (string)x.Tag == "the-trapper");
            var antigo = Filhos<Button>(linhaTrapper).First(b => (string)b.Tag == "the-trapper");
            var xs = Filhos<Button>(linhaTrapper).Where(b => (string)b.Tag == "the-trapper" && b.Content as string == "×").ToList();
            L(o, "aba_remover_botao", $"antigo=[{antigo.Name}|{antigo.Content}] x={xs.Count} [{(xs.Count > 0 ? xs[0].Content : "-")}|{(xs.Count > 0 ? xs[0].ToolTip : "-")}]");
            var rem = xs.Single();
            rem.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)); Bombear(30);
            L(o, "aba_remover", $"{Estado(c.Fila)} {aba.FilaLinhas.Count}");
            var confirmarReal = FilaController.ConfirmarLimpar;
            int perguntas = 0; bool resposta = false;
            FilaController.ConfirmarLimpar = () => { perguntas++; return resposta; };
            aba.FilaLimparTudo_Click(null, null);
            L(o, "aba_limpar_nao", $"{perguntas} {c.Fila.Itens.Count}");
            resposta = true; aba.FilaLimparTudo_Click(null, null);
            L(o, "aba_limpar_sim", $"{perguntas} {c.Fila.Itens.Count} {aba.FilaLinhas.Count} {aba.FilaVaziaTextBlock.Visibility}");
            FilaController.ConfirmarLimpar = confirmarReal;

            // ---------- atalhos ----------
            var nomes = new[] { "FilaMais", "FilaMenos" };
            uint Mod(string n) => (uint)s[n + "Modificador"];
            uint Tec(string n) => (uint)s[n + "Tecla"];
            L(o, "padrao", string.Join(" ", nomes.Select(n => $"{n}={Mod(n)}+{Tec(n)}")));
            var todos = new[] { ("Read", s.ReadModifier, s.ReadKey), ("NextMap", s.NextMapModifier, s.NextMapKey), ("PreviousMap", s.PreviousMapModifier, s.PreviousMapKey),
                ("CreateScreenshots", s.CreateScreenshotsModifier, s.CreateScreenshotsKey) }.Select(x => $"{x.Item1}={x.Item2}+{x.Item3}")
                .Concat(new[] { "DueloAvancar", "DueloZerar", "StreakVenci", "StreakPerdi", "RetratoProximo", "RetratoAnterior", "StreakMais", "StreakMenos",
                    "StreakReset", "StreakSet", "StreakZerarRecorde" }.Select(n => $"{n}={s[n + "Modificador"]}+{s[n + "Tecla"]}"));
            L(o, "padrao_outros", string.Join(" ", todos));
            string Livres() => string.Join(" ", nomes.Select(n => Livre(Mod(n), Tec(n))));
            void Mandar(HotKeyType id, string n) { PostMessage(KeyboardHook.Instance.JanelaDosAtalhos, WM_HOTKEY, (IntPtr)(int)id, (IntPtr)(int)((Tec(n) << 16) | Mod(n))); Bombear(300); }
            L(o, "livre_antes", Livres());
            HotKeysController.RegisterAllHotKeys();
            L(o, "livre_depois_de_registrar", Livres());
            c.Adicionar("the-nurse", 2);
            s.RetratoKiller = "the-nurse";
            Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais", Estado(c.Fila));
            Mandar(HotKeyType.FilaMais, "FilaMais"); Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais_no_total", Estado(c.Fila));
            Mandar(HotKeyType.FilaMenos, "FilaMenos"); L(o, "atalho_menos", Estado(c.Fila));
            Mandar(HotKeyType.FilaMenos, "FilaMenos"); Mandar(HotKeyType.FilaMenos, "FilaMenos"); L(o, "atalho_menos_em_zero", Estado(c.Fila));
            // 3h-11: alvo do atalho = killer do streak se esta na fila; senao o escolhido na grade da fila; senao o 1o que falta; fila vazia, nada
            c.Adicionar("the-hag", 3);
            s.RetratoKiller = "the-trapper"; FilaController.EscolhidoNaFila = "the-hag";
            Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais_fora_escolhido", Estado(c.Fila));
            s.RetratoKiller = "the-trapper"; FilaController.EscolhidoNaFila = "the-wraith"; // escolhido que nao esta na fila nao conta
            Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais_fora", Estado(c.Fila));
            s.RetratoKiller = "the-hag"; FilaController.EscolhidoNaFila = "the-nurse"; // o do streak na fila ganha do escolhido
            Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais_streak_ganha", Estado(c.Fila));
            s.RetratoKiller = string.Empty; FilaController.EscolhidoNaFila = string.Empty;
            Mandar(HotKeyType.FilaMais, "FilaMais"); L(o, "atalho_mais_sem_killer", Estado(c.Fila));
            c.Limpar(() => true);
            s.RetratoKiller = "the-nurse"; FilaController.EscolhidoNaFila = "the-nurse";
            Mandar(HotKeyType.FilaMais, "FilaMais"); Mandar(HotKeyType.FilaMenos, "FilaMenos"); L(o, "atalho_fila_vazia", Estado(c.Fila));
            FilaController.EscolhidoNaFila = string.Empty;
            HotKeysController.UnregisterAllHotKeys();
            L(o, "livre_depois_de_soltar", Livres());
            L(o, "FIM", "ok");
        }

        // A barra sobre fundo escuro (o print) e os numeros que o medidor confere
        private static void Barra(StringBuilder o, FilaOverlayWindow jan, FilaPedidos f, Func<Killer, string> achar, string saida, string nome)
        {
            var b = jan.Pintar(f, achar);
            var fundo = new Border { Width = BarraFila.LarguraMaxima + 40, Height = 80, Background = new SolidColorBrush(Color.FromRgb(0x1A, 0x1E, 0x22)) };
            (b.Parent as Decorator).Child = null;
            fundo.Child = b; b.Margin = new Thickness(20, 0, 20, 22); b.HorizontalAlignment = HorizontalAlignment.Left;
            fundo.Measure(new Size(fundo.Width, fundo.Height)); fundo.Arrange(new Rect(0, 0, fundo.Width, fundo.Height)); fundo.UpdateLayout();
            Bombear(30);
            Salvar(fundo, Path.Combine(saida, nome + ".png"));
            string Px(Border e, double fx) { var p = e.TransformToAncestor(fundo).Transform(new Point(e.ActualWidth * fx, 0)); return $"{(int)Math.Round(p.X)},{(int)Math.Round(p.Y)}"; }
            var mais = b.PilulaMais == null ? "-" : string.Join(" ", Filhos<TextBlock>(b.PilulaMais).Select(t => t.Text));
            L(o, nome, $"fila={string.Join("", Filhos<TextBlock>(b.PilulaFila).Select(t => t.Text))} visiveis={b.Visiveis} escondidos={b.Escondidos} mais={mais} " +
                       $"largura={b.ActualWidth:0} pilulas={string.Join(",", b.Pilulas.Select(p => (string)p.Tag))}");
            L(o, nome + "_textos", string.Join("|", b.Pilulas.Select(p => string.Join("", Filhos<TextBlock>(p).Select(t => t.Text)))));
            L(o, nome + "_borda_px", $"fila={Px(b.PilulaFila, 0.5)} killer={(b.Pilulas.Count > 0 ? Px(b.Pilulas[0], 0.5) : "-")} fundo=5,5");
            L(o, nome + "_retratos", b.Pilulas.Count(p => Filhos<System.Windows.Shapes.Ellipse>(p).Any()));
            fundo.Child = null;
        }

        private static TextBox Campo(StreakTabView aba, string slug, string nome) =>
            Filhos<TextBox>(aba.FilaLinhas.First(x => (string)x.Tag == slug)).First(t => t.Name == nome);

        private static string Texto(StreakTabView aba, string slug) =>
            string.Join("", Filhos<TextBlock>(aba.FilaLinhas.First(x => (string)x.Tag == slug)).Select(t => t.Text)).Replace(" ", "_");

        private static IEnumerable<T> Filhos<T>(DependencyObject pai) where T : DependencyObject
        {
            if (pai is Decorator d && d.Child != null) { if (d.Child is T t0) yield return t0; foreach (var x in Filhos<T>(d.Child)) yield return x; yield break; }
            if (pai is Panel p)
            {
                foreach (UIElement f in p.Children)
                {
                    if (f is T t) yield return t;
                    foreach (var x in Filhos<T>(f)) yield return x;
                }
                yield break;
            }
            int n = VisualTreeHelper.GetChildrenCount(pai);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(pai, i);
                if (c is T t) yield return t;
                foreach (var x in Filhos<T>(c)) yield return x;
            }
        }

        private static Border Mostrar(FrameworkElement el, int w, int h)
        {
            var caixa = new Border { Width = w, Height = h, Child = el, Background = Brushes.Black };
            caixa.Measure(new Size(w, h)); caixa.Arrange(new Rect(0, 0, w, h)); caixa.UpdateLayout();
            Bombear(50);
            return caixa;
        }

        private static void Salvar(FrameworkElement el, string arquivo)
        {
            el.UpdateLayout();
            int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
            if (w == 0 || h == 0) { w = (int)el.Width; h = (int)el.Height; }
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(el);
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        [DllImport("user32.dll")] private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")] private static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_HOTKEY = 0x0312;

        private static bool Livre(uint mod, uint tecla)
        {
            if (!RegisterHotKey(IntPtr.Zero, 0x7F05, mod, tecla)) return false;
            UnregisterHotKey(IntPtr.Zero, 0x7F05);
            return true;
        }

        private static void Bombear(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); f.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(f);
        }
    }
}
