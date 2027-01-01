using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Properties;
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Interop;
using Application = System.Windows.Application;

namespace DBDOverlay.Core.Windows
{
    public class WindowsServices
    {
        public event EventHandler<EventArgs> MapOverlayMoveModeOff;
        public event EventHandler<EventArgs> KillerOverlayMoveModeOff;
        public event EventHandler<EventArgs> DueloOverlayMoveModeOff;
        public event EventHandler<EventArgs> StreakOverlayMoveModeOff;
        public event EventHandler<EventArgs> FilaOverlayMoveModeOff;
        public bool IsMonitoringActive { get; private set; } = false;

        private readonly WinEventDelegate winEventDelegate;
        private static WindowsServices instance;

        private const int WS_EX_TRANSPARENT = 0x00000020;
        private const int GWL_EXSTYLE = -20;
        private const uint WINEVENT_OUTOFCONTEXT = 0;
        private const uint EVENT_SYSTEM_FOREGROUND = 3;

        // 3h-10a (L1#5): Game Pass / Microsoft Store = DeadByDaylight-WinGDK-Shipping (bugreport.deadbydaylight.com #7255)
        private static readonly string[] dbdProcessNames = { "DeadByDaylight-Win64-Shipping", "DeadByDaylight-EGS-Shipping", "DeadByDaylight-WinGDK-Shipping" };
        internal static Func<int> FrenteParaTeste; // 3h-10a: so o modo de teste usa (sem roubar o foco de quem usa o PC)
        public static bool EhNomeDoJogo(string nomeDoProcesso) => dbdProcessNames.Contains(nomeDoProcesso); // o teste le
        // Janelas do app, pelo título (NomeApp é a fonte única; os XAML leem de lá)
        private readonly string[] appWindowNames = { NomeApp.JanelaPrincipal, NomeApp.JanelaMapa, NomeApp.JanelaGanchos, NomeApp.JanelaX1, NomeApp.JanelaStreak, NomeApp.JanelaFila, NomeApp.JanelaRanking, NomeApp.JanelaCaixaStreak }; // 3h-10b: + a caixinha do Set/Zerar (titulo proprio agora) // 3h-10a (L1#1): + o ranking do Mover

        public WindowsServices()
        {
            winEventDelegate = new WinEventDelegate(HandleWindowEvent);
            var m_hhook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND,
                0, winEventDelegate, 0, 0, WINEVENT_OUTOFCONTEXT);
        }

        public static WindowsServices Instance
        {
            get
            {
                if (instance == null) instance = new WindowsServices();
                return instance;
            }
        }

        [DllImport("user32.dll")]
        private static extern int GetWindowLong(int hwnd, int index);

        [DllImport("user32.dll")]
        private static extern int SetWindowLong(int hwnd, int index, int newStyle);

        delegate void WinEventDelegate(int hWinEventHook, uint eventType,
            int hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime);

        [DllImport("user32.dll")]
        static extern int SetWinEventHook(uint eventMin, uint eventMax,
            int hmodWinEventProc, WinEventDelegate lpfnWinEventProc, uint idProcess, uint idThread, uint dwFlags);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(int hWnd);

        [DllImport("user32.dll")]
        private static extern int GetForegroundWindow();

        [DllImport("user32.dll")]
        static extern uint GetWindowThreadProcessId(int hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll")]
        static extern int GetWindowText(int hWnd, StringBuilder text, int count);

        public void HandleWindowEvent(int hWinEventHook, uint eventType,
            int hwnd, int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            HandleMapOverlayMoveMode();
            HandleKillerOverlayMoveMode();
            HandleDueloOverlayMoveMode();
            HandleStreakOverlayMoveMode();
            if (FilaController.Instance.CanBeMoved && !IsAppWindow()) FilaOverlayMoveModeOff?.Invoke(this, new RoutedEventArgs());
        }

        public bool IsAppWindow()
        {
            return appWindowNames.Contains(GetActiveWindowTitle());
        }

        public int SetWindowExTransparent(Window window)
        {
            var hwnd = new WindowInteropHelper(window).Handle.ToInt32();
            var extendedStyle = GetWindowLong(hwnd, GWL_EXSTYLE);
            SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle | WS_EX_TRANSPARENT);
            return extendedStyle;
        }

        public void RevertWindowExTransparent(Window window, int extendedStyle)
        {
            var hwnd = new WindowInteropHelper(window).Handle.ToInt32();
            SetWindowLong(hwnd, GWL_EXSTYLE, extendedStyle);
        }

