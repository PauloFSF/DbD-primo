using DBDOverlay.Core.BackgroundProcesses;
using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Tabs;
using System;
using System.ComponentModel;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Input;
using Application = System.Windows.Application;
using Logger = DBDOverlay.Core.Utils.Logger;
using Window = System.Windows.Window;

namespace DBDOverlay.UI.Windows
{
    public partial class MainWindow : Window
    {
        private readonly MapOverlayTabView mapOverlayTab;
        private readonly KillerOverlayTabView killerOverlayTab;
        private readonly DueloTabView dueloTab;
        private readonly StreakTabView streakTab;
        private readonly SettingsTabView settingsTab;
        private readonly AboutTabView aboutTab;

        public MainWindow()
        {
            InitializeComponent();
            Core.Utils.Rodinha.Ligar(); // 3h-9a (item 5): rolagem de dentro no fim passa a rodinha pra pagina
            RestaurarJanela();          // 3h-9a (item 5): tamanho e estado da ultima vez, dentro da tela
            SourceInitialized += (s, e) => HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(Gancho);
            Loaded += (s, e) => { retInicial = TextoJanela(); maxInicial = WindowState == WindowState.Maximized; };
            StateChanged += (s, e) => GlifoMax();
            GlifoMax();

            mapOverlayTab = new MapOverlayTabView();
            // 3h-11 (item 9): escondidas, as abas nem sao criadas (a dos ganchos criaria a janela dos ganchos)
            if (Core.Utils.FuncoesAntigas.GanchosEX1)
            {
                killerOverlayTab = new KillerOverlayTabView();
                dueloTab = new DueloTabView();
            }
            else { KillerOverlayTab.Visibility = Visibility.Collapsed; DueloTab.Visibility = Visibility.Collapsed; }
            streakTab = new StreakTabView();
            settingsTab = new SettingsTabView();
            aboutTab = new AboutTabView();

            // 3h-3b: icones da barra lateral (glifo da Segoe MDL2 Assets, do Windows; caveira e chama = Font Awesome Free, CC BY 4.0)
            MapOverlayTab.Tag = "\uE707"; KillerOverlayTab.Tag = UI.Windows.Overlays.PecasBR.Icone("fa-skull.svg"); DueloTab.Tag = "\uE711";
            StreakTab.Tag = UI.Windows.Overlays.PecasBR.Icone(UI.Windows.Overlays.PecasBR.Chama);
            SettingsTab.Tag = "\uE713"; AboutTab.Tag = "\uE946";
            VersaoTextBlock.Text = "versão " + Core.Utils.NomeApp.Versao;
            MapOverlayTab.IsChecked = true;
            LocationChanged += MainWindow_LocationChanged;
        }

        private void WindowMouseDown(object sender, MouseButtonEventArgs e)
        {
            MainGrid.Focus();
            DragMove();
        }

        private void MapOverlayTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(mapOverlayTab, "Mapa", "O mapa da partida por cima do jogo.");
        }

