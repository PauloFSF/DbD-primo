using DBDOverlay.Core.WindowControllers.DueloX1;
using DBDOverlay.Core.WindowControllers.Fila;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Core.Obs;
using DBDOverlay.Core.Windows;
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
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Testes da 3h-10b:
    //   --teste-3h10b <saida>  (sem tela) grava <saida>\3h10b.txt: a importacao da configuracao (L1#3) numa raiz PLANTADA
    //        em <saida>\raiz (nunca a %LOCALAPPDATA% de verdade) e a regra DeveMostrar (itens 1/2-B).
    //   --diag-3h10b <log> <frente> <pidJogo> <pidOutro>  (app normal, com --diag-primeiro-plano <frente> --diag-jogo <nome>
    //        --diag-pasta-obs) o vigia de verdade le o pid "da frente" do arquivo <frente>, que este modo escreve; registra a
    //        linha do tempo da visibilidade dos overlays (itens 1/2-B), o interruptor novo (1/2-A), a lista da fila (5), o
    //        tamanho padrao com escala (L1#2), o ranking no Mover (L1#7) e a janela achada pela 2a instancia (titulo da caixinha).
    //        pidJogo = 0: so registra o inicio (configuracao, importacao, migracao) e fecha.
    public static class ModoTeste3h10b
    {
        private static string diag, frente;
        private static uint pidJogo, pidOutro;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-3h10b");
            if (i < 0 || i + 4 >= args.Length) return;
            diag = args[i + 1]; frente = args[i + 2];
            uint.TryParse(args[i + 3], out pidJogo); uint.TryParse(args[i + 4], out pidOutro);
        }

        private static string N(double v) => v.ToString("0.##", CultureInfo.InvariantCulture);
        // 3h-10d: a fila virou grade de retratos; o nome da celula e o texto embaixo da foto (o botao antigo tinha o nome no Content).
        // Botao com texto no Content (a lista antiga) devolve o proprio texto, entao o teste mede o mesmo nas duas formas
        private static string NomeDaCelula(Button b) =>
            b.Content is string s ? s : (b.Content as StackPanel)?.Children.OfType<TextBlock>().Select(x => x.Text).FirstOrDefault() ?? "(sem nome)";

        // ---------------- sem tela ----------------
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h10b");
            if (i < 0) return false;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var pasta = args[i + 1];
            Directory.CreateDirectory(pasta);
            var o = new StringBuilder();
            try { Rodar(pasta, o); o.Append("FIM\n"); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(pasta, "3h10b.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private static string Conf(int streak) =>
            "<?xml version=\"1.0\" encoding=\"utf-8\"?>\n<configuration>\n  <userSettings>\n    <DBDOverlay.Properties.Settings>\n" +
            $"      <setting name=\"StreakAtual\" serializeAs=\"String\">\n        <value>{streak}</value>\n      </setting>\n" +
            "    </DBDOverlay.Properties.Settings>\n  </userSettings>\n</configuration>\n";

        private static string Marca(string f) => File.Exists(f) ? $"{new FileInfo(f).Length}:{File.GetLastWriteTimeUtc(f).Ticks}:{File.ReadAllText(f).GetHashCode()}" : "ausente";

        private static void Rodar(string pasta, StringBuilder o)
        {
            void L(string s) => o.Append(s).Append('\n');
            var raiz = Path.Combine(pasta, "raiz");
            if (Directory.Exists(raiz)) Directory.Delete(raiz, true);
            const string exe = "OverlayPrimo.exe_Url_";
            string Plantar(string dir, string texto, int minutosAtras)
            {
                var f = Path.Combine(raiz, dir, "1.3.8", "user.config");
                Directory.CreateDirectory(Path.GetDirectoryName(f));
                File.WriteAllText(f, texto, new UTF8Encoding(false));
                File.SetLastWriteTimeUtc(f, DateTime.UtcNow.AddMinutes(-minutosAtras));
                return f;
            }
            var a = Plantar(exe + "aaa", Conf(37), 60);                      // mais velho
            var b = Plantar(exe + "bbb", Conf(12), 30);                      // o mais recente VALIDO
            var c = Plantar(exe + "ccc", "<configuration><userSettings>", 10); // mais novo, mas estragado
            var d = Plantar("OutroPrograma.exe_Url_ddd", Conf(99), 5);       // outro programa, mais novo
            // 3h-11 etapa 2 (N8): exe de TESTE, o mais novo de todos, com a marca: a importacao pula
            var eee = Plantar(exe + "eee", Conf(77), 2);
            File.WriteAllText(Path.Combine(raiz, exe + "eee", ImportarConfig.MarcaTeste), "teste");
            var origem = new[] { a, b, c, d };
            var antes = origem.Select(Marca).ToList();
            var destino = Path.Combine(raiz, exe + "novo", "1.3.8", "user.config");
            var exeArg = new[] { "C:\\x\\OverlayPrimo.exe" };

            // modo de teste: nao importa (um exe de teste nunca traz a configuracao de quem usa o PC)
            bool r1 = ImportarConfig.Tentar(destino, exeArg.Concat(new[] { "--diag-qualquer", "x" }).ToArray());
            L($"imp_teste importou={(r1 ? 1 : 0)} resultado=\"{ImportarConfig.Resultado}\" destino={(File.Exists(destino) ? "existe" : "ausente")}");
            // pessoa abrindo o exe (sem argumento): traz o mais recente valido do mesmo exe
            bool r2 = ImportarConfig.Tentar(destino, exeArg);
            var txt = File.Exists(destino) ? File.ReadAllText(destino) : "";
            int streak = -1; var m = System.Text.RegularExpressions.Regex.Match(txt, "<value>(\\d+)</value>"); if (m.Success) streak = int.Parse(m.Groups[1].Value);
            L($"imp_pessoa importou={(r2 ? 1 : 0)} streak={streak} de_bbb={(ImportarConfig.Resultado.Contains(exe + "bbb") ? 1 : 0)} resultado_tem_ddd={(ImportarConfig.Resultado.Contains("ddd") ? 1 : 0)}");
            var depois = origem.Select(Marca).ToList();
            L($"imp_origem_intocada {(antes.SequenceEqual(depois) ? 1 : 0)} pastas={Directory.GetDirectories(raiz).Length}");
            // raiz sem nada do mesmo exe: nao importa, nao cria nada
            var vazia = Path.Combine(pasta, "raiz_vazia"); if (Directory.Exists(vazia)) Directory.Delete(vazia, true); Directory.CreateDirectory(vazia);
            var dest2 = Path.Combine(vazia, exe + "novo", "1.3.8", "user.config");
            bool r3 = ImportarConfig.Tentar(dest2, exeArg);
            L($"imp_vazia importou={(r3 ? 1 : 0)} resultado=\"{ImportarConfig.Resultado}\" destino={(File.Exists(dest2) ? "existe" : "ausente")}");
            // argumento de teste apontando a raiz plantada liga a importacao (o teste de ponta a ponta usa)
            File.Delete(destino);
            bool r4 = ImportarConfig.Tentar(destino, exeArg.Concat(new[] { "--diag-x", ImportarConfig.ArgRaizDeTeste, raiz }).ToArray());
            L($"imp_raiz_de_teste importou={(r4 ? 1 : 0)} de_bbb={(ImportarConfig.Resultado.Contains(exe + "bbb") ? 1 : 0)}");
            // par negativo do N8: sem a marca, o de teste (mais novo) seria o trazido; a marca volta no fim (o teste de ponta a ponta usa)
            var marcaEee = Path.Combine(raiz, exe + "eee", ImportarConfig.MarcaTeste);
            File.Delete(marcaEee); File.Delete(destino);
            bool r5 = ImportarConfig.Tentar(destino, exeArg);
            L($"imp_sem_marca importou={(r5 ? 1 : 0)} de_eee={(ImportarConfig.Resultado.Contains(exe + "eee") ? 1 : 0)}");
            File.WriteAllText(marcaEee, "teste"); File.Delete(destino);
            bool r6 = ImportarConfig.Tentar(destino, exeArg);
            L($"imp_com_marca importou={(r6 ? 1 : 0)} de_bbb={(ImportarConfig.Resultado.Contains(exe + "bbb") ? 1 : 0)} de_eee={(ImportarConfig.Resultado.Contains(exe + "eee") ? 1 : 0)}");
            // a marca: so com argumento de teste, e na pasta <exe>_Url_<hash> (dois acima do user.config)
            var mc = Path.Combine(pasta, "raiz_marca"); if (Directory.Exists(mc)) Directory.Delete(mc, true);
            var cfgT = Path.Combine(mc, exe + "t", "1.3.8", "user.config"); var cfgP = Path.Combine(mc, exe + "p", "1.3.8", "user.config");
            ImportarConfig.MarcarSeTeste(cfgT, exeArg.Concat(new[] { "--diag-x" }).ToArray()); ImportarConfig.MarcarSeTeste(cfgP, exeArg);
            L($"imp_marca teste={(File.Exists(Path.Combine(mc, exe + "t", ImportarConfig.MarcaTeste)) ? 1 : 0)} pessoa={(File.Exists(Path.Combine(mc, exe + "p", ImportarConfig.MarcaTeste)) ? 1 : 0)} pessoa_pasta={(Directory.Exists(Path.Combine(mc, exe + "p")) ? 1 : 0)}");

            // itens 1/2-B: a regra (esconder ligado, jogo na frente, proprio app na frente)
            foreach (var e in new[] { true, false })
                foreach (var j in new[] { true, false })
                    foreach (var p in new[] { true, false })
                        L($"regra esconder={(e ? 1 : 0)} jogo={(j ? 1 : 0)} proprio={(p ? 1 : 0)} mostra={(WindowsServices.DeveMostrar(e, j, p) ? 1 : 0)}");
            L($"padrao esconder={Settings.Default.Properties["IsHidingOverlaysMode"].DefaultValue} migrou={Settings.Default.Properties["MigrouEsconderForaDoJogo"].DefaultValue}");
        }

        // ---------------- app normal ----------------
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr FindWindow(string c, string w);

        private static IEnumerable<T> Todos<T>(DependencyObject raiz) where T : DependencyObject
        {
            foreach (var c in LogicalTreeHelper.GetChildren(raiz).OfType<DependencyObject>())
            {
                if (c is T t) yield return t;
                foreach (var x in Todos<T>(c)) yield return x;
            }
        }

        private static void Salvar(Window j, string arquivo)
        {
            if (!(j.Content is FrameworkElement raiz) || raiz.ActualWidth < 1) return;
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
            void Frente(uint pid) { try { File.WriteAllText(frente, pid.ToString()); } catch (Exception) { } }
            uint eu = (uint)Process.GetCurrentProcess().Id;
            var relogio = new Stopwatch();
            int fase = -1; bool feito = false;
            string ultimo = null;
            DateTime obsAntes = DateTime.MinValue;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            t.Tick += (s, e) =>
            {
                try
                {
                    if (!(Application.Current.MainWindow is MainWindow mw) || !mw.IsLoaded) return;
                    var sd = Settings.Default;
                    var aba = typeof(MainWindow).GetField("streakTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(mw) as StreakTabView;
                    var cfg = typeof(MainWindow).GetField("settingsTab", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).GetValue(mw) as FrameworkElement;
                    ToggleButton Tg(string n) => aba?.FindName(n) as ToggleButton;
                    var w = StreakController.Overlay;
                    var fw = FilaController.Overlay;
                    var mapa = MapOverlayController.Overlay;
                    if (fase == -1)
                    {
                        string cfgPath = "?"; try { cfgPath = ConfigurationManager.OpenExeConfiguration(ConfigurationUserLevel.PerUserRoamingAndLocal).FilePath; } catch (Exception) { }
                        L($"inicio esconder={(sd.IsHidingOverlaysMode ? 1 : 0)} migrou={(sd.MigrouEsconderForaDoJogo ? 1 : 0)} streak={sd.StreakAtual} recorde={sd.StreakRecorde} importar=\"{ImportarConfig.Resultado}\" config=\"{cfgPath}\"");
                        if (pidJogo == 0) { L("FIM"); t.Stop(); Application.Current.Shutdown(); return; }
                        sd.OcultarNaMinhaTela = false;
                        sd.EstiloOverlay = EstiloOverlay.BR; EstiloOverlay.AplicarDaConfiguracao(); sd.LayoutCartao = EstiloOverlay.Classico;
                        sd.RankingRodizio = true; sd.StreakRankingPos = "";
                        StreakController.Instance.RecordesKiller["the-nurse"] = 5;
                        if (Tg("AbertoToggleButton") is ToggleButton ab && ab.IsChecked != true) ab.IsChecked = true;
                        w.TrocarArranjo();
                        FilaController.Instance.Fila.Limpar(); FilaController.Instance.Adicionar("the-nurse", 3);
                        if (Tg("FilaBarraToggleButton") is ToggleButton fb && fb.IsChecked != true) fb.IsChecked = true;
                        sd.IsMapOverlayOpened = true; mapa.Show();
                        Frente(pidJogo);
                        fase = 0; relogio.Start();
                        return;
                    }
                    long ms = relogio.ElapsedMilliseconds;
                    // linha do tempo: cada mudanca de visibilidade, com o tempo
                    var agora = $"streak={(w.IsVisible ? 1 : 0)} fila={(fw.IsVisible ? 1 : 0)} mapa={(mapa.IsVisible ? 1 : 0)}";
                    if (agora != ultimo) { L($"vis t={ms} {agora}"); ultimo = agora; }
                    // passos por tempo (cada um roda uma vez)
                    var passos = new (long, Action)[]
                    {
                        (1500, () => { L($"passo t={ms} frente=outro"); Frente(pidOutro); }),
                        (2800, () => { obsAntes = ExportadorObs.Instance.Fontes.Select(f => File.Exists(f.Arquivo) ? File.GetLastWriteTimeUtc(f.Arquivo) : DateTime.MinValue).Max();
                                       L($"passo t={ms} venci_escondido streak_vis={(w.IsVisible ? 1 : 0)}"); StreakController.Instance.Venci(); }),
                        (3900, () => { var dep = ExportadorObs.Instance.Fontes.Select(f => File.Exists(f.Arquivo) ? File.GetLastWriteTimeUtc(f.Arquivo) : DateTime.MinValue).Max();
                                       L($"obs_png_mudou_escondido {(dep > obsAntes ? 1 : 0)} streak_vis={(w.IsVisible ? 1 : 0)} pasta=\"{ExportadorObs.Instance.Pasta}\""); }),
                        // B2: a janela venci -> conferir o PNG era 600 ms, e com o dispatcher atrasado (venci em t=3025 numa rodada)
                        // ficava menor que o IntervaloMs (500) do exportador: falha intermitente do teste. Agora 1100 ms
                        (4000, () => { L($"passo t={ms} frente=proprio"); Frente(eu); }),
                        (4500, () => { L($"passo t={ms} frente=jogo"); Frente(pidJogo); }),
                        (5500, () => { L($"passo t={ms} frente=outro_rapido"); Frente(pidOutro); }),
                        (5800, () => { L($"passo t={ms} frente=jogo_volta"); Frente(pidJogo); }),
                        (6300, () => { EscalaOverlay.DefinirOculto(true);
                                       L($"oculto_com_jogo mapa_vis={(mapa.IsVisible ? 1 : 0)} mapa_opac={N(mapa.Opacity)} streak_vis={(w.IsVisible ? 1 : 0)} streak_opac={N(w.Opacity)}"); }),
                        (6600, () => { EscalaOverlay.DefinirOculto(false); L($"passo t={ms} oculto_desligado"); }),
                        (7000, () => { L($"passo t={ms} mover_liga"); Frente(eu); Tg("MoverToggleButton").IsChecked = true; }),
                        (7300, () => { L($"passo t={ms} frente=outro_com_mover mover={(StreakController.Instance.CanBeMoved ? 1 : 0)}"); Frente(pidOutro); }),
                        (9000, () => { L($"passo t={ms} frente=proprio mover={(StreakController.Instance.CanBeMoved ? 1 : 0)}"); Frente(eu); }),
                        (9400, () => { L($"passo t={ms} mover_desliga"); Tg("MoverToggleButton").IsChecked = false; }),
                        (9800, () => { L($"passo t={ms} frente=outro_sem_mover"); Frente(pidOutro); }),
                        (11500, () => { L($"passo t={ms} opcao_desligada"); sd.IsHidingOverlaysMode = false; WindowsServices.Instance.CheckActiveWindow(); }),
                        (13000, () => { L($"passo t={ms} opcao_religada"); sd.IsHidingOverlaysMode = true; WindowsServices.Instance.CheckActiveWindow(); }),
                        (14500, () => { L($"passo t={ms} frente=proprio_fim"); Frente(eu); }),
                    };
                    foreach (var (quando, acao) in passos)
                        if (ms >= quando && fase < quando) { fase = (int)quando; acao(); break; }
                    if (ms < 15200 || feito) return;
                    feito = true; t.Stop();
                    Resto(mw, aba, cfg, pastaDiag, L);
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }

        // O resto em passos de 500 ms (a foto sai no tick seguinte ao rolar a aba: a barrinha do menu anima 0,15 s)
        private static void Resto(MainWindow mw, StreakTabView aba, FrameworkElement cfg, string pastaDiag, Action<string> L)
        {
            var sd = Settings.Default;
            int passo = 0;
            ToggleButton Tg(string n) => aba.FindName(n) as ToggleButton;
            var w = StreakController.Overlay;
            string Ranking() => w.RankingMover == null ? "fechado" : (w.RankingMover.IsVisible ? "aberto:" : "escondido:") +
                string.Join("|", Todos<TextBlock>(w.RankingMover).Select(x => x.Text).Where(x => !string.IsNullOrWhiteSpace(x)));
            System.Windows.Controls.Primitives.ToggleButton CfgCb() => cfg == null ? null : Todos<System.Windows.Controls.Primitives.ToggleButton>(cfg).FirstOrDefault(x => x.Name == "OcultarNaMinhaTelaCheckBox"); // 3h-11 etapa 2 (N2): virou interruptor
            Window caixa = null;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(500) };
            t.Tick += (s, e) =>
            {
                try
                {
                    switch (passo++)
                    {
                        case 0: // item 1/2-A: o interruptor da aba e o das Configuracoes sao a mesma chave
                            L($"ocultar_inicio aba={Tg("OcultarToggleButton")?.IsChecked} cfg={CfgCb()?.IsChecked} chave={sd.OcultarNaMinhaTela}");
                            Tg("OcultarToggleButton").IsChecked = true;
                            L($"ocultar_pela_aba aba={Tg("OcultarToggleButton")?.IsChecked} cfg={CfgCb()?.IsChecked} chave={sd.OcultarNaMinhaTela} opac_streak={N(w.Opacity)}");
                            CfgCb().IsChecked = false;
                            L($"ocultar_pela_cfg aba={Tg("OcultarToggleButton")?.IsChecked} cfg={CfgCb()?.IsChecked} chave={sd.OcultarNaMinhaTela} opac_streak={N(w.Opacity)}");
                            var ocl = Tg("OcultarToggleButton");
                            var rotulos = ((ocl?.Parent as FrameworkElement)?.Parent as DockPanel)?.Children.OfType<StackPanel>().SelectMany(sp => sp.Children.OfType<TextBlock>()).Select(x => x.Text).ToList() ?? new List<string>();
                            var abt = Tg("AbertoToggleButton");
                            Border LinhaDe(FrameworkElement x) { DependencyObject p = x; while (p != null && !(p is Border b && b.Parent is StackPanel)) p = LogicalTreeHelper.GetParent(p); return p as Border; }
                            var lo = LinhaDe(ocl); var la = LinhaDe(abt);
                            int io = lo == null ? -1 : ((StackPanel)lo.Parent).Children.IndexOf(lo), ia = la == null ? -2 : ((StackPanel)la.Parent).Children.IndexOf(la);
                            L($"ocultar_lugar logo_abaixo_do_overlay={(lo != null && la != null && lo.Parent == la.Parent && io == ia + 1 ? 1 : 0)} textos=\"{string.Join(" / ", rotulos)}\"");
                            mw.MostrarAbaStreak(); mw.UpdateLayout();
                            ocl.BringIntoView(new Rect(0, -160, 10, 260)); mw.UpdateLayout();
                            break;
                        case 1:
                            Salvar(mw, Path.Combine(pastaDiag, "aba_streak_esconder.png"));
                            // item 5: lista da fila separada do killer do streak
                            StreakController.Instance.EscolherKiller("the-trapper");
                            aba.FilaBuscaTextBox.Text = "enferm";
                            string Vis() => string.Join("|", aba.FilaKillers.Where(b => b.Visibility == Visibility.Visible).Select(b => (string)b.Tag));
                            L($"fila_busca texto=enferm visiveis={Vis()} escolhido={aba.FilaEscolhido} streak_killer={sd.RetratoKiller}");
                            aba.FilaQuantidadeTextBox.Text = "2"; aba.FilaAdicionar_Click(null, null);
                            L($"fila_adicionou {string.Join(";", FilaController.Instance.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total))} streak_killer={sd.RetratoKiller} aviso=\"{aba.FilaAvisoTextBlock.Text}\"");
                            StreakController.Instance.EscolherKiller("the-huntress");
                            L($"streak_mudou fila_escolhido={aba.FilaEscolhido} streak_killer={sd.RetratoKiller}");
                            aba.FilaBuscaTextBox.Text = "xyzw";
                            L($"fila_busca_nada visiveis=[{Vis()}] escolhido={aba.FilaEscolhido}");
                            aba.FilaBuscaTextBox.Text = "the";
                            L($"fila_busca_varios n={aba.FilaKillers.Count(b => b.Visibility == Visibility.Visible)} escolhido={aba.FilaEscolhido}");
                            var btn = aba.FilaKillers.First(b => (string)b.Tag == "the-trapper");
                            btn.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, btn));
                            L($"fila_clique escolhido={aba.FilaEscolhido} marcado={(btn.BorderBrush == StreakTabView.MarcaBrush ? 1 : 0)} streak_killer={sd.RetratoKiller} texto=\"{aba.FilaEscolhidoTextBlock.Text}\"");
                            Killers.AplicarIdiomaDosNomes(Killers.IdiomaPt);
                            L($"fila_idioma PT nurse=\"{NomeDaCelula(aba.FilaKillers.First(b => (string)b.Tag == "the-nurse"))}\" escolhido={aba.FilaEscolhido} texto=\"{aba.FilaEscolhidoTextBlock.Text}\"");
                            Killers.AplicarIdiomaDosNomes(Killers.IdiomaEn);
                            L($"fila_idioma EN nurse=\"{NomeDaCelula(aba.FilaKillers.First(b => (string)b.Tag == "the-nurse"))}\" escolhido={aba.FilaEscolhido}");
                            aba.FilaBuscaTextBox.Text = "nur";
                            ((FrameworkElement)aba.FindName("FilaKillersPanel")).BringIntoView(new Rect(0, -200, 10, 330)); mw.UpdateLayout();
                            break;
                        case 2:
                            Salvar(mw, Path.Combine(pastaDiag, "aba_fila_killers.png"));
                            // L1#7: ranking no Mover segue a chave e o streak
                            StreakController.Instance.RecordesKiller["the-nurse"] = 5;
                            Tg("MoverToggleButton").IsChecked = true;
                            L($"rk_mover_ligado {Ranking()}");
                            Tg("RankingToggleButton").IsChecked = false;
                            L($"rk_chave_desligada {Ranking()}");
                            Tg("RankingToggleButton").IsChecked = true;
                            L($"rk_chave_ligada {Ranking()}");
                            StreakController.Instance.RecordesKiller["the-trapper"] = 9; StreakController.Instance.Avisar();
                            L($"rk_recorde_novo {Ranking()}");
                            Tg("MoverToggleButton").IsChecked = false;
                            L($"rk_mover_desligado {Ranking()}");
                            break;
                        case 3: // L1#2: padrao com a escala escolhida (X1 e ganchos)
                            {
                                var x1 = DueloController.Overlay; var gk = KillerOverlayController.Overlay;
                                EscalaOverlay.Definir(EscalaOverlay.X1, 100); EscalaOverlay.Definir(EscalaOverlay.Ganchos, 100);
                                x1.ResetBounds(); gk.ResetBounds();
                                double xw = x1.Width, xh = x1.Height, gw = gk.Width, gh = gk.Height;
                                L($"esc_100 x1={N(xw)}x{N(xh)} ganchos={N(gw)}x{N(gh)}");
                                EscalaOverlay.Definir(EscalaOverlay.X1, 150); EscalaOverlay.Definir(EscalaOverlay.Ganchos, 150);
                                L($"esc_150 x1={N(x1.Width)}x{N(x1.Height)} ganchos={N(gk.Width)}x{N(gk.Height)}");
                                x1.ResetBounds(); gk.ResetBounds();
                                L($"esc_150_restaurar x1={N(x1.Width)}x{N(x1.Height)} ganchos={N(gk.Width)}x{N(gk.Height)} slider_x1={EscalaOverlay.Porcento(EscalaOverlay.X1)} slider_ganchos={EscalaOverlay.Porcento(EscalaOverlay.Ganchos)}");
                                EscalaOverlay.Definir(EscalaOverlay.X1, 145); EscalaOverlay.Definir(EscalaOverlay.Ganchos, 145);
                                L($"esc_145 x1={N(x1.Width)}x{N(x1.Height)} ganchos={N(gk.Width)}x{N(gk.Height)} esperado_x1={N(Math.Round(xw * 1.45))} esperado_ganchos={N(Math.Round(gw * 1.45))}");
                                // posicao salva fora de toda tela -> padrao (com a escala)
                                sd.DueloOverlayRect = "-99999,-99999,480,160";
                                typeof(DueloOverlayWindow).GetMethod("SetBounds", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).Invoke(x1, null);
                                L($"esc_145_fora_da_tela x1={N(x1.Width)}x{N(x1.Height)} esperado={N(Math.Round(xw * 1.45))}x{N(Math.Round(xh * 1.45))}");
                                EscalaOverlay.Definir(EscalaOverlay.X1, 100); EscalaOverlay.Definir(EscalaOverlay.Ganchos, 100);
                                x1.ResetBounds(); gk.ResetBounds();
                                // titulo da caixinha: a 2a instancia procura a janela principal pelo titulo
                                var ctor = typeof(CaixaStreak).GetConstructors(System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Instance).First();
                                var pars = ctor.GetParameters().Select(p => p.ParameterType == typeof(bool) ? (object)true : p.HasDefaultValue ? p.DefaultValue : null).ToArray();
                                caixa = (Window)ctor.Invoke(pars);
                                caixa.ShowActivated = false; caixa.Left = -30000; caixa.Top = -30000; caixa.WindowStartupLocation = WindowStartupLocation.Manual;
                                caixa.Show();
                                break;
                            }
                        case 4: // fotos: busca vazia, nada escolhido (o que a pessoa ve de primeira)
                            aba.FilaBuscaTextBox.Text = ""; aba.EscolherNaFila("");
                            mw.MostrarAbaStreak(); mw.UpdateLayout();
                            aba.FilaBuscaTextBox.BringIntoView(new Rect(0, -120, 10, 330)); mw.UpdateLayout();
                            L($"foto_busca_vazia escolhido=[{aba.FilaEscolhido}] dica={(aba.FilaBuscaDicaTextBlock.IsVisible ? 1 : 0)} texto=\"{aba.FilaEscolhidoTextBlock.Text}\"");
                            break;
                        case 5: // fotos: um killer adicionado pela lista nova (clique + quantidade + Adicionar)
                            Salvar(mw, Path.Combine(pastaDiag, "aba_fila_busca_vazia.png"));
                            {
                                var bt = aba.FilaKillers.First(b => (string)b.Tag == "the-trapper");
                                bt.RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent, bt));
                                aba.FilaQuantidadeTextBox.Text = "3"; aba.FilaAdicionar_Click(null, null);
                                ((FrameworkElement)aba.FindName("FilaLista")).BringIntoView(new Rect(0, -230, 10, 330)); mw.UpdateLayout();
                                L($"foto_fila_adicionada {string.Join(";", FilaController.Instance.Fila.Itens.Select(p => p.Slug + "=" + p.Feitos + "/" + p.Total))} escolhido={aba.FilaEscolhido}");
                            }
                            break;
                        case 6:
                            {
                                Salvar(mw, Path.Combine(pastaDiag, "aba_fila_adicionada.png"));
                                var hp = new WindowInteropHelper(mw).Handle; var hc = new WindowInteropHelper(caixa).Handle;
                                var achada = App.AcharPrimeiraInstancia();
                                L($"segunda_instancia acha_principal={(achada == hp ? 1 : 0)} acha_caixinha={(achada == hc ? 1 : 0)} titulo_caixinha=\"{caixa.Title}\" titulo_principal=\"{mw.Title}\" caixinha_visivel={(caixa.IsVisible ? 1 : 0)}");
                                caixa.Close();
                                L("FIM"); t.Stop(); Application.Current.Shutdown();
                                break;
                            }
                    }
                }
                catch (Exception ex) { L("ERRO " + ex.GetType().Name + " " + ex.Message + " " + ex.StackTrace?.Replace('\n', ' ')); t.Stop(); Application.Current.Shutdown(); }
            };
            t.Start();
        }
    }
}
