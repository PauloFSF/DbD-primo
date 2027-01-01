using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Testes da 3h-9c (rodam o app normal, numa copia do exe; nenhum dos dois grava configuracao: o salvar e cancelado
    // desde o inicio, entao a pasta de configuracoes de verdade nao recebe nada):
    //   --diag-desinstalar <raiz> <saida>  (item 9) os dados do app moram na <raiz> isolada (exige o marcador
    //        <raiz>\_raiz_teste_desinstalar.txt; sem ele, escreve PARE e nada e apagado). Clica o botao Desinstalar da aba,
    //        responde Cancelar (nada pode sumir), roda os negativos de <raiz>\_negativos.txt pela Recusa, clica de novo e
    //        responde "Apagar e fechar". Grava <saida>\3h9c_desinstalar.txt. Rodar junto com --diag-pasta-obs <raiz>\OverlayPrimo\obs.
    //   --diag-mover-oculto <arquivo>      (item 4a) com "Ocultar na minha tela" ligado, liga o Mover de cada overlay pelo
    //        mesmo metodo da aba e mede a opacidade, o estilo "clique atravessa" e quem recebe o clique no meio da janela.
    public static class ModoTeste3h9c
    {
        public static string RaizDesinstalar { get; private set; }
        private static string saidaDesinstalar, diagMover;
        private static readonly StringBuilder log = new StringBuilder();

        private static void NaoSalvar(object s, CancelEventArgs e) => e.Cancel = true;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-desinstalar");
            if (i >= 0 && i + 2 < args.Length)
            {
                saidaDesinstalar = args[i + 2];
                Directory.CreateDirectory(saidaDesinstalar);
                var raiz = Path.GetFullPath(args[i + 1]);
                if (File.Exists(Path.Combine(raiz, "_raiz_teste_desinstalar.txt"))) RaizDesinstalar = raiz;
                else
                {
                    // sem o marcador: o botao nao pode cair na pasta de verdade; o teste para aqui
                    L("PARE: raiz de teste sem o marcador _raiz_teste_desinstalar.txt: " + raiz);
                    Environment.Exit(3);
                }
            }
            int m = Array.IndexOf(args, "--diag-mover-oculto");
            if (m >= 0 && m + 1 < args.Length) diagMover = args[m + 1];
            if (saidaDesinstalar != null || diagMover != null) Settings.Default.SettingsSaving += NaoSalvar;
        }

        private static void L(string s)
        {
            log.Append(s).Append('\n');
            var arq = diagMover ?? Path.Combine(saidaDesinstalar, "3h9c_desinstalar.txt");
            File.WriteAllText(arq, log.ToString(), new UTF8Encoding(false));
        }

        private static object Aba(string campo) =>
            typeof(MainWindow).GetField(campo, BindingFlags.NonPublic | BindingFlags.Instance).GetValue(Application.Current.MainWindow);
        private static void Chamar(object alvo, string metodo) =>
            alvo.GetType().GetMethod(metodo, BindingFlags.NonPublic | BindingFlags.Instance).Invoke(alvo, new object[] { null, null });

        private static string Listar(string raiz)
        {
            if (!Directory.Exists(raiz)) return "(raiz sumiu)";
            var l = new List<string>();
            void Andar(string d)
            {
                foreach (var f in Directory.GetFiles(d)) l.Add(f.Substring(raiz.Length));
                foreach (var s in Directory.GetDirectories(d))
                {
                    l.Add(s.Substring(raiz.Length) + "\\");
                    if ((File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0) Andar(s); // nao segue atalho
                }
            }
            Andar(raiz);
            l.Sort(StringComparer.OrdinalIgnoreCase);
            return string.Join(";", l);
        }

        // Pergunta ao proprio .NET se o salvar da configuracao seria cancelado agora (sem salvar nada)
        private static string SalvarCancelado()
        {
            var campo = typeof(System.Configuration.ApplicationSettingsBase).GetField("_onSettingsSaving", BindingFlags.NonPublic | BindingFlags.Instance);
            var ev = campo?.GetValue(Settings.Default) as System.Configuration.SettingsSavingEventHandler;
            if (campo == null) return "nao_medido";
            var e = new CancelEventArgs();
            ev?.Invoke(Settings.Default, e);
            return e.Cancel ? "sim" : "nao";
        }

        public static void Rodar()
        {
            if (RaizDesinstalar != null) RodarDesinstalar();
            if (diagMover != null) RodarMover();
        }

        // ---------- item 9 ----------
        private static void RodarDesinstalar()
        {
            int fase = 0; string antes = null;
            var raiz = RaizDesinstalar;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow) || !Application.Current.MainWindow.IsLoaded) return;
                    var aba = Aba("settingsTab") as FrameworkElement;
                    var botao = aba?.FindName("DesinstalarButton") as Button;
                    switch (fase)
                    {
                        case 0:
                        case 1: fase++; break; // deixa o exportador gravar uns PNGs na raiz de teste
                        case 2: // a aba Configuracoes na frente, rolada ate o fim (onde mora o botao)
                            Chamar(Application.Current.MainWindow, "SettingsTab_Selected");
                            (aba?.FindName("ConfigScroll") as ScrollViewer)?.ScrollToEnd();
                            fase++; break;
                        case 3:
                            Foto((FrameworkElement)Application.Current.MainWindow.Content, Path.Combine(saidaDesinstalar, "aba_config_fim.png"));
                            antes = Listar(raiz);
                            L($"inicio raiz={raiz} botao={(botao != null)} texto_botao=\"{botao?.Content}\" salvar_cancelado_pelo_teste={SalvarCancelado()}");
                            L("antes " + antes);
                            fase = 4;
                            Application.Current.Dispatcher.BeginInvoke(new Action(() => botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
                            break;
                        case 4: // caixa aberta pela 1a vez: Cancelar
                            if (CaixaStreak.Aberta == null) return;
                            Foto((FrameworkElement)CaixaStreak.Aberta.Content, Path.Combine(saidaDesinstalar, "caixa_desinstalar.png"));
                            L($"caixa1 aberta titulo_e_texto=\"{TextoDaCaixa(CaixaStreak.Aberta)}\" botao_ok=\"{CaixaStreak.Aberta.OkButton.Content}\" enter_cancela={CaixaStreak.Aberta.CancelarButton.IsDefault}");
                            L($"caixa1 folga ok={Folga(CaixaStreak.Aberta.OkButton)} cancelar={Folga(CaixaStreak.Aberta.CancelarButton)}");
                            fase = 5;
                            CaixaStreak.Aberta.CancelarButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            break;
                        case 5:
                            if (CaixaStreak.Aberta != null) return;
                            var depoisCancelar = Listar(raiz);
                            L($"cancelar app_vivo=sim nada_sumiu={(depoisCancelar == antes ? "sim" : "NAO")}");
                            // negativos: a Recusa tem que barrar cada um, e nada deles pode sumir
                            var neg = Path.Combine(raiz, "_negativos.txt");
                            foreach (var linha in File.Exists(neg) ? File.ReadAllLines(neg) : new string[0])
                            {
                                if (string.IsNullOrWhiteSpace(linha)) continue;
                                var alvo = linha.Replace("<raiz>", raiz).Trim();
                                var res = new Desinstalador.Resultado();
                                Desinstalador.Apagar(alvo, raiz, res);
                                L($"negativo alvo={alvo} recusa=\"{Desinstalador.Recusa(alvo, raiz)}\" apagados={res.Apagados.Count} recusados={res.Recusados.Count} existe_depois={(Directory.Exists(alvo) || File.Exists(alvo) ? "sim" : "nao")}");
                            }
                            foreach (var a in Desinstalador.Alvos(raiz)) L($"alvo {a.Substring(raiz.Length)} recusa=\"{Desinstalador.Recusa(a, raiz)}\"");
                            antes = Listar(raiz);
                            L("antes_de_apagar " + antes);
                            fase = 6;
                            Application.Current.Dispatcher.BeginInvoke(new Action(() => botao.RaiseEvent(new RoutedEventArgs(Button.ClickEvent))));
                            break;
                        case 6: // caixa aberta pela 2a vez: Apagar e fechar. O bloqueio do teste sai agora: quem cancela o salvar daqui pra frente e o Desinstalador
                            if (CaixaStreak.Aberta == null) return;
                            t.Stop();
                            L("caixa2 aberta: apagar");
                            Settings.Default.SettingsSaving -= NaoSalvar;
                            CaixaStreak.Aberta.OkButton.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                            break;
                    }
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message.Replace('\n', ' ') + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }

        // Foto de um pedaco do proprio app (nunca da tela): o elemento sobre o fundo escuro do painel
        public static void Foto(FrameworkElement el, string arq)
        {
            el.UpdateLayout();
            int w = (int)Math.Ceiling(el.ActualWidth), h = (int)Math.Ceiling(el.ActualHeight);
            if (w < 1 || h < 1) { L($"foto_vazia {arq}"); return; }
            var dv = new System.Windows.Media.DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                dc.DrawRectangle(new System.Windows.Media.SolidColorBrush(System.Windows.Media.Color.FromRgb(0x1B, 0x1C, 0x21)), null, new Rect(0, 0, w, h));
                dc.DrawRectangle(new System.Windows.Media.VisualBrush(el), null, new Rect(0, 0, w, h));
            }
            var rtb = new System.Windows.Media.Imaging.RenderTargetBitmap(w, h, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
            rtb.Render(dv);
            var enc = new System.Windows.Media.Imaging.PngBitmapEncoder();
            enc.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(rtb));
            using (var f = File.Create(arq)) enc.Save(f);
        }

        // 3h-9d: largura do botao, do texto desenhado dentro dele e o menor espaco entre o texto e a borda (esquerda ou direita)
        private static string Folga(Button b)
        {
            TextBlock Achar(DependencyObject d)
            {
                if (d is TextBlock t) return t;
                for (int i = 0; i < System.Windows.Media.VisualTreeHelper.GetChildrenCount(d); i++) { var r = Achar(System.Windows.Media.VisualTreeHelper.GetChild(d, i)); if (r != null) return r; }
                return null;
            }
            var tb = Achar(b);
            if (tb == null) return "sem_texto";
            var x = tb.TransformToAncestor(b).Transform(new Point(0, 0)).X;
            return $"botao={N(b.ActualWidth)} texto={N(tb.ActualWidth)} menor_folga={N(Math.Min(x, b.ActualWidth - x - tb.ActualWidth))}";
        }

        private static string TextoDaCaixa(Window w)
        {
            var sb = new StringBuilder();
            void Andar(DependencyObject d)
            {
                if (d is TextBlock tb && !string.IsNullOrEmpty(tb.Text)) sb.Append(tb.Text).Append(" / ");
                foreach (var c in LogicalTreeHelper.GetChildren(d)) if (c is DependencyObject o) Andar(o);
            }
            Andar(w);
            return sb.ToString().Replace("\"", "'");
        }

        // Chamado pelo Desinstalador no lugar de abrir o Explorer
        public static void Registrar(Desinstalador.Resultado res, string pastaDoPrograma)
        {
            L($"salvar_cancelado_pelo_desinstalador={SalvarCancelado()}");
            Settings.Default.SettingsSaving += NaoSalvar; // o fechar do teste tambem nao grava
            L($"resultado apagados={res.Apagados.Count} falhou={res.Falhou.Count} recusados={res.Recusados.Count} exportador_limpa_ao_fechar={Obs.ExportadorObs.Instance.LimparAoFechar}");
            foreach (var a in res.Apagados) L("apagado " + a.Substring(RaizDesinstalar.Length));
            foreach (var a in res.Falhou) L("falhou " + a);
            foreach (var a in res.Recusados) L("recusado " + a);
            L("depois " + Listar(RaizDesinstalar));
            L($"explorer_abriria={pastaDoPrograma}");
            L($"exe_existe={File.Exists(Path.Combine(pastaDoPrograma, "OverlayPrimo.exe"))}");
            L("FIM");
        }

        // ---------- item 4a ----------
        [DllImport("user32.dll")] private static extern IntPtr WindowFromPoint(POINT p);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll")] private static extern int GetWindowLong(IntPtr h, int i);
        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        private static string N(double v) => v.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture);

        private static void RodarMover()
        {
            var olhar = new List<(string nome, Func<Window> jan, string aba, string liga, string desliga)>
            {
                ("streak", () => StreakController.Overlay, "streakTab", "Mover_Checked", "Mover_Unchecked"),
                ("fila", () => FilaController.Overlay, "streakTab", "FilaMover_Checked", "FilaMover_Unchecked"),
                ("ganchos", () => KillerOverlayController.Overlay, "killerOverlayTab", "SelectArea_Checked", "SelectArea_Unchecked"),
                ("x1", () => DueloController.Overlay, "dueloTab", "Mover_Checked", "Mover_Unchecked"),
                ("mapa", () => MapOverlayController.Overlay, "mapOverlayTab", "Re_Checked", "Re_Unchecked"),
            };
            // 3h-11 (item 9): sem Ganchos e X1 (FuncoesAntigas.GanchosEX1 = false) as abas e as janelas deles nao nascem; o teste
            // nao cria as janelas pelo getter (o app real nao cria) e mede so as 3 que existem. As 2 voltam com a chave
            if (!FuncoesAntigas.GanchosEX1) olhar.RemoveAll(o => o.nome == "ganchos" || o.nome == "x1");
            string Med(Window w)
            {
                var h = new WindowInteropHelper(w).Handle;
                bool atravessa = (GetWindowLong(h, -20) & 0x20) != 0; // GWL_EXSTYLE, WS_EX_TRANSPARENT
                var p = w.PointToScreen(new Point(w.ActualWidth / 2, w.ActualHeight / 2));
                var quem = GetAncestor(WindowFromPoint(new POINT { X = (int)p.X, Y = (int)p.Y }), 2);
                return $"opacidade={N(w.Opacity)} visivel={w.IsVisible} clique_atravessa={(atravessa ? "sim" : "nao")} meio_recebe={(quem == h ? "ela" : "outra")} janela={w.Left:0},{w.Top:0},{w.ActualWidth:0},{w.ActualHeight:0}";
            }
            int fase = 0, k = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(400) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow) || !Application.Current.MainWindow.IsLoaded) return;
                    if (fase == 0)
                    {
                        // o Mover da aba so liga com o overlay aberto (so na memoria: o salvar esta cancelado)
                        Settings.Default.StreakOverlayAberto = true; Settings.Default.FilaBarraAberta = true; Settings.Default.DueloOverlayAberto = true;
                        foreach (var o in olhar) { var w = o.jan(); if (!w.IsVisible) w.Show(); }
                        Chamar(Application.Current.MainWindow, "SettingsTab_Selected");
                        if (!FuncoesAntigas.GanchosEX1) // 3h-11: com a janela principal pronta, prova que as 2 nao nasceram
                            L($"escondidas ganchos x1 ganchos_criada={KillerOverlayController.OverlayCriado} x1_criada={DueloController.OverlayCriado} aba_ganchos={Aba("killerOverlayTab") != null} aba_x1={Aba("dueloTab") != null}");
                        L($"inicio oculto={EscalaOverlay.Oculto} salvar_cancelado={SalvarCancelado()} mapa_sempre_na_tela={EscalaOverlay.MapaSempreNaTela}");
                        // item 4b: com a chave ligada e nenhum Mover, o mapa fica na tela e os outros somem; par negativo com a regra antiga
                        EscalaOverlay.DefinirOculto(true);
                        L("mapa_regra_nova oculto=sim " + string.Join(" ", olhar.Select(o => o.nome + "_opacidade=" + N(o.jan().Opacity))));
                        EscalaOverlay.MapaSempreNaTela = false; EscalaOverlay.ReaplicarTodas();
                        L("mapa_regra_antiga oculto=sim " + string.Join(" ", olhar.Select(o => o.nome + "_opacidade=" + N(o.jan().Opacity))));
                        EscalaOverlay.MapaSempreNaTela = true; EscalaOverlay.DefinirOculto(false);
                        fase = 1; return;
                    }
                    if (k >= olhar.Count)
                    {
                        t.Stop();
                        EscalaOverlay.DefinirOculto(false);
                        L($"fim_desligado oculto={EscalaOverlay.Oculto} " + string.Join(" ", olhar.Select(o => o.nome + "_opacidade=" + N(o.jan().Opacity))));
                        L("FIM");
                        Application.Current.Shutdown();
                        return;
                    }
                    var (nome, jan, abaCampo, liga, desliga) = olhar[k];
                    var aba = Aba(abaCampo);
                    var j = jan();
                    switch (fase)
                    {
                        case 1:
                            if (k == 0) Foto((FrameworkElement)Application.Current.MainWindow.Content, Path.ChangeExtension(diagMover, ".aba_config.png"));
                            EscalaOverlay.DefinirOculto(false); Chamar(aba, liga); break;
                        case 2: L($"controle {nome} oculto=nao mover=sim {Med(j)}"); EscalaOverlay.DefinirOculto(true); break;
                        case 3: Foto((FrameworkElement)j.Content, Path.ChangeExtension(diagMover, "." + nome + "_oculto_movendo.png")); L($"caso {nome} oculto=sim mover=sim {Med(j)} outras=" + string.Join(",", olhar.Where(o => o.nome != nome).Select(o => o.nome + ":" + N(o.jan().Opacity)))); break;
                        case 4: j.Left += 37; j.Top += 23; L($"arrastou {nome} {Med(j)}"); j.Left -= 37; j.Top -= 23; Chamar(aba, desliga); break;
                        case 5: L($"depois {nome} oculto=sim mover=nao {Med(j)}"); break;
                    }
                    if (++fase > 5) { fase = 1; k++; }
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message.Replace('\n', ' ') + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }
    }
}
