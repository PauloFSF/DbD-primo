using DBDOverlay.Core.Utils;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Diagnostics;

namespace DBDOverlay.Core.WindowControllers.DueloX1
{
    // Liga a logica do X1 (Duelo.cs) a configuracao, aos atalhos e ao overlay.
    // Nada aqui fala com a rede: placar e historico ficam so na configuracao local do usuario.
    public class DueloController
    {
        private static DueloController instance;
        private static DueloOverlayWindow overlay;
        private readonly Stopwatch relogio = Stopwatch.StartNew();

        public Duelo Duelo { get; }
        private bool canBeMoved;
        // 3h-9c: com "Ocultar na minha tela" ligado, o overlay em Mover aparece; mudou, reaplica a opacidade
        public bool CanBeMoved { get => canBeMoved; set { if (canBeMoved == value) return; canBeMoved = value; global::DBDOverlay.Core.Utils.EscalaOverlay.ReaplicarTodas(); } }
        public event EventHandler Mudou;

        public static DueloController Instance
        {
            get
            {
                if (instance == null) instance = new DueloController();
                return instance;
            }
        }

        public static DueloOverlayWindow Overlay
        {
            get
            {
                if (overlay == null) overlay = Core.Utils.GuardaFechar.Ligar(new DueloOverlayWindow()); // 3h-8c
                return overlay;
            }
        }

        public static bool OverlayCriado => overlay != null;

        private DueloController()
        {
            Duelo = new Duelo(() => relogio.ElapsedMilliseconds) { MenorTempoVence = Settings.Default.DueloMenorTempoVence };
            Duelo.CarregarHistorico(Settings.Default.DueloHistorico);
        }

        public string Nome1 => Duelo.NomeOuPadrao(Settings.Default.DueloNome1, 1);
        public string Nome2 => Duelo.NomeOuPadrao(Settings.Default.DueloNome2, 2);

        public void Avancar()
        {
            Duelo.MenorTempoVence = Settings.Default.DueloMenorTempoVence;
            var fase = Duelo.Avancar(Nome1, Nome2);
            Logger.Info($"X1: {fase} ({Duelo.Ms1Agora} ms x {Duelo.Ms2Agora} ms)");
            if (fase == FaseDuelo.Fim) GravarHistorico();
            Avisar();
        }

        public void ZerarRodada()
        {
            Duelo.ZerarRodada();
            Logger.Info("X1: round reset");
            Avisar();
        }

        public void ZerarPlacar()
        {
            Duelo.ZerarPlacar();
            Avisar();
        }

        public void LimparHistorico()
        {
            Duelo.LimparHistorico();
            GravarHistorico();
            Avisar();
        }

        public void Avisar() => Mudou?.Invoke(this, EventArgs.Empty);

        private void GravarHistorico()
        {
            Settings.Default.DueloHistorico = Duelo.HistoricoComoTexto();
            Settings.Default.Save();
        }
    }
}
