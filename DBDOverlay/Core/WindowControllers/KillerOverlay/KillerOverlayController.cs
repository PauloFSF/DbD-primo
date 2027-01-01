using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.Utils;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Application = System.Windows.Application;

namespace DBDOverlay.Core.WindowControllers.KillerOverlay
{
    // Liga a leitura da tela (amostras) a logica da Partida e pinta as plaquinhas.
    // A contagem e o timer moram em Partida.cs; aqui so tem tela.
    public class KillerOverlayController
    {
        private bool canBeMoved;
        // 3h-9c: com "Ocultar na minha tela" ligado, o overlay em Mover aparece; mudou, reaplica a opacidade
        public bool CanBeMoved { get => canBeMoved; set { if (canBeMoved == value) return; canBeMoved = value; global::DBDOverlay.Core.Utils.EscalaOverlay.ReaplicarTodas(); } }
        private static KillerOverlayController instance;
        private static KillerOverlayWindow killerOverlay;
        private static KillerOverlayWindow killerOverlayWindow;

        private readonly Partida partida;
        private readonly Stopwatch relogio = Stopwatch.StartNew();
        private readonly DispatcherTimer pintor;
        private readonly char delimiter;

        public static KillerOverlayController Instance
        {
            get
            {
                if (instance == null) instance = new KillerOverlayController();
                return instance;
            }
        }

        public static KillerOverlayWindow Overlay
        {
            get
            {
                if (killerOverlay == null) killerOverlay = Core.Utils.GuardaFechar.Ligar(new KillerOverlayWindow()); // 3h-8c
                return killerOverlay;
            }
        }

        // 3h-6: o exportador do OBS pergunta sem criar a janela
        public static bool OverlayCriado => killerOverlay != null;

        public static KillerOverlayWindow Window
        {
            get
            {
                if (killerOverlayWindow == null) killerOverlayWindow = Core.Utils.GuardaFechar.Ligar(new KillerOverlayWindow(false)); // 3h-8c
                return killerOverlayWindow;
            }
        }

        public long Agora => relogio.ElapsedMilliseconds;

        public KillerOverlayController()
        {
            delimiter = 0.1.ToString().ReplaceRegex(@"\d", string.Empty).FirstOrDefault();
            var is2v8 = Settings.Default.Is2v8Mode;
            partida = new Partida(is2v8 ? 8 : 4, RegrasPartida.Padrao(is2v8));
            pintor = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(100) };
            pintor.Tick += (s, e) => Pintar();
            pintor.Start();
        }

        // Chamado pelo ImageReader (thread de fundo), uma vez por sobrevivente por leitura.
        public void Amostra(int index, double hookSimilarity, Dictionary<string, double> terminalStates)
        {
            if (index >= partida.Quantidade) return;
            var melhor = terminalStates.OrderByDescending(x => x.Value).FirstOrDefault();
            var eventos = partida.Amostra(index, hookSimilarity, melhor.Key, melhor.Value, Agora);
            foreach (var ev in eventos)
            {
                Logger.Info($"--- Survivor {index}: {ev} (hook {hookSimilarity * 100} %, {melhor.Key} {melhor.Value * 100} %)");
            }
        }

        // Comeco de partida visto por outro caminho (mapa novo reconhecido no modo automatico).
        public void NovaPartidaDetectada()
        {
            if (!Settings.Default.ZerarNoFimDaPartida || !partida.AlgumaCoisaMarcada()) return;
            Logger.Info("--- New match detected by the map reader: overlay reset");
            partida.Zerar();
            Pintar();
        }

        public void SetTimers() => Pintar();

        public void ResetSurvivors()
        {
            var is2v8 = Settings.Default.Is2v8Mode;
            partida.Reconfigurar(is2v8 ? 8 : 4, RegrasPartida.Padrao(is2v8));
            Pintar();
        }

        private void Pintar()
        {
            if (partida.Tique(Agora, Settings.Default.ZerarNoFimDaPartida))
            {
                Logger.Info("--- Match end (all survivors finished): overlay reset");
            }
            if (Settings.Default.IsHookMode || Settings.Default.IsPostUnhookTimerMode)
                if (killerOverlay != null) PintarJanela(killerOverlay);
            if (Settings.Default.IsSidePanelMode)
                if (killerOverlayWindow != null) PintarJanela(killerOverlayWindow);
        }

        private void PintarJanela(KillerOverlayWindow janela)
        {
            var agora = Agora;
            var escala = EscalaHud.Valida(Settings.Default.EscalaHud);
            var is2v8 = Settings.Default.Is2v8Mode;
            for (int i = 0; i < partida.Quantidade; i++)
            {
                var s = partida.Ler(i);
                var t = partida.Timer(i, agora);
                AplicarVisual(janela, i, s.Ganchos, t, escala, is2v8, delimiter);
            }
        }

        // 3h-3a: cores do estilo do overlay (Palette.Ov*; Primo = as de antes, BR = EstiloBR.xaml). Visual do design (design\LEIAME.md, secao 2): gancho 0 apagado, 1 branco, 2+ vermelho;
        // timer latao so na janela de resistencia. Tambem usado pelo modo de teste --teste-hud.
        public static void AplicarVisual(KillerOverlayWindow janela, int i, int ganchos, VisualTimer t, int escala, bool is2v8, char delimitador)
        {
            var k = EscalaHud.Valida(escala) / 100.0;
            var gancho = janela.GetHooksLabel((SurvivorNumber)(i + 1));
            var timer = janela.GetTimerLabel((SurvivorNumber)(i + 1));
            if (gancho == null || timer == null) return;

            Definir(gancho, ganchos.ToString(),
                ganchos >= 2 ? Palette.OvAlertaBrush : Palette.OvPlaquinhaBrush,
                ganchos == 0 ? Palette.OvTexto2Brush : Palette.OvTextoBrush,
                (is2v8 ? 16 : 20) * k);

            var texto = t.Fase == FaseTimer.Resistencia || t.Fase == FaseTimer.Contando
                ? t.Segundos.ToString("0.0").Replace('.', delimitador).Replace(',', delimitador)
                : $"0{delimitador}0";
            bool latao = t.Fase == FaseTimer.Resistencia;
            Definir(timer, texto, latao ? Palette.OvDestaqueBrush : Palette.OvPlaquinhaBrush, latao ? Palette.OvDestaqueTextoBrush : Palette.OvTextoBrush,
                (is2v8 ? 12 : 16) * k);
        }

        private static void Definir(Label label, string texto, SolidColorBrush fundo, SolidColorBrush frente, double tamanho)
        {
            if (!Equals(label.Content as string, texto)) label.Content = texto;
            if (label.Foreground != frente) label.Foreground = frente;
            if (Math.Abs(label.FontSize - tamanho) > 0.01) label.FontSize = tamanho;
            label.ApplyTemplate();
            var borda = label.GetBorder();
            if (borda != null && borda.Background != fundo) borda.Background = fundo;
        }

        // noite a 88% (LEIAME secao 2)
        private static SolidColorBrush plaquinha;
        public static SolidColorBrush PlaquinhaBrush
        {
            get
            {
                if (plaquinha == null)
                {
                    var c = Palette.NoiteBrush.Color;
                    plaquinha = new SolidColorBrush(Color.FromArgb(224, c.R, c.G, c.B));
                    plaquinha.Freeze();
                }
                return plaquinha;
            }
        }
    }
}
