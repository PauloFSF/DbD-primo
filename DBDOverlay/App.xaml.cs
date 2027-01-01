using DBDOverlay.Core.ImageProcessing;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Loading;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows;
using System;
using System.ComponentModel;
using System.Configuration;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows;
using System.Windows.Forms;
using Application = System.Windows.Application;

namespace DBDOverlay
{
    public partial class App : Application
    {
        // Instância única por Mutex: a segunda abertura só traz a primeira pra frente e sai.
        // Não mata processo nenhum (o original matava todo processo com o mesmo nome).
        private static Mutex instanciaUnica;
        private static bool donoDoMutex;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string className, string windowName);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        private const int SW_RESTORE = 9;

        protected override void OnStartup(StartupEventArgs e)
        {
            // 3h-8c: user.config estragado e guardado com outro nome ANTES de qualquer leitura de Settings (senao o app nao abre nunca)
            ConfigUsuario.Conferir();
            // 3h-11 etapa 2 (N8): exe de teste marca a pasta da configuracao dele, pra versao nova nunca importar dela
            try { ImportarConfig.MarcarSeTeste(ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath, Environment.GetCommandLineArgs()); }
            catch (Exception) { }
            // Modo de teste da grade: desenha e sai, sem Mutex, sem configuração, sem OCR
            if (ModoTeste.TentarGrade(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modos de teste da etapa 3c (partida, icones, HUD): mesma regra, desenham/calculam e saem
            if (ModoTestePartida.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modos de teste do X1 (etapa 3d): logica com relogio falso, desenho, atalho; mesma regra
            if (ModoTesteDuelo.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modos de teste do streak e do retrato (etapa 3f); mesma regra
            if (ModoTesteStreak.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modos de teste do estilo BR (etapa 3h-3a); mesma regra
            if (ModoTesteEstilo.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modo de teste do layout Compacto (etapa 3h-4a); mesma regra
            if (ModoTesteCompacto.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modo de teste da etapa 3h-4b (grade de retratos, reset/set/zerar recorde e atalhos); mesma regra
            if (ModoTeste3h4b.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modo de teste da etapa 3h-5 (fila de pedidos: logica, barra, aba e atalhos); mesma regra
            if (ModoTeste3h5.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modo de teste da etapa 3h-3b (prints das abas da janela BR, lista de controles, combos, nome PT/EN nos overlays)
            EscalaOverlay.Iniciar(); // 3h-7b
            if (ModoTeste3h7b.Tentar(e.Args)) { Shutdown(0); return; }
            if (ModoTesteTema.Tentar(e.Args)) { Shutdown(0); return; } // 3h-11 etapa 5: risco 7 do plano dos temas, mesma regra
            if (ModoTeste3h3b.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            // Modo de teste da etapa 3h-6 (PNGs pro OBS com o app minimizado, cena do OBS); mesma regra
            if (ModoTeste3h6.Tentar(e.Args))
            {
                Shutdown(0);
                return;
            }
            if (ModoTeste3h8c2.Tentar(e.Args)) { Shutdown(0); return; } // 3h-8c parte 2 (achado 6), mesma regra
            if (ModoTeste3h9b.Tentar(e.Args)) { Shutdown(0); return; } // 3h-9b, mesma regra
            if (ModoTeste3h9cNomes.Tentar(e.Args)) { Shutdown(0); return; } // 3h-9c (item 3), mesma regra
            if (ModoTeste3h10a.Tentar(e.Args)) { Shutdown(0); return; } // 3h-10a, mesma regra
            if (ModoTeste3h10b.Tentar(e.Args)) { Shutdown(0); return; } // 3h-10b, mesma regra
            if (ModoTeste3h11b.Tentar(e.Args)) { Shutdown(0); return; } // 3h-11 etapa 2, mesma regra
            ModoTeste.LerDiag(e.Args);
            ModoTesteTema.LerDiag(e.Args); // 3h-11 etapa 5: so com --diag-tema

            instanciaUnica = new Mutex(true, NomeApp.MutexInstancia, out donoDoMutex);
            if (!donoDoMutex)
            {
                if (!ModoTeste3h11b.MenuEscondido) TrazerPrimeiraInstancia(); // so teste: o teste sem janela nunca chama a outra
                Shutdown();
                return;
            }

            base.OnStartup(e);
            AplicarFonte();
            Initialize();
        }

        // Inter (OFL, embutida) como fonte padrão de toda janela e dica; os títulos pedem Space Grotesk no XAML
        private void AplicarFonte()
        {
            var fonte = (System.Windows.Media.FontFamily)FindResource("FonteInterface");
            System.Windows.Controls.Control.FontFamilyProperty.OverrideMetadata(typeof(Window), new FrameworkPropertyMetadata(fonte));
            System.Windows.Controls.Control.FontFamilyProperty.OverrideMetadata(typeof(System.Windows.Controls.ToolTip), new FrameworkPropertyMetadata(fonte));
            // Medido na 3b (--diag-fonte): só o OverrideMetadata deixava os textos em Segoe UI. Valor local na janela,
            // posto quando ela carrega, os filhos herdam; quem pede FonteTitulo no XAML continua com Space Grotesk.
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent,
                new RoutedEventHandler((s, e) => { if (s is Window j && j.ReadLocalValue(Window.FontFamilyProperty) == DependencyProperty.UnsetValue) j.FontFamily = fonte; }));
        }

        protected override void OnExit(ExitEventArgs e)
        {
            // Só quem criou solta. A segunda instância sai sem tocar no Mutex da primeira.
            if (donoDoMutex)
            {
                instanciaUnica.ReleaseMutex();
                donoDoMutex = false;
            }
            instanciaUnica?.Dispose();
            base.OnExit(e);
        }

        // 3h-10b: so o teste chama direto (a caixinha do Set/Zerar tinha o mesmo titulo e podia ser achada no lugar da principal)
        public static IntPtr AcharPrimeiraInstancia() => FindWindow(null, NomeApp.JanelaPrincipal);

        // 3h-11 etapa 2: mensagem da segunda abertura pra primeira ("mostra o menu"), que pode estar so na bandeja
        public static readonly int MsgAbrirMenu = RegisterWindowMessage("OverlayPrimo.AbrirMenu");
        [System.Runtime.InteropServices.DllImport("user32.dll", CharSet = System.Runtime.InteropServices.CharSet.Unicode)] private static extern int RegisterWindowMessage(string nome);
        [System.Runtime.InteropServices.DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr h, int msg, IntPtr w, IntPtr l, int flags, int ms, out IntPtr r);

        private static void TrazerPrimeiraInstancia()
        {
            var janela = AcharPrimeiraInstancia();
            if (janela == IntPtr.Zero) return;
            if (MsgAbrirMenu != 0) SendMessageTimeout(janela, MsgAbrirMenu, IntPtr.Zero, IntPtr.Zero, 0x2, 3000, out _); // 3h-11 etapa 2: sai da bandeja
            ShowWindow(janela, SW_RESTORE);
            SetForegroundWindow(janela);
        }

        private void Initialize()
        {
            Logger.Info("---Open Application---");
            // 3h-8c: erro que escapa vai pro log no nivel certo e nao fecha o app calado; overlay so fecha no Encerrar
            Erros.Ligar(this);
            GuardaFechar.AppEncerrando = () => DBDOverlay.UI.Windows.MainWindow.Encerrando;
            if (!ModoTeste3h11b.MenuEscondido) LoadingWindowController.Window.Show(); // so teste: sem a tela de carga

            var worker = new BackgroundWorker();
            worker.DoWork += (s, e) =>
            {
                PresetAction("Preparando o app", AddNumToSendKeys);
                PresetAction("Criando as pastas", FileSystem.CreateDefaultFolders);
                PresetAction("Carregando suas configurações", ReloadSettings);
                PresetAction("Conferindo o idioma do OCR", LanguagesManager.ConferirIdioma);
                PresetAction("Ligando o leitor de texto (OCR)", ImageReader.Instance.Initialize);
            };
            worker.RunWorkerCompleted += new RunWorkerCompletedEventHandler(FinishLoading);
            worker.RunWorkerAsync();
        }

        private void PresetAction(string message, Action action)
        {
            LoadingWindowController.Instance.SetStatus(message);
            // 3h-8c: um passo que falha vai pro log e nao impede os outros (antes o resto da carga sumia calado)
            try { action(); }
            catch (Exception ex) { Logger.Error("Carga: o passo \"" + message + "\" falhou: " + ex); }
        }

        private void FinishLoading(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null) Logger.Error("Carga: erro fora dos passos: " + e.Error);
            EstiloOverlay.AplicarDaConfiguracao(); // 3h-3a: estilo dos overlays da configuracao (padrao BR)
            TemaJanela.AplicarDaConfiguracao(); // 3h-11 etapa 5: tema da janela do programa (padrao Classico)
            if (ModoTesteTema.DepoisDoTema()) { Shutdown(0); return; } // so com --diag-tema
            Current.MainWindow = new MainWindow();
            LoadingWindowController.Window.Close();
            Current.MainWindow.ContentRendered += (s, a) => ModoTeste.GravarDiagFonte(Current.MainWindow);
            Current.MainWindow.ContentRendered += (s, a) => ModoTesteTema.JanelaPronta(); // so com --diag-tema-janela
            if (ModoTeste3h11b.MenuEscondido)
            {
                // so teste (3h-11 etapa 2 parte 4): o menu ganha o handle sem aparecer e sem foco; overlays desligados na memoria
                new System.Windows.Interop.WindowInteropHelper(Current.MainWindow).EnsureHandle();
                Settings.Default.DueloOverlayAberto = false; Settings.Default.StreakOverlayAberto = false; Settings.Default.FilaBarraAberta = false;
            }
            else Current.MainWindow.Show();
            HandleSidePanel();
            if (ModoTeste.DiagAbaX1)
            {
                Settings.Default.DueloOverlayAberto = true; // so memoria
                ((MainWindow)Current.MainWindow).MostrarAbaDuelo();
            }
            if (ModoTeste.DiagOverlays)
            {
                // 3h-8a: o teste de fechar liga todos os overlays (so na memoria, sem Save)
                Settings.Default.DueloOverlayAberto = true;
                Settings.Default.StreakOverlayAberto = true;
                Settings.Default.FilaBarraAberta = true;
            }
            if (Settings.Default.DueloOverlayAberto) DueloController.Overlay.Show();
            if (ModoTeste.DiagAbaStreak)
            {
                Settings.Default.StreakOverlayAberto = true; // so memoria
                ((MainWindow)Current.MainWindow).MostrarAbaStreak();
            }
            if (Settings.Default.StreakOverlayAberto) StreakController.Overlay.Show();
            if (Settings.Default.FilaBarraAberta) Core.WindowControllers.Fila.FilaController.Overlay.Show();
            if (ModoTeste.DiagOverlays)
            {
                KillerOverlayController.Overlay.ShowHooks();
                Core.WindowControllers.MapOverlay.MapOverlayController.Overlay.Show();
            }
            Core.Hotkeys.ConflitoAtalhos.Ligar(); // 3h-8c parte 3 (achado 7): avisa na aba o atalho repetido ou tomado
            WindowsServices.Instance.StartMonitoring();
            if (ModoTeste.DiagPastaObs != null) Core.Obs.ExportadorObs.Instance.Pasta = ModoTeste.DiagPastaObs; // so teste
            Core.Obs.ExportadorObs.Instance.Iniciar(); // 3h-6: PNGs dos overlays pro OBS (pasta local, sem rede)
            Erros.AppPronto = true;
            ModoTeste.RodarDiag3h8c3(); // 3h-8c parte 3: so com --diag-layout-ida-volta
            ModoTeste.RodarDiagErros(); // 3h-8c: so com --diag-excecao-repetida / --diag-erro-ui
            ModoTeste3h8c2.Rodar(); // 3h-8c parte 2: so com --diag-escala-no-ranking / --diag-layout-no-ranking
            ModoTeste3h9a.Rodar(); // 3h-9a: so com --diag-mudanca-no-ranking / --diag-rodinha
            ModoTeste3h9b.Rodar(); // 3h-9b: so com --diag-ranking-3h9b
            ModoTeste3h10a.Rodar(); // 3h-10a: so com --diag-3h10a
            ModoTeste3h10b.Rodar(); // 3h-10b: so com --diag-3h10b
            ModoTeste3h10c.Rodar(); // 3h-10c: so com --diag-3h10c
            ModoTeste3h10d.Rodar(); // 3h-10d: so com --diag-3h10d
            ModoTeste3h11b.Rodar(); // 3h-11 etapa 2: so com --diag-3h11b / --diag-bandeja-x
            ModoTeste3h11a.Rodar(); // 3h-11: so com --diag-3h11a
            ModoTeste3h11c.Rodar(); // 3h-11 etapa 3: so com --diag-3h11c
            ModoTeste3h9c.Rodar(); // 3h-9c: so com --diag-desinstalar / --diag-mover-oculto
        }

        private void HandleSidePanel()
        {
            if (!FuncoesAntigas.GanchosEX1) return; // 3h-11 (item 9): o painel lateral e dos Ganchos; nao cria a janela
            if (Settings.Default.IsSidePanelMode) KillerOverlayController.Window.ShowSidePanel();
            else KillerOverlayController.Window.HideSidePanel();
        }

        private void ReloadSettings()
        {
            string configPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
            if (!File.Exists(configPath))
            {
                // 3h-10b (L1#3): versao nova extraida em outra pasta = outro user.config; traz o da pasta usada por ultimo
                if (ImportarConfig.Tentar(configPath, Environment.GetCommandLineArgs())) Settings.Default.Reload();
                else Settings.Default.Upgrade();
                Settings.Default.Reload();
                Settings.Default.Save();
            }
            // 3h-10b (itens 1/2-B): "esconder fora do jogo" passou a vir ligado; quem ja tinha configuracao gravada (com ele
            // desligado, o padrao antigo) recebe ligado UMA vez. Depois da marca, vale a escolha da pessoa
            if (!Settings.Default.MigrouEsconderForaDoJogo)
            {
                Settings.Default.IsHidingOverlaysMode = true;
                Settings.Default.MigrouEsconderForaDoJogo = true;
                Settings.Default.Save();
                Logger.Info("3h-10b: esconder os overlays fora do jogo ligado (migracao de uma vez)");
            }
            // 3h-11 (item 6): o "esconder fora do jogo" voltou a vir DESLIGADO de fabrica; quem tem a v1.2 (ligado pela migracao
            // de cima) recebe desligado UMA vez. Depois da marca, se a pessoa religar, fica ligado
            if (!Settings.Default.MigrouEsconderDesligado)
            {
                Settings.Default.IsHidingOverlaysMode = false;
                Settings.Default.MigrouEsconderDesligado = true;
                Settings.Default.Save();
                Logger.Info("3h-11: esconder os overlays fora do jogo desligado (migracao de uma vez)");
            }
            // 3h-11 (item 9): Ganchos e timer, e X1, sairam do menu; quem usava recebe as chaves desligadas UMA vez
            if (!FuncoesAntigas.GanchosEX1 && !Settings.Default.MigrouSemGanchosX1)
            {
                Settings.Default.IsHookMode = false;
                Settings.Default.IsPostUnhookTimerMode = false;
                Settings.Default.IsSidePanelMode = false;
                Settings.Default.DueloOverlayAberto = false;
                Settings.Default.MigrouSemGanchosX1 = true;
                Settings.Default.Save();
                Logger.Info("3h-11: Ganchos e timer e X1 desligados (migracao de uma vez)");
            }
        }

        private void AddNumToSendKeys()
        {
            var info = typeof(SendKeys).GetField("keywords", BindingFlags.Static | BindingFlags.NonPublic);
            var oldKeys = (Array)info.GetValue(null);
            var elementType = oldKeys.GetType().GetElementType();
            var newKeys = Array.CreateInstance(elementType, oldKeys.Length + 10);
            Array.Copy(oldKeys, newKeys, oldKeys.Length);
            for (int i = 0; i < 10; i++)
            {
                var newItem = Activator.CreateInstance(elementType, "NUMPAD" + i, (int)Keys.NumPad0 + i);
                newKeys.SetValue(newItem, oldKeys.Length + i);
            }
            info.SetValue(null, newKeys);
        }

    }
}
