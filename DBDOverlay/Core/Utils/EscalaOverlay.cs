using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DBDOverlay.Core.Utils
{
    // Etapa 3h-7b: tamanho de cada overlay (50-150%) e a chave geral "Ocultar na minha tela".
    // Tamanho: 100% = o tamanho da referencia numa tela de 1080p. Cada peca e desenhada em px de 1080p (vezes o fator
    // da peca) e a janela ganha Tela = altura da tela em DIP / 1080. O PNG do OBS sai em DIP x 1080 / altura da tela em
    // DIP, entao o PNG = desenho x escala, igual em qualquer escala do Windows (100%, 125%, 140%...).
    // Ocultar: Opacity 0 nas janelas dos overlays (a janela continua viva e desenhando). O PNG do OBS desenha o
    // conteudo da janela, que nao herda a opacidade da janela, entao a live continua igual.
    public static class EscalaOverlay
    {
        public const int Min = 50, Max = 150;
        public const string Streak = "streak", Fila = "fila", Ganchos = "ganchos", X1 = "x1";

        // teste: finge outra escala do Windows (null = a tela de verdade)
        public static double? AlturaTelaForcada;
        public static double AlturaTela => AlturaTelaForcada ?? SystemParameters.PrimaryScreenHeight;
        public static double Tela => Math.Max(1, AlturaTela) / 1080.0;

        public static int Limitar(int p) => Math.Max(Min, Math.Min(Max, p));

        // O Streak usa a configuracao antiga do Compacto (CompactoTamanho): o valor salvo continua valendo, agora pra
        // todos os layouts do streak
        public static int Porcento(string overlay)
        {
            var s = Settings.Default;
            switch (overlay)
            {
                case Streak: return Limitar(s.CompactoTamanho);
                case Fila: return Limitar(s.FilaEscala);
                case Ganchos: return Limitar(s.GanchosEscala);
                case X1: return Limitar(s.DueloEscala);
            }
            return 100;
        }

        public static double Fator(string overlay) => Porcento(overlay) / 100.0;

        // overlay, de (%), para (%)
        public static event Action<string, int, int> Mudou;

        public static void Definir(string overlay, int porcento)
        {
            var para = Limitar(porcento);
            var de = Porcento(overlay);
            var s = Settings.Default;
            switch (overlay)
            {
                case Streak: s.CompactoTamanho = para; break;
                case Fila: s.FilaEscala = para; break;
                case Ganchos: s.GanchosEscala = para; break;
                case X1: s.DueloEscala = para; break;
                default: return;
            }
            s.Save();
            if (de != para) Mudou?.Invoke(overlay, de, para);
        }

        // ---------- ocultar na minha tela (chave geral) ----------
        public static bool Oculto => Settings.Default.OcultarNaMinhaTela;
        public static event Action OcultarMudou;

        public static double Opacidade(double normal) => Oculto ? 0 : normal;

        // 3h-9c (item 4a): o overlay com o Mover ligado aparece na tela mesmo oculto, senao nao da pra ver nem arrastar.
        // Desligada a chave, nada muda (Opacidade devolve 'normal'). Quem chama ReaplicarTodas sao os 5 controllers, quando
        // o CanBeMoved muda.
        public static double Opacidade(Window w, double normal) => Oculto && !EmMovimento(w) && !(w is MapOverlayWindow && MapaSempreNaTela) ? 0 : normal;

        // 3h-9c (item 4b, escolha "A"): o mapa nao vai pro OBS, entao com a chave ligada ele FICA na tela do jogador (antes
        // sumia de todo lugar). false = a regra antiga, da 3h-7b (o teste usa pro par negativo).
        public static bool MapaSempreNaTela = true;

        public static bool EmMovimento(Window w) =>
            (w is StreakOverlayWindow && StreakController.Instance.CanBeMoved) || (w is FilaOverlayWindow && FilaController.Instance.CanBeMoved)
            || (w is KillerOverlayWindow && KillerOverlayController.Instance.CanBeMoved) || (w is DueloOverlayWindow && DueloController.Instance.CanBeMoved)
            || (w is MapOverlayWindow && Core.WindowControllers.MapOverlay.MapOverlayController.Instance.CanBeMoved);

        public static void ReaplicarTodas()
        {
            if (Application.Current == null || !Application.Current.Dispatcher.CheckAccess()) return;
            foreach (Window w in Application.Current.Windows) Aplicar(w);
        }

        public static bool EhOverlay(Window w) =>
            w is StreakOverlayWindow || w is FilaOverlayWindow || w is KillerOverlayWindow || w is DueloOverlayWindow || w is MapOverlayWindow;

        public static void Aplicar(Window w)
        {
            if (!EhOverlay(w)) return;
            w.Opacity = Opacidade(w, w is MapOverlayWindow ? Settings.Default.MapOverlayOpacity / 100.0 : 1);
        }

        public static void DefinirOculto(bool sim)
        {
            Settings.Default.OcultarNaMinhaTela = sim;
            Settings.Default.Save();
            foreach (Window w in Application.Current.Windows) Aplicar(w);
            OcultarMudou?.Invoke();
        }

        private static bool iniciado;

        // Chamado uma vez no inicio do app: toda janela de overlay que abrir ja nasce oculta ou nao; a escala que muda
        // redimensiona a janela do overlay
        public static void Iniciar()
        {
            if (iniciado) return;
            iniciado = true;
            EventManager.RegisterClassHandler(typeof(Window), FrameworkElement.LoadedEvent, new RoutedEventHandler((s, e) => { if (s is Window w) Aplicar(w); }));
            Mudou += (o, de, para) =>
            {
                if (o == Streak && StreakController.OverlayCriado) StreakController.Overlay.TrocarArranjo();
                if (o == Fila && FilaController.OverlayCriado) FilaController.Overlay.AplicarEscala();
                if (o == Ganchos && KillerOverlayController.OverlayCriado) { var w = KillerOverlayController.Overlay; Redimensionar(w, de, para); w.SaveBounds(); }
                if (o == X1 && DueloController.OverlayCriado) { var w = DueloController.Overlay; Redimensionar(w, de, para); w.SaveBounds(); }
            };
        }

        // Ganchos e X1 nao tem referencia de tamanho: a escala muda a janela a partir do tamanho que ela tem (preso no
        // canto de cima a esquerda). 100% = o tamanho de antes da 3h-7b.
        public static void Redimensionar(Window w, int de, int para)
        {
            double r = para / (double)Math.Max(1, de);
            w.Width = Math.Round(w.Width * r); w.Height = Math.Round(w.Height * r);
        }

        // ---------- controles simples pras abas (o painel novo e a 3h-7c) ----------
        private static readonly Brush Claro = new SolidColorBrush(Color.FromRgb(0xE3, 0xE5, 0xE9));

        public static FrameworkElement Controle(string overlay, string rotulo)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 8) };
            sp.Children.Add(new TextBlock { Text = rotulo, Foreground = Claro, FontSize = 14, Width = 210, VerticalAlignment = VerticalAlignment.Center });
            var valor = new TextBlock { Foreground = Claro, FontSize = 14, Width = 48, Margin = new Thickness(10, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            var sl = new Slider { Minimum = Min, Maximum = Max, TickFrequency = 5, IsSnapToTickEnabled = true, Width = 220, VerticalAlignment = VerticalAlignment.Center,
                Value = Porcento(overlay), Name = "Escala" + overlay.Substring(0, 1).ToUpperInvariant() + overlay.Substring(1) + "Slider" };
            if (Application.Current.TryFindResource("SliderStyle") is Style st && st.TargetType.IsAssignableFrom(typeof(Slider))) sl.Style = st;
            valor.Text = $"{sl.Value:0}%";
            sl.ValueChanged += (s, e) => { valor.Text = $"{sl.Value:0}%"; Definir(overlay, (int)Math.Round(sl.Value)); };
            sp.Children.Add(sl); sp.Children.Add(valor);
            sp.Tag = "escala:" + overlay;
            return sp;
        }

        public static FrameworkElement ControleOcultar()
        {
            var cb = new CheckBox
            {
                // 3h-9c (item 4c): texto provisorio, mais facil de achar (a revisao do texto e de quem cuida do design)
                Content = "Só no OBS: some da minha tela, a live continua mostrando", Foreground = Claro, FontSize = 14, Margin = new Thickness(10, 8, 10, 8),
                IsChecked = Oculto, Name = "OcultarNaMinhaTelaCheckBox",
                ToolTip = "Esconde os overlays na sua tela. As imagens do OBS continuam sendo gravadas, então a live continua mostrando. O overlay com \"Mover\" ligado aparece, pra você posicionar. O mapa não vai pro OBS, então ele continua na sua tela.",
            };
            cb.Checked += (s, e) => { if (!Oculto) DefinirOculto(true); };
            cb.Unchecked += (s, e) => { if (Oculto) DefinirOculto(false); };
            OcultarMudou += () => cb.IsChecked = Oculto; // 3h-10b: a mesma chave tambem mora na aba Streak; uma muda a outra
            return cb;
        }

        public static FrameworkElement ControleNomeStreak()
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 8, 10, 8) };
            sp.Children.Add(new TextBlock { Text = "Nome do streak (ex.: 4K); vazio = some", Foreground = Claro, FontSize = 14, Width = 280, VerticalAlignment = VerticalAlignment.Center });
            var tb = new TextBox { Width = 160, Height = 28, FontSize = 14, MaxLength = 24, Text = Settings.Default.NomeDoStreak ?? "", Name = "NomeDoStreakTextBox" };
            tb.TextChanged += (s, e) =>
            {
                Settings.Default.NomeDoStreak = tb.Text.Trim();
                Settings.Default.Save();
                if (StreakController.OverlayCriado) StreakController.Overlay.PintarAgora();
            };
            sp.Children.Add(tb);
            return sp;
        }
    }
}
