using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.UI.Tabs;
using DBDOverlay.UI.Windows;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Sinais de teste da 3h-9a, no app normal (so com as chaves):
    //   --diag-mudanca-no-ranking A   (item 1) quando o ranking esta na tela ha 3 passos do rodizio, faz a mudanca A pelo mesmo
    //                                 caminho do atalho/aba (venci, perdi, killer, set, zerar, mais) e loga a janela; "nada" nao
    //                                 muda nada (par negativo); "cartao" faz um venci com o CARTAO na tela, no passo 20.
    //                                 Depois loga quantos passos do rodizio ate a proxima troca de tela.
    //   --diag-rodinha                (item 5) na aba Streak: rodinha pra baixo e pra cima em cima da grade dos killers e
    //                                 pra baixo em cima da caixa do layout (fechada, com foco), pelo mesmo caminho de eventos
    //                                 do mouse (PreviewMouseWheel e depois MouseWheel, do elemento pra cima); loga as rolagens.
    public static class ModoTeste3h9a
    {
        private static string acao;
        private static bool rodinha;

        public static void LerDiag(string[] args)
        {
            int i = Array.IndexOf(args, "--diag-mudanca-no-ranking");
            if (i >= 0 && i + 1 < args.Length) acao = args[i + 1];
            rodinha = Array.IndexOf(args, "--diag-rodinha") >= 0;
        }

        public static void Rodar()
        {
            if (acao != null) RodarMudanca();
            if (rodinha) RodarRodinha();
        }

        private static string Janela(Window w) => $"{w.Left:0},{w.Top:0},{w.Width:0},{w.Height:0}";

        private static void RodarMudanca()
        {
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(40) };
            int fase = 0, passosAcao = 0;
            bool rankingAntes = false;
            t.Tick += (s, e) =>
            {
                if (!StreakController.OverlayCriado) return;
                var w = StreakController.Overlay;
                var c = StreakController.Instance;
                if (fase == 0)
                {
                    bool pronto = acao == "cartao" ? !w.MostrandoRanking && w.Segundos >= 20 : w.MostrandoRanking && w.Segundos >= 3;
                    if (!pronto) return;
                    rankingAntes = w.MostrandoRanking;
                    Logger.Info($"diag 3h-9a: antes de {acao} ranking={w.MostrandoRanking} segundos={w.Segundos} passos={w.Passos} janela {Janela(w)}");
                    switch (acao)
                    {
                        case "venci": case "cartao": c.Venci(); break;
                        case "perdi": c.Perdi(); break;
                        case "killer": c.EscolherKiller("the-oni"); break;
                        case "set": c.Definir("4", "9"); break;
                        case "zerar": c.ZerarRecorde(() => true); break;
                        case "mais": c.Ajustar(1); break;
                    }
                    passosAcao = w.Passos; fase = 1;
                    Logger.Info($"diag 3h-9a: depois de {acao} ranking={w.MostrandoRanking} segundos={w.Segundos} passos={w.Passos} janela {Janela(w)}");
                    return;
                }
                if (w.MostrandoRanking == (acao == "nada" ? rankingAntes : false)) return; // ainda na mesma tela
                t.Stop();
                Logger.Info($"diag 3h-9a: proxima troca apos {w.Passos - passosAcao} passos (ranking={w.MostrandoRanking}) janela {Janela(w)}");
            };
            t.Start();
        }

        private static void Roda(UIElement el, int delta)
        {
            var p = new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.PreviewMouseWheelEvent, Source = el };
            el.RaiseEvent(p);
            if (p.Handled) return;
            el.RaiseEvent(new MouseWheelEventArgs(Mouse.PrimaryDevice, Environment.TickCount, delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = el });
        }

        private static void RodarRodinha()
        {
            var passos = new List<Action>();
            ScrollViewer pagina = null, grade = null; ComboBox combo = null; UIElement alvo = null;
            string Foto() => $"grade={grade.VerticalOffset:0}/{grade.ScrollableHeight:0} pagina={pagina.VerticalOffset:0}/{pagina.ScrollableHeight:0} combo={combo.SelectedIndex}";
            passos.Add(() =>
            {
                var mw = (MainWindow)Application.Current.MainWindow;
                var aba = (StreakTabView)mw.ViewContent.Content;
                pagina = (ScrollViewer)aba.FindName("StreakScroll"); grade = (ScrollViewer)aba.FindName("GradeScroll");
                combo = (ComboBox)aba.FindName("LayoutComboBox"); alvo = grade.Content as UIElement ?? grade;
                pagina.ScrollToTop(); grade.ScrollToTop();
            });
            passos.Add(() => Logger.Info("diag 3h-9a rodinha inicio 0 " + Foto()));
            // 3h-11: 100 passos (48 px cada = 4800 px) pra chegar ao fim da grade E da pagina; com 60 a pagina (2539 px desde a
            // etapa 2 do 3h-11, 2433 antes) parava em 2448 e o teste nao via o fim. O conferir exige o fim nos dois sentidos.
            for (int i = 1; i <= 100; i++) { int n = i; passos.Add(() => Roda(alvo, -120)); passos.Add(() => Logger.Info($"diag 3h-9a rodinha desce {n} " + Foto())); }
            for (int i = 1; i <= 100; i++) { int n = i; passos.Add(() => Roda(alvo, 120)); passos.Add(() => Logger.Info($"diag 3h-9a rodinha sobe {n} " + Foto())); }
            passos.Add(() => { pagina.ScrollToTop(); combo.Focus(); });
            passos.Add(() => Logger.Info("diag 3h-9a rodinha caixa 0 " + Foto() + " foco=" + combo.IsKeyboardFocusWithin));
            for (int i = 1; i <= 3; i++) { int n = i; passos.Add(() => Roda(combo, -120)); passos.Add(() => Logger.Info($"diag 3h-9a rodinha caixa {n} " + Foto() + " aberta=" + combo.IsDropDownOpen)); }
            passos.Add(() => Logger.Info("diag 3h-9a rodinha fim"));
            int k = 0, espera = 0;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(30) };
            t.Tick += (s, e) =>
            {
                if (espera++ < 50) return; // ~1,5 s pra a aba montar
                try { passos[k++](); }
                catch (Exception ex) { Logger.Info("diag 3h-9a rodinha ERRO " + ex.GetType().Name + ": " + ex.Message); t.Stop(); return; }
                if (k >= passos.Count) t.Stop();
            };
            t.Start();
        }
    }
}
