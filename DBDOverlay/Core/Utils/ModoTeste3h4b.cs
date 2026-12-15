using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Modo de teste da etapa 3h-4b (grade de retratos, reset, set, zerar recorde e os 5 atalhos novos).
    // Como os outros: sem Mutex, sem OCR, sem gravar configuracao (SemGravar; rodar numa copia do exe).
    //   --teste-3h4b <pasta retratos> <pasta retratos com faltas> <pasta saida>
    //   grava <saida>\3h4b.txt (linhas "chave valor") e os prints da aba e das caixinhas
    public static class ModoTeste3h4b
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h4b");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            // a caixinha e a unica janela do teste: fechar ela nao pode encerrar o app no meio
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var o = new StringBuilder();
            try { Rodar(args[i + 1], args[i + 2], args[i + 3], o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append('\n'); }
            Directory.CreateDirectory(args[i + 3]);
            File.WriteAllText(Path.Combine(args[i + 3], "3h4b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static void L(StringBuilder o, string chave, object valor) => o.Append(chave).Append(' ').Append(valor).Append('\n');

        private static void Rodar(string pasta, string pastaFaltas, string saida, StringBuilder o)
        {
            Directory.CreateDirectory(saida);
            var s = Settings.Default;
            var c = StreakController.Instance;
            s.RetratosPasta = pasta;
            s.RetratoKiller = string.Empty;

            // ---------- grade ----------
            var aba = new StreakTabView();
            var caixa = Mostrar(aba, 488, 1500);
            L(o, "cartoes", aba.Cartoes.Count);
            L(o, "com_imagem", aba.Cartoes.Count(b => Tem<Image>(b)));
            L(o, "marcado_inicio", Slug(aba.Marcado));
            Clicar(aba, "the-nurse");
            L(o, "clique_nurse", $"{Slug(s.RetratoKiller)} {Slug(aba.Marcado)} {aba.CartoesMarcados}");
            Clicar(aba, "the-trapper");
            L(o, "clique_trapper", $"{Slug(s.RetratoKiller)} {Slug(aba.Marcado)} {aba.CartoesMarcados}");
            Salvar(caixa, Path.Combine(saida, "aba.png"));
            // onde fica a moldura do cartao marcado no print (o medidor olha a cor do pixel)
            var marc = aba.Cartoes.First(b => (string)b.Tag == aba.Marcado);
            var p = marc.TransformToAncestor(caixa).Transform(new Point(0, 0));
            L(o, "moldura_marcado_px", $"{(int)Math.Round(p.X + marc.ActualWidth / 2)} {(int)Math.Round(p.Y + 1)}");
            L(o, "moldura_marcado_y_real", p.Y.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)); // 3h-10f3: so log
            var nm = aba.Cartoes.First(b => (string)b.Tag == "the-nurse");
            var q = nm.TransformToAncestor(caixa).Transform(new Point(0, 0));
            L(o, "moldura_nao_marcado_px", $"{(int)Math.Round(q.X + nm.ActualWidth / 2)} {(int)Math.Round(q.Y + 1)}");
            Clicar(aba, string.Empty);
            L(o, "clique_sem_killer", $"[{s.RetratoKiller}] [{aba.Marcado}] {aba.CartoesMarcados}");

            // busca
            foreach (var busca in new[] { "enferm", "NURSE", "the nurse", "caçador", "the", "xyzq", "" })
            {
                aba.BuscaTextBox.Text = busca;
                var vis = aba.Cartoes.Where(b => b.Visibility == Visibility.Visible).Select(b => Slug((string)b.Tag));
                L(o, "busca[" + busca + "]", $"{aba.CartoesVisiveis} {aba.BuscaVaziaTextBlock.Visibility == Visibility.Visible} {string.Join(",", vis.Take(3))}");
            }
            aba.BuscaTextBox.Text = "enferm";
            Bombear(100);
            Salvar(caixa, Path.Combine(saida, "aba_busca.png"));
            aba.BuscaTextBox.Text = string.Empty;

            // proximo/anterior (o mesmo metodo que os atalhos chamam) movem a marcacao
            Clicar(aba, "the-trapper");
            c.TrocarKiller(1); L(o, "proximo", Slug(aba.Marcado));
            c.TrocarKiller(-1); L(o, "anterior", Slug(aba.Marcado));
            c.TrocarKiller(-1); L(o, "anterior_da_volta", Slug(aba.Marcado));
            caixa.Child = null;

            // pasta com retratos faltando: cartao com o nome no lugar
            s.RetratosPasta = pastaFaltas;
            var aba2 = new StreakTabView();
            var caixa2 = Mostrar(aba2, 488, 1500);
            L(o, "faltas_com_imagem", aba2.Cartoes.Count(b => Tem<Image>(b)));
            var semImg = aba2.Cartoes.Where(b => (string)b.Tag != string.Empty && !Tem<Image>(b)).ToList();
            L(o, "faltas_sem_imagem", string.Join(",", semImg.Select(b => (string)b.Tag)));
            L(o, "faltas_texto_no_cartao", string.Join("|", semImg.Select(b => TextoMiolo(b))));
            Salvar(caixa2, Path.Combine(saida, "aba_faltando.png"));
            caixa2.Child = null;
            s.RetratosPasta = pasta;

            // ---------- logica (controller, sem gravar) ----------
            L(o, "set_3_10", $"{c.Definir("3", "10") ?? "ok"} {c.Streak.Atual} {c.Streak.Recorde}");
            c.Resetar(); L(o, "reset", $"{c.Streak.Atual} {c.Streak.Recorde}");
            c.Ajustar(-1); L(o, "menos_em_zero", $"{c.Streak.Atual} {c.Streak.Recorde}");
            foreach (var par in new[] { new[] { "abc", "5" }, new[] { "-1", "5" }, new[] { "7", "5" }, new[] { "", "" }, new[] { "1234567", "1234567" }, new[] { "2", "1.5" }, new[] { "+2", "5" } })
            {
                var erro = c.Definir(par[0], par[1]);
                L(o, $"set_invalido[{par[0]}|{par[1]}]", $"{(erro == null ? "GRAVOU" : "recusado")} {c.Streak.Atual} {c.Streak.Recorde} {erro}");
            }
            L(o, "set_espacos", $"{c.Definir(" 4 ", "9") ?? "ok"} {c.Streak.Atual} {c.Streak.Recorde}");
            L(o, "zerar_nao", $"{c.ZerarRecorde(() => false)} {c.Streak.Atual} {c.Streak.Recorde}");
            L(o, "zerar_sim", $"{c.ZerarRecorde(() => true)} {c.Streak.Atual} {c.Streak.Recorde}");

            // ---------- atalhos ----------
            var novos = new[] { HotKeyType.StreakMais, HotKeyType.StreakMenos, HotKeyType.StreakReset, HotKeyType.StreakSet, HotKeyType.StreakZerarRecorde };
            var todos = Enum.GetValues(typeof(HotKeyType)).Cast<HotKeyType>().ToList();
            L(o, "ids", string.Join(" ", todos.Select(t => $"{t}={(int)t}")));
            L(o, "ids_distintos", $"{todos.Select(t => (int)t).Distinct().Count()} {todos.Count}");
            var nomes = new[] { "StreakMais", "StreakMenos", "StreakReset", "StreakSet", "StreakZerarRecorde" };
            uint Mod(string n) => (uint)s[n + "Modificador"];
            uint Tec(string n) => (uint)s[n + "Tecla"];
            L(o, "padrao", string.Join(" ", nomes.Select(n => $"{n}={Mod(n)}+{Tec(n)}")));
            // as outras combinacoes padrao do app (pra conferir colisao)
            var outros = new[] { ("Read", s.ReadModifier, s.ReadKey), ("NextMap", s.NextMapModifier, s.NextMapKey), ("PreviousMap", s.PreviousMapModifier, s.PreviousMapKey),
                ("CreateScreenshots", s.CreateScreenshotsModifier, s.CreateScreenshotsKey), ("DueloAvancar", s.DueloAvancarModificador, s.DueloAvancarTecla),
                ("DueloZerar", s.DueloZerarModificador, s.DueloZerarTecla), ("StreakVenci", s.StreakVenciModificador, s.StreakVenciTecla),
                ("StreakPerdi", s.StreakPerdiModificador, s.StreakPerdiTecla), ("RetratoProximo", s.RetratoProximoModificador, s.RetratoProximoTecla),
                ("RetratoAnterior", s.RetratoAnteriorModificador, s.RetratoAnteriorTecla) };
            L(o, "padrao_outros", string.Join(" ", outros.Select(x => $"{x.Item1}={x.Item2}+{x.Item3}")));
            string Livres() => string.Join(" ", nomes.Select(n => Livre(Mod(n), Tec(n))));
            void Mandar(HotKeyType id, string n) { PostMessage(KeyboardHook.Instance.JanelaDosAtalhos, WM_HOTKEY, (IntPtr)(int)id, (IntPtr)(int)((Tec(n) << 16) | Mod(n))); Bombear(300); }

            var abrirReal = HotKeysController.AbrirSet;
            var confirmarReal = HotKeysController.ConfirmarZerarRecorde;
            int sets = 0, perguntas = 0; bool resposta = false;
            HotKeysController.AbrirSet = () => sets++;
            HotKeysController.ConfirmarZerarRecorde = () => { perguntas++; return resposta; };

            L(o, "livre_antes", Livres());
            HotKeysController.RegisterAllHotKeys();
            L(o, "livre_depois_de_registrar", Livres());
            c.Definir("2", "9");
            Mandar(HotKeyType.StreakMais, "StreakMais"); L(o, "atalho_mais", $"{c.Streak.Atual} {c.Streak.Recorde}");
            Mandar(HotKeyType.StreakMenos, "StreakMenos"); Mandar(HotKeyType.StreakMenos, "StreakMenos"); L(o, "atalho_menos_2x", $"{c.Streak.Atual} {c.Streak.Recorde}");
            Mandar(HotKeyType.StreakMenos, "StreakMenos"); Mandar(HotKeyType.StreakMenos, "StreakMenos"); L(o, "atalho_menos_em_zero", $"{c.Streak.Atual} {c.Streak.Recorde}");
            c.Definir("5", "9");
            Mandar(HotKeyType.StreakReset, "StreakReset"); L(o, "atalho_reset", $"{c.Streak.Atual} {c.Streak.Recorde}");
            Mandar(HotKeyType.StreakSet, "StreakSet"); L(o, "atalho_set_abriu", sets);
            c.Definir("3", "9");
            resposta = false; Mandar(HotKeyType.StreakZerarRecorde, "StreakZerarRecorde"); L(o, "atalho_zerar_nao", $"{perguntas} {c.Streak.Atual} {c.Streak.Recorde}");
            resposta = true; Mandar(HotKeyType.StreakZerarRecorde, "StreakZerarRecorde"); L(o, "atalho_zerar_sim", $"{perguntas} {c.Streak.Atual} {c.Streak.Recorde}");

            // ---------- as caixinhas de verdade (pelo atalho, com o app sem janela principal, como minimizado) ----------
            HotKeysController.AbrirSet = abrirReal;
            HotKeysController.ConfirmarZerarRecorde = confirmarReal;
            c.Definir("6", "8");
            NaCaixa(o, "set_tela", cx =>
            {
                Estado(o, "set_tela", cx);
                L(o, "set_tela_valores", $"{cx.SequenciaTextBox.Text} {cx.RecordeTextBox.Text}");
                Salvar(cx, Path.Combine(saida, "caixa_set.png"));
                cx.SequenciaTextBox.Text = "abc"; cx.RecordeTextBox.Text = "5"; cx.Ok();
                Bombear(50);
                L(o, "set_tela_invalido", $"{cx.IsVisible} {cx.AvisoTextBlock.Visibility == Visibility.Visible} {c.Streak.Atual} {c.Streak.Recorde} {cx.AvisoTextBlock.Text}");
                Salvar(cx, Path.Combine(saida, "caixa_set_invalido.png"));
                cx.SequenciaTextBox.Text = "7"; cx.RecordeTextBox.Text = "12"; cx.Ok();
            });
            Mandar(HotKeyType.StreakSet, "StreakSet");
            L(o, "set_tela_gravou", $"{CaixaStreak.Aberta == null} {c.Streak.Atual} {c.Streak.Recorde}");
            NaCaixa(o, "set_esc", cx =>
            {
                cx.SequenciaTextBox.Text = "1"; cx.RecordeTextBox.Text = "1";
                Esc(cx);
            });
            Mandar(HotKeyType.StreakSet, "StreakSet");
            L(o, "set_esc_resultado", $"{CaixaStreak.Aberta == null} {c.Streak.Atual} {c.Streak.Recorde}");
            NaCaixa(o, "zerar_tela", cx =>
            {
                Estado(o, "zerar_tela", cx);
                L(o, "zerar_tela_foco_cancelar", cx.CancelarButton.IsKeyboardFocused || cx.CancelarButton.IsFocused);
                Salvar(cx, Path.Combine(saida, "caixa_zerar.png"));
                cx.CancelarButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            });
            Mandar(HotKeyType.StreakZerarRecorde, "StreakZerarRecorde");
            L(o, "zerar_tela_cancelar", $"{c.Streak.Atual} {c.Streak.Recorde}");
            NaCaixa(o, "zerar_esc", Esc);
            Mandar(HotKeyType.StreakZerarRecorde, "StreakZerarRecorde");
            L(o, "zerar_tela_esc", $"{c.Streak.Atual} {c.Streak.Recorde}");
            NaCaixa(o, "zerar_ok", cx => cx.OkButton.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent)));
            Mandar(HotKeyType.StreakZerarRecorde, "StreakZerarRecorde");
            L(o, "zerar_tela_ok", $"{c.Streak.Atual} {c.Streak.Recorde}");

#if !PUBLICO   // so nos testes locais: a versao publicada (Publico=true) nao leva tecla simulada
            // tecla de verdade (SendInput), como o usuario aperta com o app minimizado. So se o atalho e nosso agora:
            // registrado, o Windows entrega a combinacao ao app e ela nao chega na janela que estiver na frente.
            if (!Livre(Mod("StreakSet"), Tec("StreakSet")) && Mod("StreakSet") == 4 && Tec("StreakSet") == 117)
            {
                NaCaixa(o, "set_tecla_real", cx => { Estado(o, "set_tecla_real", cx); Esc(cx); });
                Teclar(0x10, 0x75);
                Bombear(1500);
                L(o, "set_tecla_real_fechou", CaixaStreak.Aberta == null);
            }
            else L(o, "set_tecla_real_abriu", "pulado");
#endif

            HotKeysController.UnregisterAllHotKeys();
            L(o, "livre_depois_de_soltar", Livres());
            L(o, "FIM", "ok");
        }

        // ---------- ajudas ----------
        private static string Slug(string s) => string.IsNullOrEmpty(s) ? "-" : s;

        private static void Clicar(StreakTabView aba, string slug)
        {
            aba.Cartoes.First(b => (string)b.Tag == slug).RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Bombear(30);
        }

        private static bool Tem<T>(DependencyObject d) where T : DependencyObject => Filhos<T>(d).Any();

        private static string TextoMiolo(Button b) => string.Join(" ", Filhos<TextBlock>(b).Select(t => t.Text));

        private static IEnumerable<T> Filhos<T>(DependencyObject pai) where T : DependencyObject
        {
            if (pai is ContentControl cc && cc.Content is DependencyObject conteudo && !(VisualTreeHelper.GetChildrenCount(pai) > 0))
                pai = conteudo;
            if (pai is Panel p)
            {
                foreach (UIElement f in p.Children)
                {
                    if (f is T t) yield return t;
                    foreach (var d in Filhos<T>(f)) yield return d;
                }
                yield break;
            }
            int n = VisualTreeHelper.GetChildrenCount(pai);
            for (int i = 0; i < n; i++)
            {
                var c = VisualTreeHelper.GetChild(pai, i);
                if (c is T t) yield return t;
                foreach (var d in Filhos<T>(c)) yield return d;
            }
        }

        // Pendura a aba numa Border com tamanho fixo, mede e arruma (sem janela)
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
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        private const int WM_HOTKEY = 0x0312;

