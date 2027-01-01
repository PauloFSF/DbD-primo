using DBDOverlay.Core.ImageProcessing;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using System.Windows.Forms;
using System.Windows.Input;

namespace DBDOverlay.Core.Hotkeys
{
    public static class HotKeysController
    {
        public static void RegisterAllHotKeys()
        {
            var readModifier = (ModifierKeys)Settings.Default.ReadModifier;
            var readKey = (Keys)Settings.Default.ReadKey;
            var nextModifier = (ModifierKeys)Settings.Default.NextMapModifier;
            var nextKey = (Keys)Settings.Default.NextMapKey;
            var previousModifier = (ModifierKeys)Settings.Default.PreviousMapModifier;
            var previousKey = (Keys)Settings.Default.PreviousMapKey;
            var screenshotsModifier = (ModifierKeys)Settings.Default.CreateScreenshotsModifier;
            var screenshotsKey = (Keys)Settings.Default.CreateScreenshotsKey;

            KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.Read, readModifier, readKey, PressedRead);
            KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.NextMap, nextModifier, nextKey, PressedNext);
            KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.PreviousMap, previousModifier, previousKey, PressedPrevious);
            if (Core.Utils.FuncoesAntigas.GanchosEX1) KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.CreateScreenshots, screenshotsModifier, screenshotsKey, PressedSaveImages); // 3h-11 parte 5: "salvar capturas" sai com os Ganchos
            if (Core.Utils.FuncoesAntigas.GanchosEX1) RegistrarAtalhosDuelo(); // 3h-11 (item 9): sem o X1 no menu, F9/F10 ficam livres
            RegistrarAtalhosStreak();
            RegistrarAtalhosFila();
            ConflitoAtalhos.Conferir(); // 3h-8c (achado 7): o jogo veio pra frente; algum atalho pode ter sido recusado agora
        }

        // 3h-5: fila de pedidos. +1/-1 em feitos do killer escolhido no streak; fora da fila nao faz nada. Tecla 0 = sem atalho.
        public static void RegistrarAtalhosFila()
        {
            var s = Settings.Default;
            Registrar(HotKeyType.FilaMais, s.FilaMaisModificador, s.FilaMaisTecla, (o, e) => { e.Log("Queue +1"); FilaController.Instance.Mais(); });
            Registrar(HotKeyType.FilaMenos, s.FilaMenosModificador, s.FilaMenosTecla, (o, e) => { e.Log("Queue -1"); FilaController.Instance.Menos(); });
        }

        // Streak (venci/perdi) e retrato (proximo/anterior). So com o jogo em primeiro plano, como os outros. Tecla 0 = sem atalho.
        public static void RegistrarAtalhosStreak()
        {
            var s = Settings.Default;
            Registrar(HotKeyType.StreakVenci, s.StreakVenciModificador, s.StreakVenciTecla, (o, e) => { e.Log("Streak win"); StreakController.Instance.Venci(); });
            Registrar(HotKeyType.StreakPerdi, s.StreakPerdiModificador, s.StreakPerdiTecla, (o, e) => { e.Log("Streak loss"); StreakController.Instance.Perdi(); });
            Registrar(HotKeyType.RetratoProximo, s.RetratoProximoModificador, s.RetratoProximoTecla, (o, e) => { e.Log("Portrait next"); StreakController.Instance.TrocarKiller(1); });
            Registrar(HotKeyType.RetratoAnterior, s.RetratoAnteriorModificador, s.RetratoAnteriorTecla, (o, e) => { e.Log("Portrait previous"); StreakController.Instance.TrocarKiller(-1); });

            // 3h-4b: +1, -1 (nao passa de 0), reset da sequencia, Set (caixinha) e zerar recorde (com confirmacao)
            Registrar(HotKeyType.StreakMais, s.StreakMaisModificador, s.StreakMaisTecla, (o, e) => { e.Log("Streak +1"); StreakController.Instance.Ajustar(1); });
            Registrar(HotKeyType.StreakMenos, s.StreakMenosModificador, s.StreakMenosTecla, (o, e) => { e.Log("Streak -1"); StreakController.Instance.Ajustar(-1); });
            Registrar(HotKeyType.StreakReset, s.StreakResetModificador, s.StreakResetTecla, (o, e) => { e.Log("Streak reset"); StreakController.Instance.Resetar(); });
            Registrar(HotKeyType.StreakSet, s.StreakSetModificador, s.StreakSetTecla, (o, e) => { e.Log("Streak set"); AbrirSet(); });
            Registrar(HotKeyType.StreakZerarRecorde, s.StreakZerarRecordeModificador, s.StreakZerarRecordeTecla, (o, e) => { e.Log("Streak best reset"); StreakController.Instance.ZerarRecorde(ConfirmarZerarRecorde); });
        }

        // A caixinha do Set e a pergunta do zerar recorde (janelas na frente, com foco). O modo de teste troca por respostas prontas.
        public static System.Action AbrirSet = () => UI.Windows.CaixaStreak.AbrirSet();
        public static System.Func<bool> ConfirmarZerarRecorde = () => UI.Windows.CaixaStreak.ConfirmarZerarRecorde();

        private static void Registrar(HotKeyType id, uint modificador, uint tecla, System.Action<object, KeyPressedEventArgs> acao)
        {
            if (tecla != 0) KeyboardHook.Instance.RegisterHotKey((int)id, (ModifierKeys)modificador, (Keys)tecla, acao);
        }

        // X1: avancar e zerar a rodada. Como os outros, so valem com o jogo em primeiro plano (WindowsServices).
        // Tecla 0 = sem atalho.
        public static void RegistrarAtalhosDuelo()
        {
            if (Settings.Default.DueloAvancarTecla != 0)
                KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.DueloAvancar, (ModifierKeys)Settings.Default.DueloAvancarModificador,
                    (Keys)Settings.Default.DueloAvancarTecla, PressedDueloAvancar);
            if (Settings.Default.DueloZerarTecla != 0)
                KeyboardHook.Instance.RegisterHotKey((int)HotKeyType.DueloZerar, (ModifierKeys)Settings.Default.DueloZerarModificador,
                    (Keys)Settings.Default.DueloZerarTecla, PressedDueloZerar);
        }

        private static void PressedDueloAvancar(object sender, KeyPressedEventArgs e)
        {
            e.Log("X1 advance");
            DueloController.Instance.Avancar();
        }

        private static void PressedDueloZerar(object sender, KeyPressedEventArgs e)
        {
            e.Log("X1 reset round");
            DueloController.Instance.ZerarRodada();
        }

        public static void UnregisterAllHotKeys()
        {
            KeyboardHook.Instance.UnregisterAllHotKeys();
        }

        public static void Dispose()
        {
            KeyboardHook.Instance.Dispose();
        }

        private static void PressedRead(object sender, KeyPressedEventArgs e)
        {
            e.Log("Read map");
            MapOverlayController.Instance.ChangeMap(ImageReader.Instance.GetMapInfo());
        }

        private static void PressedNext(object sender, KeyPressedEventArgs e)
        {
            e.Log("Next map");
            MapOverlayController.Instance.SwitchMapVariationToNext();
        }

        private static void PressedPrevious(object sender, KeyPressedEventArgs e)
        {
            e.Log("Previous map");
            MapOverlayController.Instance.SwitchMapVariationToPrevious();
        }

        private static void PressedSaveImages(object sender, KeyPressedEventArgs e)
        {
            e.Log("Save images");
            ImageReader.Instance.HandleSurvivors(Settings.Default.Is2v8Mode, true);
        }
    }
}
