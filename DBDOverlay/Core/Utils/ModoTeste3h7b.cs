using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows;
using System;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Modo de teste da etapa 3h-7b (tamanho igual a referencia, escala por overlay, "Ocultar na minha tela").
    // Roda numa COPIA do exe (a configuracao e a da copia); sem gravar streak/fila. Grava em <saida>:
    //   obs\*.png (o que o OBS le), base\*.png (copia no fim da fase base), oculto\*.png (depois do streak mudar com a
    //   chave ligada), vivo_*.png (print da TELA na regiao da janela do streak, sobre um fundo bege nosso) e 3h7b.txt.
    //   --teste-3h7b <retratos> <saida> [--layout X] [--tela <altura DIP>] [--escala-streak N] [--escala-fila N]
    //                [--nome-streak S] [--sem-vivo]
    public static class ModoTeste3h7b
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h7b");
            if (i < 0) return false;
            ModoTeste.LerFrente(args); // 3h-10f3: --diag-primeiro-plano <arquivo> = quem esta na frente (o teste escolhe; o app esconde os overlays fora do jogo)
            FilaController.SemGravar = true;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            string Arg(string n, string padrao) { int j = Array.IndexOf(args, n); return j >= 0 && j + 1 < args.Length ? args[j + 1] : padrao; }
            var saida = args[i + 2];
            Directory.CreateDirectory(saida);
            // 3h-11 etapa 2: texto e tamanho do BEST so na memoria (o PNG do OBS com o BEST mudado)
            if (args.Contains("--texto-best")) Settings.Default.StreakTextoBest = Arg("--texto-best", "");
            if (args.Contains("--tamanho-best")) Settings.Default.StreakBestTamanho = int.Parse(Arg("--tamanho-best", "100"));
            var o = new StringBuilder();
            try
            {
                Rodar(args[i + 1], saida, Arg("--layout", EstiloOverlay.CompactoFiel), Arg("--tela", null), int.Parse(Arg("--escala-streak", "100")),
                      int.Parse(Arg("--escala-fila", "100")), Arg("--nome-streak", ""), !args.Contains("--sem-vivo"), o);
            }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(saida, "3h7b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static void L(StringBuilder o, string chave, object valor) => o.Append(chave).Append(' ').Append(valor).Append('\n');
        private static string Ret(Window w) => $"{w.Left:0.##} {w.Top:0.##} {w.Width:0.##} {w.Height:0.##}";

        private static void Rodar(string retratos, string saida, string layout, string tela, int escStreak, int escFila, string nomeStreak, bool vivo, StringBuilder o)
        {
            if (tela != null) EscalaOverlay.AlturaTelaForcada = double.Parse(tela, System.Globalization.CultureInfo.InvariantCulture);
            var s = Settings.Default;
            s.RetratosPasta = retratos;
            s.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            s.LayoutCartao = layout;
            s.RankingRodizio = false;
            s.StreakOverlayAberto = true; s.StreakMostrarContador = true; s.StreakMostrarRetrato = true;
            s.FilaBarraAberta = true;
            s.IsHookMode = true; s.IsPostUnhookTimerMode = true; s.Is2v8Mode = false;
            s.DueloOverlayAberto = true;
            s.StreakOverlayRect = string.Empty; s.FilaOverlayRect = string.Empty; s.KillerOverlayRect = string.Empty; s.DueloOverlayRect = string.Empty;
            s.FilaPedidos = "the-nightmare=645/673;the-legion=45/90;the-trapper=0/157"; // soma 230, como o print de referencia
            s.CompactoTamanho = escStreak; s.FilaEscala = escFila; s.GanchosEscala = 100; s.DueloEscala = 100;
            s.NomeDoStreak = nomeStreak;
            s.OcultarNaMinhaTela = false;
            s.NomeKillerIdioma = "EN";
            Killers.AplicarIdiomaDosNomes("EN");
            L(o, "layout", EstiloOverlay.NormalizarLayout(layout));
            L(o, "tela", $"{SystemParameters.PrimaryScreenHeight} usada {EscalaOverlay.AlturaTela} Tela {EscalaOverlay.Tela:0.#####} fator_obs {ExportadorObs.Fator:0.#####}");
            L(o, "escalas", $"streak={EscalaOverlay.Porcento(EscalaOverlay.Streak)} fila={EscalaOverlay.Porcento(EscalaOverlay.Fila)}");

            var ex = ExportadorObs.Instance;
            ex.Pasta = Path.Combine(saida, "obs");
            ex.LimparAoFechar = false; // 3h-8c parte 4: o teste le os PNGs depois de fechar
            foreach (var d in new[] { ex.Pasta, Path.Combine(saida, "base"), Path.Combine(saida, "oculto") })
                if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d)) File.Delete(f);

            Window principal;
            try { principal = new MainWindow(); } catch (Exception) { principal = new Window { Title = NomeApp.JanelaPrincipal, Width = 400, Height = 300 }; }
            Application.Current.MainWindow = principal;
            principal.Show();
            principal.WindowState = WindowState.Minimized;
            StreakController.Instance.EscolherKiller("the-legion");
            StreakController.Instance.Definir("6", "7");

            // fundo bege nosso atras do streak (o print da tela mede so o que a janela do overlay desenha)
            Window fundo = null;
            var streak = StreakController.Overlay;
            if (vivo)
            {
                fundo = new Window { WindowStyle = WindowStyle.None, ResizeMode = ResizeMode.NoResize, ShowInTaskbar = false, Topmost = true, ShowActivated = false,
                    Background = new SolidColorBrush(Color.FromRgb(200, 180, 160)), Left = streak.Left - 40, Top = streak.Top, Width = streak.Width + 80, Height = streak.Height + 40, Title = "fundo 3h7b" };
                fundo.Show();
            }
            streak.Show();
            var fila = FilaController.Overlay; fila.Show();
            var ganchos = KillerOverlayController.Overlay; ganchos.ShowHooks(); ganchos.ShowTimer();
            var x1 = DueloController.Overlay; x1.Show();
            Bombear(400);
            if (fundo != null) { fundo.Left = streak.Left - 40; fundo.Top = Math.Max(0, streak.Top); fundo.Width = streak.Width + 80; fundo.Height = streak.Height + 40; streak.Topmost = false; streak.Topmost = true; }
            L(o, "janela_streak", Ret(streak)); L(o, "janela_fila", Ret(fila)); L(o, "janela_ganchos", Ret(ganchos)); L(o, "janela_x1", Ret(x1));
            if (StreakController.Overlay.CartaoAtual is UI.Windows.Overlays.CartaoBRBase c)
                L(o, "cartao", $"{c.GetType().Name} transform={(c.LayoutTransform as ScaleTransform)?.ScaleX:0.#####} compacto_escala={(c as UI.Windows.Overlays.CartaoCompacto)?.Escala:0.#####}");
            // 3h-11 etapa 2 parte 3 (N1): quadrados (glifo 0) no BEST e no cartao inteiro, pelo que o WPF desenhou
            if (StreakController.Overlay.CartaoAtual is UI.Windows.Overlays.CartaoCompacto cg)
            {
                int nd = 0, gl = 0, ndc = 0, glc = 0; ModoTeste3h11b.Glifos(cg.EtiquetaPB, ref nd, ref gl); ModoTeste3h11b.Glifos(cg, ref ndc, ref glc);
                L(o, "glifos", $"best_notdef={nd} best_glifos={gl} cartao_notdef={ndc} cartao_glifos={glc}");
            }
            // 3h-8b: onde estao o titulo e o retrato (DIP da janela) e a escala do Windows, pro teste de nitidez
            L(o, "dpi", VisualTreeHelper.GetDpi(streak).DpiScaleX.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture));
            if (StreakController.Overlay.CartaoAtual is UI.Windows.Overlays.CartaoBRBase c8)
            {
                L(o, "reg_nome_streak", Caixa(streak, (c8 as UI.Windows.Overlays.CartaoCompacto)?.NomeStreakTexto));
                L(o, "reg_nome", Caixa(streak, c8.NomeTexto));
                L(o, "reg_retrato", Caixa(streak, c8.RetratoImagem));
                L(o, "reg_retrato_pai", Caixa(streak, c8.RetratoImagem == null ? null : VisualTreeHelper.GetParent(c8.RetratoImagem) as FrameworkElement));
                L(o, "retrato_px", c8.RetratoImagem?.Source is System.Windows.Media.Imaging.BitmapSource b8 ? $"{b8.PixelWidth}x{b8.PixelHeight}" : "-");
                L(o, "efeito", $"nome={c8.NomeTexto?.Effect != null} nome_streak={(c8 as UI.Windows.Overlays.CartaoCompacto)?.NomeStreakTexto?.Effect != null} retrato={ComEfeito(c8.RetratoImagem, c8)}");
            }

            ex.Iniciar();
            Bombear(2500);
            ex.Passo();
            Copiar(ex.Pasta, Path.Combine(saida, "base"));
            foreach (var f in ex.Fontes) L(o, "ret_" + f.Nome, $"{f.Retangulo1080.X} {f.Retangulo1080.Y} {f.Retangulo1080.Width} {f.Retangulo1080.Height}");
            L(o, "opacidade_base", Opacidades(streak, fila, ganchos, x1));
            L(o, "frente_lida", ModoTeste.PidDaFrenteDeTeste()?.ToString() ?? "-"); // 3h-10f3

            if (vivo)
            {
                Bombear(300);
                Print(streak, Path.Combine(saida, "vivo_streak.png"), o, "vivo_streak");
                streak.MostrarMoldura(true); Bombear(300);
                Print(streak, Path.Combine(saida, "vivo_streak_mover.png"), o, "vivo_mover");
                streak.MostrarMoldura(false); Bombear(200);
            }

            // ---------- ocultar geral: janelas somem da tela; o PNG continua e acompanha o streak ----------
            int escritasAntes = ex.Fontes.First(f => f.Nome == "streak").Escritas;
            EscalaOverlay.DefinirOculto(true);
            Bombear(600);
            L(o, "opacidade_oculto", Opacidades(streak, fila, ganchos, x1));
            if (vivo) Print(streak, Path.Combine(saida, "vivo_oculto.png"), o, "vivo_oculto");
            StreakController.Instance.Ajustar(+3);
            Bombear(1600);
            Copiar(ex.Pasta, Path.Combine(saida, "oculto"));
            L(o, "streak_oculto", $"{StreakController.Instance.Streak.Atual} escritas {escritasAntes}->{ex.Fontes.First(f => f.Nome == "streak").Escritas}");
            EscalaOverlay.DefinirOculto(false);
            Bombear(300);
            L(o, "opacidade_volta", Opacidades(streak, fila, ganchos, x1));

            // ---------- ganchos e X1: a escala muda a janela na proporcao ----------
            var g0 = Ret(ganchos); var x0 = Ret(x1);
            EscalaOverlay.Definir(EscalaOverlay.Ganchos, 150); EscalaOverlay.Definir(EscalaOverlay.X1, 50);
            Bombear(200);
            L(o, "ganchos_150", g0 + " -> " + Ret(ganchos)); L(o, "x1_50", x0 + " -> " + Ret(x1));
            EscalaOverlay.Definir(EscalaOverlay.Ganchos, 100); EscalaOverlay.Definir(EscalaOverlay.X1, 100);
            ex.Parar();
            fundo?.Close();
            L(o, "fim", "ok");
        }

        // 3h-8b: retangulo do elemento em DIP da janela ("-" = sem elemento ou escondido)
        private static string Caixa(Window w, FrameworkElement e)
        {
            if (e == null || !e.IsVisible) return "-";
            var r = e.TransformToAncestor(w).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0:0.###} {1:0.###} {2:0.###} {3:0.###}", r.X, r.Y, r.Width, r.Height);
        }

        // 3h-8b: algum elemento do retrato ate o cartao (o retrato inclusive, o cartao nao) tem Effect?
        private static bool ComEfeito(DependencyObject e, DependencyObject ate)
        {
            for (var p = e; p != null && p != ate; p = VisualTreeHelper.GetParent(p)) if (p is UIElement u && u.Effect != null) return true;
            return false;
        }

        private static string Opacidades(params Window[] ws) => string.Join(" ", ws.Select(w => $"{w.GetType().Name}={w.Opacity:0.##}/{(w.IsVisible ? "vis" : "invis")}"));

        // Print da TELA (o que o usuario ve) na regiao da janela, mais 40 px de bege em volta
        private static void Print(Window w, string arq, StringBuilder o, string chave)
        {
            var h = new WindowInteropHelper(w).Handle;
            GetWindowRect(h, out var r);
            int x = r.Left - 40, y = Math.Max(0, r.Top), wd = r.Right - r.Left + 80, ht = r.Bottom - Math.Max(0, r.Top) + 20;
            using (var bmp = new System.Drawing.Bitmap(wd, ht))
            {
                using (var g = System.Drawing.Graphics.FromImage(bmp)) g.CopyFromScreen(x, y, 0, 0, new System.Drawing.Size(wd, ht));
                bmp.Save(arq, System.Drawing.Imaging.ImageFormat.Png);
            }
            L(o, chave, $"{x} {y} {wd} {ht} janela_px {r.Left} {r.Top} {r.Right - r.Left} {r.Bottom - r.Top}");
        }

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);

        private static void Copiar(string de, string para)
        {
            Directory.CreateDirectory(para);
            foreach (var f in Directory.GetFiles(de, "*.png")) File.Copy(f, Path.Combine(para, Path.GetFileName(f)), true);
        }

        private static void Bombear(int ms)
        {
            var f = new DispatcherFrame();
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
            t.Tick += (s, e) => { t.Stop(); f.Continue = false; };
            t.Start();
            Dispatcher.PushFrame(f);
        }
    }
}
