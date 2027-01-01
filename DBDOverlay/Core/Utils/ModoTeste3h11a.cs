using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.Obs;
using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Collections.Generic;
using System.Configuration;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Teste da 3h-11: --diag-3h11a <log> <modo>  (app normal; "tudo" com --diag-primeiro-plano <frente> --diag-jogo <nome>)
    //   modo "inicio": so a linha do estado de partida (configuracao depois das migracoes, abas do menu, janelas criadas,
    //   fontes do OBS) e fecha. modo "tudo": tambem o atalho da fila pela mensagem WM_HOTKEY (o mesmo caminho do Windows,
    //   sem tecla simulada), o menu, o cartao do streak e a barra da fila em PNG com os retangulos de cada peca.
    public static class ModoTeste3h11a
    {
        private static string diag, modo;

        [DllImport("user32.dll")] private static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h11a");
            if (i < 0 || i + 2 >= args.Length) return;
            diag = args[i + 1]; modo = args[i + 2];
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        private static string B(bool b) => b ? "1" : "0";

        private static Rect Ret(FrameworkElement e, Visual raiz) =>
            e.TransformToAncestor(raiz).TransformBounds(new Rect(0, 0, e.ActualWidth, e.ActualHeight));
        private static string R(Rect r) => $"{N(r.X)},{N(r.Y)},{N(r.Width)},{N(r.Height)}";

        // cor solida do fundo (a caixa do P. BEST e sangue no BR e amarela no Fiel): o conferir mede a caixa por ela
        private static string CorDe(Brush b) => b is SolidColorBrush s ? $"{s.Color.R:X2}{s.Color.G:X2}{s.Color.B:X2}" : "nenhuma";

        // interruptores visiveis (CustomToggleButton) e quantos tem a bolinha no fim do caminho: 22 ligado, 0 desligado
        private static (int, int) Bolinhas(DependencyObject raiz)
        {
            int n = 0, parados = 0;
            void Andar(DependencyObject d)
            {
                if (d is DBDOverlay.Core.CustomItems.CustomToggleButton tb && tb.IsVisible && tb.Template?.FindName("Bolinha", tb) is UIElement bo)
                {
                    n++;
                    double alvo = tb.IsChecked == true ? 22 : 0;
                    if (bo.RenderTransform is TranslateTransform tt && Math.Abs(tt.X - alvo) < 0.01) parados++;
                }
                for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Andar(VisualTreeHelper.GetChild(d, i));
            }
            Andar(raiz);
            return (n, parados);
        }

        private static void Salvar(FrameworkElement raiz, string arquivo)
        {
            var rtb = new RenderTargetBitmap((int)Math.Ceiling(raiz.ActualWidth), (int)Math.Ceiling(raiz.ActualHeight), 96, 96, PixelFormats.Pbgra32);
            rtb.Render(raiz);
            var enc = new PngBitmapEncoder(); enc.Frames.Add(BitmapFrame.Create(rtb));
            using (var f = File.Create(arquivo)) enc.Save(f);
        }

        public static void Rodar()
        {
            if (diag == null) return;
            var log = new StringBuilder();
            void L(string s) { log.Append(s).Append('\n'); File.WriteAllText(diag, log.ToString(), new UTF8Encoding(false)); }
            var pastaDiag = Path.GetDirectoryName(diag);
            int passo = -1, espera = 0, esperaFoto = 0; bool abaPedida = false;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow mw) || !mw.IsLoaded) return;
                    var sd = Settings.Default;
                    var fila = FilaController.Instance;
                    string Fl() => string.Join(";", fila.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total));
                    string Abas()
                    {
                        var nomes = new[] { "MapOverlayTab", "KillerOverlayTab", "DueloTab", "ReshadeTab", "StreakTab", "SettingsTab", "AboutTab" };
                        var vis = nomes.Select(n => mw.FindName(n) as RadioButton).Where(r => r != null && r.Visibility == Visibility.Visible).Select(r => r.Content as string).ToList();
                        var existem = nomes.Where(n => mw.FindName(n) != null);
                        return $"abas_n={vis.Count} abas=\"{string.Join("|", vis)}\" botoes_no_xaml=\"{string.Join("|", existem)}\"";
                    }
                    object Campo(string nome) => typeof(MainWindow).GetField(nome, BindingFlags.NonPublic | BindingFlags.Instance)?.GetValue(mw);
                    string Janelas() => $"ganchos_criada={B(KillerOverlayController.OverlayCriado)} x1_criada={B(DueloController.OverlayCriado)} " +
                                        $"vista_ganchos={B(Campo("killerOverlayTab") != null)} vista_x1={B(Campo("dueloTab") != null)}";
                    switch (++passo)
                    {
                        case 0:
                            {
                                var cfg = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath;
                                var padrao = typeof(Settings).GetProperty("IsHidingOverlaysMode").GetCustomAttribute<DefaultSettingValueAttribute>()?.Value;
                                L($"inicio pid={Process.GetCurrentProcess().Id} config=\"{cfg}\" esconder={B(sd.IsHidingOverlaysMode)} padrao_esconder={padrao} " +
                                  $"m10b={B(sd.MigrouEsconderForaDoJogo)} m11e={B(sd.MigrouEsconderDesligado)} m11g={B(sd.MigrouSemGanchosX1)} " +
                                  $"hook={B(sd.IsHookMode)} unhook={B(sd.IsPostUnhookTimerMode)} lateral={B(sd.IsSidePanelMode)} x1={B(sd.DueloOverlayAberto)} " +
                                  $"ganchosEX1={B(FuncoesAntigas.GanchosEX1)} {Abas()} {Janelas()} fontes=\"{string.Join("|", ExportadorObs.Instance.Fontes.Select(f => f.Nome))}\"");
                                if (modo != "tudo") { L("FIM"); t.Stop(); Application.Current.Shutdown(); }
                                break;
                            }
                        case 1: // espera o jogo de mentira na frente registrar os atalhos (ate 15 s)
                            {
                                bool? ac = KeyboardHook.Instance.Aceito((int)HotKeyType.FilaMais);
                                if (ac != true && ++espera < 30) { passo--; return; }
                                L($"atalho_registrado mais={ac} menos={KeyboardHook.Instance.Aceito((int)HotKeyType.FilaMenos)} esperas={espera} " +
                                  $"ler_mapa={KeyboardHook.Instance.Aceito((int)HotKeyType.Read)?.ToString() ?? "nao_registrado"} " +
                                  $"capturas={KeyboardHook.Instance.Aceito((int)HotKeyType.CreateScreenshots)?.ToString() ?? "nao_registrado"}"); // parte 5: 9004 sai
                                var aba = Campo("streakTab") as StreakTabView;
                                var janela = typeof(KeyboardHook).GetField("_window", BindingFlags.NonPublic | BindingFlags.Instance).GetValue(KeyboardHook.Instance) as System.Windows.Forms.NativeWindow;
                                void Atalho(HotKeyType id) => SendMessage(janela.Handle, 0x0312, (IntPtr)(int)id, IntPtr.Zero);
                                fila.Fila.Limpar(); fila.Adicionar("the-nurse", 3); fila.Adicionar("the-trapper", 2);
                                // a1: killer do streak FORA da fila, Trapper escolhido na grade da fila -> +1 no Trapper
                                StreakController.Instance.EscolherKiller("the-huntress"); aba.EscolherNaFila("the-trapper");
                                Atalho(HotKeyType.FilaMais);
                                L($"a1_streak_fora_escolhido_trapper fila=[{Fl()}] alvo_lido={FilaController.EscolhidoNaFila}");
                                // a2 (par): killer do streak NA fila manda, mesmo com outro escolhido na grade
                                StreakController.Instance.EscolherKiller("the-nurse");
                                Atalho(HotKeyType.FilaMais);
                                L($"a2_streak_na_fila fila=[{Fl()}]");
                                // a3: nenhum dos dois na fila -> o primeiro que ainda falta
                                StreakController.Instance.EscolherKiller("the-huntress"); aba.EscolherNaFila("the-wraith");
                                Atalho(HotKeyType.FilaMais);
                                L($"a3_nenhum_na_fila fila=[{Fl()}]");
                                // a4: o -1 segue a mesma regra (Trapper escolhido)
                                aba.EscolherNaFila("the-trapper");
                                Atalho(HotKeyType.FilaMenos);
                                L($"a4_menos_escolhido_trapper fila=[{Fl()}]");
                                // a5 (par): fila vazia, o atalho nao faz nada e nao quebra
                                fila.Fila.Limpar(); fila.Avisar();
                                Atalho(HotKeyType.FilaMais);
                                L($"a5_fila_vazia fila=[{Fl()}]");
                                break;
                            }
                        case 2: // o painel lateral dos Ganchos nascia no LocationChanged da janela principal
                            {
                                if (!abaPedida)
                                {
                                    double x = mw.Left; mw.Left = x + 3; mw.UpdateLayout(); mw.Left = x; mw.UpdateLayout();
                                    mw.MostrarAbaStreak(); mw.UpdateLayout();
                                    abaPedida = true;
                                }
                                // a bolinha de cada interruptor anda 150 ms (ToggleButtonStyle.xaml); a foto so sai com todas paradas
                                var (inter, parados) = Bolinhas((FrameworkElement)mw.Content);
                                if (parados < inter && ++esperaFoto < 10) { passo--; return; }
                                Salvar((FrameworkElement)mw.Content, Path.Combine(pastaDiag, "menu_4_abas.png"));
                                L($"menu {Abas()} {Janelas()} interruptores={inter} bolinhas_paradas={parados} esperas_foto={esperaFoto}");
                                break;
                            }
                        case 3: // cartao do streak com o nome do streak, o killer e o P. BEST
                            {
                                sd.NomeDoStreak = "4K/3K HATCH"; sd.StreakOverlayAberto = true;
                                StreakController.Instance.EscolherKiller("the-trapper");
                                StreakController.Instance.Definir("12", "20");
                                var ov = StreakController.Overlay;
                                if (!ov.IsVisible) { ov.ShowActivated = false; ov.Show(); }
                                ov.PintarAgora(); ov.UpdateLayout();
                                break;
                            }
                        case 4:
                            {
                                var ov = StreakController.Overlay; ov.UpdateLayout();
                                var raiz = (FrameworkElement)ov.Content;
                                foreach (var lay in new[] { EstiloOverlay.CompactoBR, EstiloOverlay.CompactoFiel })
                                {
                                sd.LayoutCartao = lay; ov.PintarAgora(); ov.UpdateLayout(); raiz = (FrameworkElement)ov.Content;
                                var arq = lay == EstiloOverlay.CompactoBR ? "cartao_br" : "cartao_fiel";
                                Salvar(raiz, Path.Combine(pastaDiag, arq + ".png"));
                                if (ov.CartaoAtual is CartaoCompacto c)
                                    L($"{arq} layout={c.Layout} cabecalho={R(Ret(c.NomeStreakTexto, raiz))} nome={R(Ret(c.NomeTexto, raiz))} etiqueta={R(Ret(c.EtiquetaPB, raiz))} " +
                                      $"letras={R(Ret((FrameworkElement)c.EtiquetaPB.Child, raiz))} textos=\"{c.NomeStreakTexto.Text}|{c.NomeTexto.Text}\" imagem={N(raiz.ActualWidth)}x{N(raiz.ActualHeight)} cor_etiqueta={CorDe(c.EtiquetaPB.Background)}");
                                else L($"{arq} layout=outro tipo={ov.CartaoAtual?.GetType().Name ?? "(nenhum)"}");
                                // o mesmo cartao no PNG do OBS (1920x1080, o que a live mostra): um passo do exportador e copia do streak.png
                                var ex = ExportadorObs.Instance; var fs = ex.Fontes.FirstOrDefault(f => f.Nome == "streak");
                                if (fs != null)
                                {
                                    ex.Passo();
                                    if (File.Exists(fs.Arquivo)) File.Copy(fs.Arquivo, Path.Combine(pastaDiag, "obs_" + arq + ".png"), true);
                                    var r1080 = fs.Retangulo1080;
                                    L($"obs_{arq} existe={B(File.Exists(fs.Arquivo))} ret1080={r1080.X},{r1080.Y},{r1080.Width},{r1080.Height} fator={ExportadorObs.Fator.ToString("0.#####", System.Globalization.CultureInfo.InvariantCulture)} janela={N(ov.Width)}x{N(ov.Height)}");
                                }
                                else L($"obs_{arq} existe=nao_ha_fonte_streak");
                                }
                                fila.Fila.Limpar(); fila.Adicionar("the-nurse", 3); fila.Adicionar("the-trapper", 2); fila.Adicionar("the-wraith", 1); fila.Avisar();
                                sd.FilaBarraAberta = true;
                                var fo = FilaController.Overlay;
                                if (!fo.IsVisible) { fo.ShowActivated = false; fo.Show(); }
                                fo.PintarAgora(); fo.UpdateLayout();
                                break;
                            }
                        case 5:
                            {
                                var fo = FilaController.Overlay; fo.UpdateLayout();
                                var raiz = (FrameworkElement)fo.Content;
                                Salvar(raiz, Path.Combine(pastaDiag, "fila.png"));
                                var b = fo.BarraAtual;
                                L($"fila pilula_fila={R(Ret(b.PilulaFila, raiz))} killers=\"{string.Join("|", b.Pilulas.Select(p => R(Ret(p, raiz))))}\" imagem={N(raiz.ActualWidth)}x{N(raiz.ActualHeight)} itens=[{Fl()}]");
                                var obs = ExportadorObs.Instance.Pasta;
                                L($"obs pasta=\"{obs}\" pngs=\"{string.Join("|", Directory.Exists(obs) ? Directory.GetFiles(obs, "*.png").Select(Path.GetFileName).OrderBy(x => x) : Enumerable.Empty<string>())}\"");
                                if (mw.FindName("SettingsTab") is RadioButton rb) rb.IsChecked = true; // parte 5: a tela de Configuracoes
                                break;
                            }
                        case 6: // parte 5: Configuracoes sem "salvar capturas" (9004 sai com os Ganchos); foto com as bolinhas paradas
                            {
                                mw.UpdateLayout();
                                var (inter, parados) = Bolinhas((FrameworkElement)mw.Content);
                                if (parados < inter && ++esperaFoto < 20) { passo--; return; }
                                var st = Campo("settingsTab") as SettingsTabView;
                                Salvar((FrameworkElement)mw.Content, Path.Combine(pastaDiag, "config.png"));
                                var textos = new List<string>();
                                void Andar(DependencyObject d)
                                {
                                    if (d is TextBlock tb && tb.IsVisible && !string.IsNullOrWhiteSpace(tb.Text)) textos.Add(tb.Text);
                                    if (d is TextBox tx && tx.IsVisible) textos.Add("caixa:" + tx.Name);
                                    for (int i = 0; i < VisualTreeHelper.GetChildrenCount(d); i++) Andar(VisualTreeHelper.GetChild(d, i));
                                }
                                if (st != null) Andar(st);
                                string Vis(string n) => (st?.FindName(n) as UIElement)?.IsVisible.ToString() ?? "sem";
                                L($"config aba_mostrada={B(st != null && st.IsVisible)} rotulo_capturas={Vis("SalvarCapturasRotulo")} painel_capturas={Vis("SalvarCapturasPainel")} " +
                                  $"caixa_ler={Vis("ReadKeyTextBox")} tem_capturas={B(textos.Any(x => x.IndexOf("captura", StringComparison.OrdinalIgnoreCase) >= 0 || x == "caixa:CreateScreenshotsTextBox"))} " +
                                  $"tem_ler={B(textos.Contains("Ler o mapa"))} interruptores={inter} bolinhas_paradas={parados}");
                                // lista de conflitos: "salvar capturas" igual a "ler o mapa" nao pode aparecer; par: "fila +1" igual aparece
                                string Tx() => ConflitoAtalhos.Texto.Replace('"', '\'');
                                uint cm = sd.CreateScreenshotsModifier, ck = sd.CreateScreenshotsKey, fm = sd.FilaMaisModificador, fk = sd.FilaMaisTecla;
                                sd.CreateScreenshotsModifier = sd.ReadModifier; sd.CreateScreenshotsKey = sd.ReadKey; ConflitoAtalhos.Conferir();
                                var tCap = Tx();
                                sd.CreateScreenshotsModifier = cm; sd.CreateScreenshotsKey = ck;
                                sd.FilaMaisModificador = sd.ReadModifier; sd.FilaMaisTecla = sd.ReadKey; ConflitoAtalhos.Conferir();
                                var tFila = Tx();
                                sd.FilaMaisModificador = fm; sd.FilaMaisTecla = fk; ConflitoAtalhos.Conferir();
                                L($"conflito capturas_igual_ler=\"{tCap}\" fila_igual_ler=\"{tFila}\" depois=\"{Tx()}\"");
                                L("FIM"); t.Stop(); Application.Current.Shutdown();
                                break;
                            }
                    }
                }
                catch (Exception ex) { L("ERRO passo=" + passo + " " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }
    }
}