        public void StartMonitoring(int interval = 200)
        {
            IsMonitoringActive = true;
            bool lastState = false;
            bool lastProprio = false; // 3h-9a: a janela da frente e do proprio Overlay Primo
            bool primeira = true; // 3h-10b: a 1a volta aplica o "esconder fora do jogo" mesmo sem mudanca (o app pode abrir com outro programa na frente)
            if (Settings.Default.AtalhosForaDoJogo) HotKeysController.RegisterAllHotKeys(); // 3h-9a: sem esperar o jogo vir pra frente

            Task.Run(async () =>
            {
                while (IsMonitoringActive)
                {
                    // 3h-8c (achado 5): um erro numa volta nao mata o vigia. Antes, o processo da frente fechando no meio da
                    // leitura soltava excecao, a Task morria calada e os atalhos ficavam presos (ligados fora do jogo, ou parados)
                    try
                    {
                        var leitura = LerDBDAtivo();
                        bool proprio = ProprioNaFrente();
                        // leitura null = nao deu pra saber nesta volta: fica como estava e tenta de novo na proxima
                        if (leitura.HasValue && primeira)
                        {
                            primeira = false;
                            bool jogo0 = leitura.Value, proprio0 = proprio;
                            _ = Application.Current.Dispatcher.BeginInvoke(new Action(() => AplicarForaDoJogo(jogo0, proprio0)));
                        }
                        if (leitura.HasValue && (leitura.Value != lastState || proprio != lastProprio))
                        {
                            var currentState = leitura.Value;
                            lastState = currentState; lastProprio = proprio;

                            _ = Application.Current.Dispatcher.BeginInvoke(new Action(() =>
                            {
                                HandleActiveWindow(currentState, proprio);
                            }));
                        }
                    }
                    catch (Exception ex)
                    {
                        Erros.WarnLimitado("vigia:" + ex.GetType().Name, "Vigia do primeiro plano: erro numa volta (" + ex.GetType().Name + ": " + ex.Message + "); segue vigiando");
                    }
                    await Task.Delay(interval);
                }
            });
        }

        // 3h-9a (item 6): a opcao mudou na aba: liga os atalhos na hora, ou volta a seguir o jogo (solta se ele nao esta na frente)
        public void AtalhosForaDoJogoMudou()
        {
            CheckActiveWindow();
        }

        public void StopMonitoring()
        {
            IsMonitoringActive = false;
        }

        public void CheckActiveWindow()
        {
            var leitura = LerDBDAtivo();
            if (!leitura.HasValue) return; // nao deu pra saber agora; o vigia acerta na proxima volta
            bool isActive = leitura.Value;
            bool proprio = ProprioNaFrente();

            _ = Application.Current.Dispatcher.BeginInvoke(new Action(() =>
            {
                HandleActiveWindow(isActive, proprio);
            }));
        }

        // 3h-8c (achado 5): o processo da janela da frente pode fechar entre o GetForegroundWindow e o ProcessName
        // (ArgumentException, InvalidOperationException) ou negar acesso (Win32Exception). Isso devolve null (nao deu pra
        // saber), com Warn limitado, em vez de soltar a excecao.
        private bool? LerDBDAtivo()
        {
            uint pid = 0;
            try
            {
                pid = PidDaFrente();
                if (pid == 0) return false;
                using (var process = Process.GetProcessById((int)pid))
                {
                    var processName = process.ProcessName;
                    return dbdProcessNames.Contains(processName) || ModoTeste.EhJogoDeTeste(processName);
                }
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                Erros.WarnLimitado("vigia-processo:" + ex.GetType().Name, "Vigia do primeiro plano: o processo da frente (pid " + pid + ") nao pode ser lido ("
                    + ex.GetType().Name + ": " + ex.Message + "); fica como estava e segue vigiando");
                return null;
            }
        }

        // Pid da janela da frente. So no teste (--diag-primeiro-plano) vem de um arquivo, pra reproduzir o processo que fecha
        private uint PidDaFrente()
        {
            var deTeste = ModoTeste.PidDaFrenteDeTeste();
            if (deTeste.HasValue) return deTeste.Value;
            var handle = GetForegroundWindow();
            if (handle == 0) return 0;
            GetWindowThreadProcessId(handle, out uint pid);
            return pid;
        }

        // 3h-9a: a janela da frente e deste processo (a principal, uma caixinha)? Erro = nao (fica a regra do jogo)
        private bool ProprioNaFrente()
        {
            try { return PidDaFrente() == (uint)Process.GetCurrentProcess().Id; }
            catch (Exception) { return false; }
        }

        private void HandleActiveWindow(bool isActive, bool proprio = false)
        {
            // 3h-9a (item 6): com a opcao ligada, fora do jogo os atalhos ficam presos, menos com o proprio app na frente
            // (la a aba precisa da tecla pra trocar um atalho)
            HandleHotkeys(isActive || (Settings.Default.AtalhosForaDoJogo && !proprio));
            AplicarForaDoJogo(isActive, proprio);
        }