        private void KillerOverlayTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(killerOverlayTab, "Ganchos e timer", "Ganchos de cada sobrevivente e o timer depois do resgate.");
        }

        private void DueloTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(dueloTab, "X1", "Placar do duelo por cima do jogo.");
        }

        // So pro modo de diagnostico (--diag-aba-x1): abre a aba do X1 pra tirar o print
        public void MostrarAbaDuelo() => DueloTab.IsChecked = true;

        private void StreakTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(streakTab, "Streak", "Sequência de vitórias e recorde de cada killer.");
        }

        // So pro modo de diagnostico (--diag-aba-streak)
        public void MostrarAbaStreak() => StreakTab.IsChecked = true;

        private void SettingsTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(settingsTab, "Configurações", "Idioma do jogo, estilo dos overlays, nome do killer e atalhos.");
        }

        private void AboutTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(aboutTab, "Sobre", "Versão, créditos e licenças.");
        }

        // 3h-3b: troca a aba, o titulo e o subtitulo; a Streak ja vem em cartoes, as outras ficam dentro de um
        private void Mostrar(object aba, string titulo, string subtitulo)
        {
            ViewContent.Content = aba;
            PaginaTitulo.Text = titulo;
            PaginaTituloEsp.Text = titulo; /* o titulo dos Flyrie */
            PaginaSubtitulo.Text = subtitulo;
            if (aba is StreakTabView) Moldura.Style = null; else Moldura.SetResourceReference(StyleProperty, "CfgCartaoStyle"); /* tema */
        }

        private void MinButtonClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        // ---------- 3h-9a (item 5): janela redimensionavel pela borda, maximizar, tamanho guardado ----------
        private void MaxButtonClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;
        }

        private void GlifoMax() => Max.Content = WindowState == WindowState.Maximized ? "\uE923" : "\uE922";

        // Tamanho e estado salvos: formato errado ou fora de toda tela = o padrao (940x580 no meio); menor que o minimo sobe
        // pro minimo; maior que a tela desce pra tela; e a janela inteira cai dentro da tela (PosicaoSalva.DentroDaTela)
        private void RestaurarJanela()
        {
            var s = Settings.Default;
            if (Core.Utils.PosicaoSalva.Ler(s.JanelaPrincipalRect, "janela principal", out var r))
            {
                double w = Math.Max(MinWidth, r.Width), h = Math.Max(MinHeight, r.Height);
                var de = new Rect(r.X, r.Y, r.Width, r.Height);
                Rect? tela = null; double area = -1;
                foreach (var t in Core.Utils.PosicaoSalva.Telas())
                {
                    var i = Rect.Intersect(de, t); var a = i.IsEmpty ? 0 : i.Width * i.Height;
                    if (a > area) { area = a; tela = t; }
                }
                if (tela.HasValue) { w = Math.Max(MinWidth, Math.Min(w, tela.Value.Width)); h = Math.Max(MinHeight, Math.Min(h, tela.Value.Height)); }
                var d = Core.Utils.PosicaoSalva.DentroDaTela(new Rect(r.X, r.Y, w, h), de);
                WindowStartupLocation = WindowStartupLocation.Manual;
                Left = d.X; Top = d.Y; Width = w; Height = h;
            }
            if (s.JanelaPrincipalMaximizada) WindowState = WindowState.Maximized;
        }

        private string retInicial; private bool maxInicial;
        private string TextoJanela()
        {
            var b = WindowState == WindowState.Normal ? new Rect(Left, Top, Width, Height) : RestoreBounds;
            return b.IsEmpty ? null : $"{Math.Round(b.X)},{Math.Round(b.Y)},{Math.Round(b.Width)},{Math.Round(b.Height)}";
        }

        // Guarda so se mudou desde que abriu (abrir e fechar sem mexer nao grava a configuracao)
        protected override void OnClosing(CancelEventArgs e)
        {
            base.OnClosing(e);
            if (e.Cancel) return;
            try
            {
                var texto = TextoJanela();
                bool max = WindowState == WindowState.Maximized;
                if (texto == null || (texto == retInicial && max == maxInicial)) return;
                Settings.Default.JanelaPrincipalRect = texto;
                Settings.Default.JanelaPrincipalMaximizada = max;
                Settings.Default.Save();
                Logger.Info("Janela principal guardada: " + texto + (max ? " (maximizada)" : ""));
            }
            catch (Exception ex) { Logger.Warn("Janela principal: nao deu pra guardar o tamanho (" + ex.GetType().Name + ": " + ex.Message + ")"); }
        }

        private const int WM_GETMINMAXINFO = 0x24, WM_NCHITTEST = 0x84, BordaDip = 6;
        [StructLayout(LayoutKind.Sequential)] private struct Ponto { public int X, Y; }
        [StructLayout(LayoutKind.Sequential)] private struct MinMax { public Ponto Reservado, MaxSize, MaxPosition, MinTrack, MaxTrack; }
        [StructLayout(LayoutKind.Sequential)] private struct Ret { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)] private class InfoMonitor { public int Tamanho = Marshal.SizeOf(typeof(InfoMonitor)); public Ret Monitor, Trabalho; public int Flags; }
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromWindow(IntPtr hwnd, int flags);
        [DllImport("user32.dll")] private static extern bool GetMonitorInfo(IntPtr monitor, [In, Out] InfoMonitor info);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out Ret r);

        private IntPtr Gancho(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            // 3h-11 etapa 2: a segunda abertura do app pede o menu de volta (o menu pode estar escondido na bandeja)
            if (msg != 0 && msg == DBDOverlay.App.MsgAbrirMenu) { AbrirDaBandeja(); handled = true; return IntPtr.Zero; }
            if (msg == WM_GETMINMAXINFO)
            {
                // Sem moldura do Windows, maximizar cobria a barra de tarefas: o maximo e a area de trabalho do monitor.
                // O minimo (940x580 em DIP) vai junto, em px, porque este gancho responde a mensagem inteira
                var mm = (MinMax)Marshal.PtrToStructure(lParam, typeof(MinMax));
                var mon = MonitorFromWindow(hwnd, 2); var info = new InfoMonitor();
                if (mon != IntPtr.Zero && GetMonitorInfo(mon, info))
                {
                    mm.MaxPosition.X = info.Trabalho.Left - info.Monitor.Left; mm.MaxPosition.Y = info.Trabalho.Top - info.Monitor.Top;
                    mm.MaxSize.X = info.Trabalho.Right - info.Trabalho.Left; mm.MaxSize.Y = info.Trabalho.Bottom - info.Trabalho.Top;
                }
                var k = VisualTreeHelper.GetDpi(this);
                mm.MinTrack.X = (int)Math.Ceiling(MinWidth * k.DpiScaleX); mm.MinTrack.Y = (int)Math.Ceiling(MinHeight * k.DpiScaleY);
                Marshal.StructureToPtr(mm, lParam, true);
                handled = true;
            }
            else if (msg == WM_NCHITTEST && WindowState == WindowState.Normal && GetWindowRect(hwnd, out var r))
            {
                // Borda de 6 DIP em volta: o Windows redimensiona como numa janela com moldura
                long lp = lParam.ToInt64();
                int x = (short)(lp & 0xFFFF), y = (short)((lp >> 16) & 0xFFFF);
                var k = VisualTreeHelper.GetDpi(this);
                int b = Math.Max(1, (int)Math.Round(BordaDip * k.DpiScaleX));
                bool esq = x < r.Left + b, dir = x >= r.Right - b, cima = y < r.Top + b, baixo = y >= r.Bottom - b;
                int hit = cima && esq ? 13 : cima && dir ? 14 : baixo && esq ? 16 : baixo && dir ? 17 : esq ? 10 : dir ? 11 : cima ? 12 : baixo ? 15 : 0;
                if (hit != 0) { handled = true; return (IntPtr)hit; }
            }
            return IntPtr.Zero;
        }

        private void MainWindow_LocationChanged(object sender, EventArgs e)
        {
            if (!IsVisible || !Core.Utils.FuncoesAntigas.GanchosEX1) return; // 3h-11: sem Ganchos, o painel lateral nao existe
            if (Settings.Default.IsSidePanelMode) KillerOverlayController.Window.SetKillerWindowShowPosition();
            else KillerOverlayController.Window.SetKillerWindowHiddenPosition();
        }

        // 3h-8a: o X do app so fecha esta janela; quem encerra o app inteiro e o OnClosed. Assim Alt+F4, "Fechar janela" da
        // barra de tarefas (WM_SYSCOMMAND SC_CLOSE) e o fim de sessao do Windows fazem o mesmo que o X. Antes so o X limpava e
        // chamava Shutdown: os outros caminhos fechavam so esta janela e os overlays seguravam o processo vivo.
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            if (Settings.Default.XParaBandeja && !encerrando) { IrParaBandeja(); return; } // 3h-11 etapa 2 (item 8)
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            Encerrar();
        }

        // 3h-11 etapa 2 (item 8): o X esconde o menu e deixa o icone na bandeja (como a Steam); os overlays continuam.
        // O aviso aparece uma vez so (gravado). Clique no icone ou "Abrir" = o menu de volta (o icone sai); "Sair" = fecha
        public void IrParaBandeja()
        {
            bool primeira = !Settings.Default.AvisoBandejaVisto;
            if (primeira) { Settings.Default.AvisoBandejaVisto = true; Settings.Default.Save(); }
            Bandeja.Mostrar(AbrirDaBandeja, SairDaBandeja, primeira);
            Hide();
            Logger.Info("Menu na bandeja" + (primeira ? " (com o aviso)" : ""));
        }

        public void AbrirDaBandeja()
        {
            if (encerrando) return;
            Bandeja.Remover();
            if (Core.Utils.ModoTeste3h11b.MenuEscondido) return; // so teste: o "Abrir" so tira o icone, o menu nao aparece
            Show();
            if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
            Activate();
        }

        public void SairDaBandeja()
        {
            Bandeja.Remover();
            Close();
        }

        private static bool encerrando;
        public static bool Encerrando => encerrando; // 3h-8c: os overlays so aceitam fechar depois disto

        // Roda uma vez so: fechar duas vezes, ou o Shutdown do fim de sessao fechando esta janela, nao repete a limpeza
        public static void Encerrar()
        {
            if (encerrando) return;
            encerrando = true;
            Logger.Info("---Close Application---");
            Passo(() => Bandeja.Remover()); // 3h-11 etapa 2: nenhum icone fantasma na bandeja
            Passo(() => WindowsServices.Instance.StopMonitoring());
            Passo(() => Core.Obs.ExportadorObs.Instance.Limpar()); // 3h-8c (achado 8): o OBS nao fica com o desenho congelado
            Passo(() => KillerOverlayController.Instance.ResetSurvivors());
            Passo(() => KillerMode.Instance.Stop());
            Passo(() => AutoMode.Instance.Stop());
            Passo(() => HotKeysController.Dispose());
            if (KillerOverlayController.OverlayCriado) Passo(() => KillerOverlayController.Overlay.Close());
            if (DueloController.OverlayCriado) Passo(() => DueloController.Overlay.Close());
            if (StreakController.OverlayCriado) Passo(() => StreakController.Overlay.Close());
            if (Core.WindowControllers.Fila.FilaController.OverlayCriado) Passo(() => Core.WindowControllers.Fila.FilaController.Overlay.Close());
            // o que sobrou aberto (mapa, painel dos ganchos, caixa de confirmacao) fecha junto: nenhuma janela fica orfa
            foreach (var j in Application.Current.Windows.Cast<Window>().ToList())
                if (!(j is MainWindow)) Passo(() => j.Close());
            Application.Current.Shutdown();
        }

        // Um passo que falha nao impede os outros nem o Shutdown
        private static void Passo(Action a)
        {
            try { a(); }
            catch (Exception ex) { Logger.Warn("Fechar: " + ex.GetType().Name + ": " + ex.Message); }
        }
    }
}