#if !PUBLICO   // so nos testes locais
        [StructLayout(LayoutKind.Sequential)] private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Sequential)] private struct MOUSEINPUT { public int dx, dy; public uint mouseData, dwFlags, time; public IntPtr dwExtraInfo; }
        [StructLayout(LayoutKind.Explicit)] private struct UNIAO { [FieldOffset(0)] public MOUSEINPUT mi; [FieldOffset(0)] public KEYBDINPUT ki; }
        [StructLayout(LayoutKind.Sequential)] private struct INPUT { public uint type; public UNIAO u; }
        [DllImport("user32.dll")] private static extern uint SendInput(uint n, INPUT[] inputs, int size);

        // Shift (0x10) + tecla, descendo e subindo
        private static void Teclar(ushort mod, ushort vk)
        {
            INPUT K(ushort v, bool sobe) => new INPUT { type = 1, u = new UNIAO { ki = new KEYBDINPUT { wVk = v, dwFlags = sobe ? 2u : 0u } } };
            var seq = new[] { K(mod, false), K(vk, false), K(vk, true), K(mod, true) };
            SendInput((uint)seq.Length, seq, Marshal.SizeOf(typeof(INPUT)));
        }
#endif

        private static bool Livre(uint mod, uint tecla)
        {
            if (!RegisterHotKey(IntPtr.Zero, 0x7F03, mod, tecla)) return false;
            UnregisterHotKey(IntPtr.Zero, 0x7F03);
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

        // Quando a caixinha abrir (dentro do ShowDialog do atalho), roda a acao; se a acao nao fechar, fecha (o teste nunca trava)
        private static void NaCaixa(StringBuilder o, string nome, Action<CaixaStreak> acao)
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                t.Stop();
                var cx = CaixaStreak.Aberta;
                if (cx == null) { L(o, nome + "_abriu", false); return; }
                L(o, nome + "_abriu", true);
                try { acao(cx); }
                catch (Exception ex) { L(o, nome + "_erro", ex.Message); }
                finally { if (CaixaStreak.Aberta == cx && cx.IsVisible) { L(o, nome + "_ficou_aberta", true); cx.Fechar(false); } }
            };
            t.Start();
        }

        private static void Estado(StringBuilder o, string nome, CaixaStreak cx)
        {
            var h = new WindowInteropHelper(cx).Handle;
            L(o, nome + "_topmost", cx.Topmost);
            L(o, nome + "_ativa", cx.IsActive);
            L(o, nome + "_primeiro_plano", GetForegroundWindow() == h);
            L(o, nome + "_foco_no_campo", cx.EhSet ? (object)cx.SequenciaTextBox.IsKeyboardFocused : "-");
        }

        private static void Esc(CaixaStreak cx)
        {
            var src = PresentationSource.FromVisual(cx);
            cx.RaiseEvent(new KeyEventArgs(Keyboard.PrimaryDevice, src, 0, Key.Escape) { RoutedEvent = Keyboard.PreviewKeyDownEvent });
        }
    }
}