        // 3h-10b (itens 1/2-B): "Esconder os overlays quando o jogo nao estiver em foco" (a opcao que ja existia, agora ligada de
        // fabrica). Na tela de quem joga os overlays aparecem com o jogo OU o proprio app na frente (quem configura precisa ver),
        // e o que esta no Mover nunca some. O PNG do OBS nao depende da janela estar na tela (ExportadorObs desenha o conteudo).
        // Esconder espera AtrasoEsconderMs: Alt+Tab rapido (sai e volta antes disso) nao pisca; mostrar e na hora.
        public static int AtrasoEsconderMs = 700;
        public static bool DeveMostrar(bool esconderLigado, bool jogo, bool proprio) => !esconderLigado || jogo || proprio;
        private System.Windows.Threading.DispatcherTimer esconderDepois;
        public bool EsconderPendente => esconderDepois?.IsEnabled == true; // o teste le

        private void AplicarForaDoJogo(bool jogo, bool proprio)
        {
            if (DeveMostrar(Settings.Default.IsHidingOverlaysMode, jogo, proprio))
            {
                esconderDepois?.Stop();
                SetOverlaysVisible(true);
                return;
            }
            if (esconderDepois == null)
            {
                esconderDepois = new System.Windows.Threading.DispatcherTimer();
                esconderDepois.Tick += (s, e) => { esconderDepois.Stop(); SetOverlaysVisible(false); };
            }
            esconderDepois.Stop();
            esconderDepois.Interval = TimeSpan.FromMilliseconds(Math.Max(1, AtrasoEsconderMs));
            esconderDepois.Start();
        }

        // 3h-9a (item 6): de fabrica os atalhos so valem com o jogo na frente (o vigia solta todos no Alt+Tab, pra F7/F8 sem
        // modificador nao sumirem dos outros programas). Com a opcao "atalhos fora do jogo", quem decide e o HandleActiveWindow
        private void HandleHotkeys(bool ligados)
        {
            if (ligados) HotKeysController.RegisterAllHotKeys();
            else HotKeysController.UnregisterAllHotKeys();
        }

        private void SetOverlaysVisible(bool isVisible)
        {
            // 3h-10b: o overlay no Mover fica na tela. O mapa tambem some fora do jogo (como antes da 3h-10b); o MapaSempreNaTela
            // da 3h-9c vale so pro "Esconder da minha tela" (EscalaOverlay.Opacidade), porque o mapa nao vai pro OBS
            bool V(Window w) => isVisible || EscalaOverlay.EmMovimento(w);
            if (KillerOverlayController.OverlayCriado) KillerOverlayController.Overlay.SetOverlayVisible(V(KillerOverlayController.Overlay)); // 3h-11: nao cria a janela dos ganchos
            MapOverlayController.Overlay.SetOverlayVisible(V(MapOverlayController.Overlay));
            if (DueloController.OverlayCriado) DueloController.Overlay.SetOverlayVisible(V(DueloController.Overlay));
            if (StreakController.OverlayCriado) StreakController.Overlay.SetOverlayVisible(V(StreakController.Overlay));
            if (FilaController.OverlayCriado) FilaController.Overlay.SetOverlayVisible(V(FilaController.Overlay));
        }

        private void HandleMapOverlayMoveMode()
        {
            if (MapOverlayController.Instance.CanBeMoved && !IsAppWindow())
            {
                MapOverlayMoveModeOff?.Invoke(this, new RoutedEventArgs());
            }
        }

        private void HandleKillerOverlayMoveMode()
        {
            if (KillerOverlayController.Instance.CanBeMoved && !IsAppWindow())
            {
                KillerOverlayMoveModeOff?.Invoke(this, new RoutedEventArgs());
            }
        }

        private void HandleDueloOverlayMoveMode()
        {
            if (DueloController.Instance.CanBeMoved && !IsAppWindow())
            {
                DueloOverlayMoveModeOff?.Invoke(this, new RoutedEventArgs());
            }
        }

        private void HandleStreakOverlayMoveMode()
        {
            if (StreakController.Instance.CanBeMoved && !IsAppWindow())
            {
                StreakOverlayMoveModeOff?.Invoke(this, new RoutedEventArgs());
            }
        }

        private string GetActiveWindowTitle()
        {
            const int nChars = 256;
            var sb = new StringBuilder(nChars);
            var handle = FrenteParaTeste?.Invoke() ?? GetForegroundWindow(); // 3h-10a: o teste finge a janela da frente

            return (GetWindowText(handle, sb, nChars) > 0) ? sb.ToString() : string.Empty;
        }
    }
}
