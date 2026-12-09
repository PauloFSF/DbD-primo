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
using System.Linq;
using System.Windows;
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
        private readonly ReshadeTabView reshadeTab;
        private readonly SettingsTabView settingsTab;
        private readonly AboutTabView aboutTab;

        public MainWindow()
        {
            InitializeComponent();

            mapOverlayTab = new MapOverlayTabView();
            killerOverlayTab = new KillerOverlayTabView();
            dueloTab = new DueloTabView();
            streakTab = new StreakTabView();
            reshadeTab = new ReshadeTabView();
            settingsTab = new SettingsTabView();
            aboutTab = new AboutTabView();

            // 3h-3b: icones da barra lateral (glifo da Segoe MDL2 Assets, do Windows; caveira e chama = Font Awesome Free, CC BY 4.0)
            MapOverlayTab.Tag = "\uE707"; KillerOverlayTab.Tag = UI.Windows.Overlays.PecasBR.Icone("fa-skull.svg"); DueloTab.Tag = "\uE711";
            StreakTab.Tag = UI.Windows.Overlays.PecasBR.Icone(UI.Windows.Overlays.PecasBR.Chama); ReshadeTab.Tag = "\uE9E9";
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

        private void ReshadeTab_Selected(object sender, RoutedEventArgs e)
        {
            Mostrar(reshadeTab, "ReShade", "Filtros do ReShade por mapa.");
        }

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
            PaginaSubtitulo.Text = subtitulo;
            Moldura.Style = aba is StreakTabView ? null : (Style)FindResource("CfgCartaoStyle");
        }

        private void MinButtonClick(object sender, RoutedEventArgs e)
        {
            WindowState = WindowState.Minimized;
        }

        private void MainWindow_LocationChanged(object sender, EventArgs e)
        {
            if (!IsVisible) return;
            if (Settings.Default.IsSidePanelMode) KillerOverlayController.Window.SetKillerWindowShowPosition();
            else KillerOverlayController.Window.SetKillerWindowHiddenPosition();
        }

        // 3h-8a: o X do app so fecha esta janela; quem encerra o app inteiro e o OnClosed. Assim Alt+F4, "Fechar janela" da
        // barra de tarefas (WM_SYSCOMMAND SC_CLOSE) e o fim de sessao do Windows fazem o mesmo que o X. Antes so o X limpava e
        // chamava Shutdown: os outros caminhos fechavam so esta janela e os overlays seguravam o processo vivo.
        private void ExitButtonClick(object sender, RoutedEventArgs e)
        {
            Close();
        }

        protected override void OnClosed(EventArgs e)
        {
            base.OnClosed(e);
            Encerrar();
        }

        private static bool encerrando;
        public static bool Encerrando => encerrando; // 3h-8c: os overlays so aceitam fechar depois disto

        // Roda uma vez so: fechar duas vezes, ou o Shutdown do fim de sessao fechando esta janela, nao repete a limpeza
        public static void Encerrar()
        {
            if (encerrando) return;
            encerrando = true;
            Logger.Info("---Close Application---");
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