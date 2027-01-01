using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Modo de teste da etapa 3h-6 (PNGs pro OBS e cena do OBS). Sem Mutex, sem OCR, sem gravar streak/fila (SemGravar);
    // roda numa copia do exe (a configuracao e a da copia). O app de verdade: janela principal MINIMIZADA e as janelas
    // dos overlays ESCONDIDAS; o exportador grava em <saida>\obs. Cada fase grava "fase <nome> <epoch ms> <escritas>" pro
    // conferir_3h6.py comparar com o que ele viu no disco enquanto o teste rodava.
    //   --teste-3h6 <pasta retratos> <saida> [--layout <nome>] [--rapido] [--esconder-app] [--fila-desligada]
    public static class ModoTeste3h6
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h6");
            if (i < 0) return false;
            ModoTeste.LerFrente(args); // 3h-10f: --diag-primeiro-plano <arquivo> = quem esta na frente (o teste escolhe)
            esconderApp = args.Contains("--esconder-app");
            filaDesligada = args.Contains("--fila-desligada"); // 3h-11: o overlay desligado que grava o quadro transparente (sem o X1)
            FilaController.SemGravar = true;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            int li = Array.IndexOf(args, "--layout");
            var layout = li >= 0 ? args[li + 1] : EstiloOverlay.Classico;
            var o = new StringBuilder();
            var saida = args[i + 2];
            Directory.CreateDirectory(saida);
            try { Rodar(args[i + 1], saida, layout, args.Contains("--rapido"), o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(saida, "3h6.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        // 3h-10f: --esconder-app = o PROPRIO app esconde as janelas (esconder fora do jogo, com outro programa na frente, e
        // "Esconder da minha tela"), com o X1 ligado; o teste confere que os 4 PNGs saem desenhados assim mesmo
        private static bool esconderApp, filaDesligada;

        private static void L(StringBuilder o, string chave, object valor) => o.Append(chave).Append(' ').Append(valor).Append('\n');

        private static string Escritas() => string.Join(" ", ExportadorObs.Instance.Fontes.Select(f => $"{f.Nome}={f.Escritas}"));

        private static void Fase(StringBuilder o, string nome) =>
            L(o, "fase", $"{nome} {DateTimeOffset.UtcNow.ToUnixTimeMilliseconds()} {Escritas()}");

        private static void Rodar(string retratos, string saida, string layout, bool rapido, StringBuilder o)
        {
            var s = Settings.Default;
            s.RetratosPasta = retratos;
            s.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            s.LayoutCartao = layout;
            s.RankingRodizio = false; // o rodizio trocaria o cartao pelo ranking no meio do teste
            s.StreakOverlayAberto = true; s.StreakMostrarContador = true; s.StreakMostrarRetrato = true;
            s.FilaBarraAberta = !filaDesligada;
            s.IsHookMode = true; s.IsPostUnhookTimerMode = true; s.Is2v8Mode = false;
            s.DueloOverlayAberto = esconderApp; // desligado: tem que sair PNG transparente (no --esconder-app, ligado)
            s.IsHidingOverlaysMode = true; // 3h-10b: ligado de fabrica
            s.StreakOverlayRect = string.Empty; s.FilaOverlayRect = string.Empty; s.KillerOverlayRect = string.Empty;
            s.FilaPedidos = "the-legion=45/90;the-nightmare=645/673";
            L(o, "layout", EstiloOverlay.NormalizarLayout(layout));
            L(o, "fila_ligada", s.FilaBarraAberta);

            var ex = ExportadorObs.Instance;
            ex.Pasta = Path.Combine(saida, "obs");
            ex.LimparAoFechar = false; // 3h-8c parte 4: o teste le os PNGs depois de fechar
            foreach (var d in new[] { ex.Pasta, Path.Combine(saida, "antes"), Path.Combine(saida, "depois"), Path.Combine(saida, "ref") })
                if (Directory.Exists(d)) foreach (var f in Directory.GetFiles(d)) File.Delete(f);
            L(o, "pasta", ex.Pasta);
            L(o, "tela", $"{SystemParameters.PrimaryScreenWidth}x{SystemParameters.PrimaryScreenHeight} fator {ExportadorObs.Fator:0.####}");

            // ---------- o app como o streamer deixa: principal minimizada, overlays ligados ----------
            Window principal;
            try { principal = new MainWindow(); L(o, "principal", "MainWindow"); }
            catch (Exception e) { principal = new Window { Title = NomeApp.JanelaPrincipal, Width = 400, Height = 300 }; L(o, "principal", "substituta " + e.GetType().Name); }
            Application.Current.MainWindow = principal;
            principal.Show();
            principal.WindowState = WindowState.Minimized;
            StreakController.Instance.EscolherKiller("the-legion");
            var streak = StreakController.Overlay; streak.Show();
            var fila = FilaController.Overlay; fila.Show();
            var ganchos = KillerOverlayController.Overlay; ganchos.ShowHooks(); ganchos.ShowTimer();
            Window x1 = null;
            if (esconderApp) { x1 = Core.WindowControllers.DueloX1.DueloController.Overlay; x1.Show(); }
            Bombear(300);
            L(o, "frente_lida", $"{ModoTeste.PidDaFrenteDeTeste()?.ToString() ?? "-"} proprio={System.Diagnostics.Process.GetCurrentProcess().Id}");
            if (esconderApp)
            {
                // o app esconde sozinho: fora do jogo (o vigia, com o atraso) e "Esconder da minha tela" (opacidade 0)
                EscalaOverlay.DefinirOculto(true);
                Core.Windows.WindowsServices.Instance.CheckActiveWindow();
                Bombear(Core.Windows.WindowsServices.AtrasoEsconderMs + 600);
                Window[] js = { streak, fila, ganchos, x1 };
                L(o, "estado_app", string.Join(" ", new[] { "streak", "fila", "ganchos", "x1" }.Select((n, k) => $"{n}={js[k].IsVisible}/{js[k].Opacity:0.##}")));
            }
            else
            {
                // janelas dos overlays escondidas (como fora do jogo com "esconder overlays", ou a janela tirada da tela)
                streak.Visibility = Visibility.Hidden; fila.Visibility = Visibility.Hidden; ganchos.Visibility = Visibility.Hidden;
                Bombear(100);
            }
            L(o, "ganchos_grades", $"hooks={ganchos.HooksGrid.Visibility} timer={ganchos.PostUnhookTimerGrid.Visibility}");
            L(o, "estado_janelas", $"principal={principal.WindowState} streak_visivel={streak.IsVisible} fila_visivel={fila.IsVisible} ganchos_visivel={ganchos.IsVisible}");
            L(o, "janela_streak", Ret(streak)); L(o, "janela_fila", Ret(fila)); L(o, "janela_ganchos", Ret(ganchos));

            ex.Iniciar();
            Fase(o, "iniciou");
            Bombear(2500);
            Fase(o, "inicial");
            foreach (var f in ex.Fontes) L(o, "ret_" + f.Nome, $"{f.Retangulo1080.X} {f.Retangulo1080.Y} {f.Retangulo1080.Width} {f.Retangulo1080.Height}");
            L(o, "streak_valor", $"{StreakController.Instance.Streak.Atual} {StreakController.Instance.Streak.Recorde}");

            if (!rapido)
            {
                // ---------- streak +1 pelo ATALHO (WM_HOTKEY no caminho do app), com a principal minimizada ----------
                HotKeysController.RegisterAllHotKeys();
                Mandar(HotKeyType.StreakMais, s.StreakMaisModificador, s.StreakMaisTecla);
                Bombear(1500);
                L(o, "streak_valor_depois", $"{StreakController.Instance.Streak.Atual} {StreakController.Instance.Streak.Recorde} principal={principal.WindowState}");
                Fase(o, "streak_mudou");

                // ---------- fila +1 pelo atalho (killer escolhido = Legion, que esta na fila) ----------
                Mandar(HotKeyType.FilaMais, s.FilaMaisModificador, s.FilaMaisTecla);
                Bombear(1500);
                HotKeysController.UnregisterAllHotKeys();
                L(o, "fila_valor_depois", $"{FilaController.Instance.Fila.Escrever()} {FilaController.Instance.Fila.NaFila}");
                Fase(o, "fila_mudou");

                // ---------- par negativo: nada muda por 4 s, nada se regrava ----------
                Fase(o, "quieto_ini");
                Bombear(4000);
                Fase(o, "quieto_fim");

                // ---------- timer: um sobrevivente enganchado e solto (amostras como as do leitor) ----------
                var c = KillerOverlayController.Instance;
                var vazio = new Dictionary<string, double>();
                for (int k = 0; k < 3; k++) { c.Amostra(0, 0.95, vazio); Bombear(150); }
                for (int k = 0; k < 6; k++) { Bombear(300); c.Amostra(0, 0.10, vazio); }
                Fase(o, "timer_ini");
                var rotulos = new List<string>();
                for (int k = 0; k < 9; k++)
                {
                    Bombear(1000);
                    rotulos.Add((ganchos.GetTimerLabel(SurvivorNumber.N1).Content ?? "").ToString().Replace(' ', '_'));
                }
                Fase(o, "timer_fim");
                L(o, "timer_rotulos", string.Join(" ", rotulos));
                L(o, "ganchos_rotulo", (ganchos.GetHooksLabel(SurvivorNumber.N1).Content ?? "").ToString());
            }

            // ---------- botao "Gerar cena do OBS" (clique pelo evento do botao) ----------
            var aba = new StreakTabView();
            var botao = (Button)aba.FindName("ObsGerarButton");
            botao.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            var caminho = ((TextBox)aba.FindName("ObsCaminhoTextBox")).Text;
            var passos = ((TextBlock)aba.FindName("ObsPassosTextBlock")).Text;
            var cena = Path.Combine(ex.Pasta, CenaObs.NomeArquivo);
            L(o, "cena_texto", caminho);
            L(o, "cena_arquivo", cena);
            L(o, "passos_linhas", passos.Split('\n').Length);
            L(o, "passos", passos.Replace('\n', '|'));
            File.Copy(cena, Path.Combine(saida, "cena_antes.json"), true);
            L(o, "cena_sha_antes", Sha(cena));

            // ---------- arrastar: o streak e a fila mudam de lugar; o PNG muda, a cena nao ----------
            Bombear(600);
            Copiar(ex.Pasta, Path.Combine(saida, "antes"));
            foreach (var f in ex.Fontes) L(o, "antes_" + f.Nome, $"{f.Retangulo1080.X} {f.Retangulo1080.Y} {f.Retangulo1080.Width} {f.Retangulo1080.Height}");
            Fase(o, "move_ini");
            streak.Left -= 150; streak.Top += 90;   // como o usuario arrastando (o app grava Left/Top da janela)
            fila.Top -= 120;      // pra cima: a barra nasce embaixo e pra baixo sairia da tela (ai o PNG corta, certo, mas o teste nao veria o desenho)
            Bombear(1500);
            Fase(o, "moveu");
            L(o, "cena_sha_depois_de_mover", Sha(cena));
            Copiar(ex.Pasta, Path.Combine(saida, "depois"));
            botao.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
            File.Copy(cena, Path.Combine(saida, "cena_depois.json"), true);

            // ---------- fim: um passo sincrono e, do mesmo estado, o overlay sozinho (referencia do teste) ----------
            ex.Parar();
            ex.Passo();
            var pr = Path.Combine(saida, "ref"); Directory.CreateDirectory(pr);
            foreach (var f in ex.Fontes)
            {
                var so = ex.DesenharOverlay(f);
                if (so != null) ExportadorObs.GravarAtomico(so, Path.Combine(pr, f.Nome + ".png"));
                L(o, "final_" + f.Nome, $"{f.Retangulo1080.X} {f.Retangulo1080.Y} {f.Retangulo1080.Width} {f.Retangulo1080.Height} escritas={f.Escritas} rename_falhou={f.RenameFalhou}");
                L(o, "custo_" + f.Nome, $"ms_medio={(f.Escritas > 0 ? f.MsGravarSoma / f.Escritas : 0):0.0} ms_max={f.MsGravarMax:0.0} bytes={f.Bytes}");
            }
            if (esconderApp) EscalaOverlay.DefinirOculto(false); // a config da copia volta como estava (o teste seguinte nao herda)
            L(o, "janela_fim_streak", Ret(streak)); L(o, "janela_fim_fila", Ret(fila)); L(o, "janela_fim_ganchos", Ret(ganchos));
            L(o, "passos_exportador", ex.Passos);
            L(o, "custo_passo", $"ms_medio={ex.MsPassoSoma / Math.Max(1, ex.Passos):0.0} ms_max={ex.MsPassoMax:0.0}");
            Fase(o, "fim");
        }

        private static string Sha(string arq)
        {
            using (var s = System.Security.Cryptography.SHA256.Create())
                return BitConverter.ToString(s.ComputeHash(File.ReadAllBytes(arq))).Replace("-", "").Substring(0, 16);
        }

        private static void Copiar(string de, string para)
        {
            Directory.CreateDirectory(para);
            foreach (var f in Directory.GetFiles(de, "*.png")) File.Copy(f, Path.Combine(para, Path.GetFileName(f)), true);
        }

        private static string Ret(Window w) => $"{w.Left} {w.Top} {w.Width} {w.Height}";

        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, int msg, IntPtr wParam, IntPtr lParam);
        private const int WM_HOTKEY = 0x0312;

        private static void Mandar(HotKeyType id, uint modificador, uint tecla) =>
            PostMessage(KeyboardHook.Instance.JanelaDosAtalhos, WM_HOTKEY, (IntPtr)(int)id, (IntPtr)(int)((tecla << 16) | modificador));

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
