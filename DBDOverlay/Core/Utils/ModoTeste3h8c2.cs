using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Styles;
using DBDOverlay.UI.Windows;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
using System.Windows.Threading;

namespace DBDOverlay.Core.Utils
{
    // Testes da 3h-8c parte 2 (achados 3, 4 e 6 da revisao da Nova).
    //   --teste-3h8c2 <saida>   (achado 6, sem tela e sem gravar) roda o Set, o Zerar recorde e o +1 no controller e grava
    //                           <saida>\3h8c2.txt com o P. BEST do killer, o do cartao Compacto e o ranking depois de cada passo
    //   No app normal (so com as chaves; sinal de teste do rodizio, achado 3):
    //   --diag-rodizio-ms N          o passo do rodizio vale N ms em vez de 1 s (30 passos de cartao, 15 de ranking)
    //   --diag-escala-no-ranking N   na 1a vez que o ranking aparece, 300 ms depois, a escala do streak vai pra N%
    //                                (o mesmo caminho do slider da aba)
    //   --diag-layout-no-ranking X   idem, troca o layout do cartao pra X (o mesmo caminho da caixa da aba) e, 1 s depois,
    //                                volta pro layout de antes (sem arrastar: a ida e volta nao pode fazer a janela andar)
    public static class ModoTeste3h8c2
    {
        public static bool Tentar(string[] args)
        {
            int i = Array.IndexOf(args, "--teste-3h8c2");
            if (i < 0) return false;
            StreakController.SemGravar = true;
            Application.Current.ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var saida = args[i + 1];
            Directory.CreateDirectory(saida);
            var o = new StringBuilder();
            try { Rodar(o); }
            catch (Exception e) { o.Append("ERRO ").Append(e.GetType().Name).Append(' ').Append(e.Message.Replace('\n', ' ')).Append(' ').Append(e.StackTrace?.Replace('\n', ' ')).Append('\n'); }
            File.WriteAllText(Path.Combine(saida, "3h8c2.txt"), o.ToString(), new UTF8Encoding(false));
            return true;
        }

        private const string A = "the-trapper", B = "the-wraith", C = "the-nurse";

        private static void Rodar(StringBuilder o)
        {
            var s = Settings.Default; // so memoria: SemGravar e nada aqui chama Save
            s.EstiloOverlay = EstiloOverlay.BR;
            EstiloOverlay.AplicarDaConfiguracao();
            s.LayoutCartao = EstiloOverlay.CompactoFiel;
            s.RetratoKiller = A;
            s.StreakAtual = 2; s.StreakRecorde = 9;
            s.RecordesPorKiller = $"{A}=7;{B}=9;{C}=4";
            var c = StreakController.Instance;
            Foto(o, "inicio");
            o.Append("texto_zerar ").Append(CaixaStreak.TextoZerarRecorde().Replace('\n', ' ')).Append('\n');
            c.Definir("3", "5"); Foto(o, "set_3_5");           // A desce de 7 pra 5
            c.Ajustar(+1); Foto(o, "mais1_a");                   // atual 4: P. BEST fica 5
            c.Ajustar(+1); c.Ajustar(+1); Foto(o, "mais1_b");    // atual 6: P. BEST sobe pra 6
            c.Ajustar(-1); c.Ajustar(-1); c.Ajustar(-1); Foto(o, "menos3"); // atual 3: P. BEST continua 6
            c.ZerarRecorde(() => false); Foto(o, "zerar_nao");   // cancelado: nada muda
            c.ZerarRecorde(() => true); Foto(o, "zerar_sim");    // A volta pra 3
            c.Venci(); Foto(o, "venci");                         // atual 4: sobe pra 4
            c.Definir("0", "0"); Foto(o, "set_0_0");             // A sai do ranking
            c.EscolherKiller(B); c.Definir("1", "2"); Foto(o, "set_b_1_2"); // so B muda
            c.EscolherKiller(string.Empty); c.Definir("0", "1"); c.ZerarRecorde(() => true); Foto(o, "sem_killer"); // nenhum killer muda
            o.Append("texto_zerar_sem_killer ").Append(CaixaStreak.TextoZerarRecorde()).Append('\n');
            o.Append("FIM\n");
        }

        private static void Foto(StringBuilder o, string passo)
        {
            var c = StreakController.Instance;
            var k = c.Killer;
            var pb = c.PBDe(Killers.PorSlug(A), c.Streak);
            var cartao = StreakOverlayWindow.CriarCartao(EstiloOverlay.CompactoFiel, c.Streak, Killers.PorSlug(A), null, null, true, true, pb, null, 1.0) as CartaoCompacto;
            var rank = string.Join(",", Recordes.Top(c.RecordesKiller).Select(x => x.Slug + "=" + x.Recorde));
            o.Append(passo).Append(" atual=").Append(c.Streak.Atual).Append(" recorde=").Append(c.Streak.Recorde)
             .Append(" killer=").Append(k?.Slug ?? "-")
             .Append(" pb_a=").Append(pb).Append(" cartao_pb_a=").Append(cartao?.RecordeNumero?.Text ?? "?")
             .Append(" a=").Append(Val(c, A)).Append(" b=").Append(Val(c, B)).Append(" c=").Append(Val(c, C))
             .Append(" ranking=").Append(rank).Append('\n');
        }

        private static int Val(StreakController c, string slug) => c.RecordesKiller.TryGetValue(slug, out var v) ? v : 0;

        // ---------- sinais do app normal ----------
        private static int escalaNoRanking;
        private static string layoutNoRanking;

        public static void LerDiag(string[] args)
        {
            int j = Array.IndexOf(args, "--diag-escala-no-ranking");
            if (j >= 0 && j + 1 < args.Length) int.TryParse(args[j + 1], out escalaNoRanking);
            j = Array.IndexOf(args, "--diag-layout-no-ranking");
            if (j >= 0 && j + 1 < args.Length) layoutNoRanking = args[j + 1];
        }

        // Chamado depois que o overlay do streak abriu: olha a cada 50 ms; na 1a vez que o ranking aparece, faz a troca
        public static void Rodar()
        {
            if (escalaNoRanking <= 0 && layoutNoRanking == null) return;
            var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(50) };
            int depois = -1;
            string layoutAntes = null;
            t.Tick += (s, e) =>
            {
                if (!StreakController.OverlayCriado) return;
                if (layoutAntes != null)
                {
                    if (++depois < 26) return;
                    t.Stop();
                    Logger.Info("diag 3h-8c2: layout de volta pro " + layoutAntes);
                    Settings.Default.LayoutCartao = layoutAntes;
                    Settings.Default.Save();
                    StreakController.Overlay.TrocarArranjo();
                    return;
                }
                if (depois < 0) { if (StreakController.Overlay.MostrandoRanking) depois = 0; return; }
                if (++depois < 6) return;
                t.Stop();
                if (!StreakController.Overlay.MostrandoRanking) { Logger.Info("diag 3h-8c2: o ranking saiu antes da troca"); return; }
                if (escalaNoRanking > 0)
                {
                    Logger.Info("diag 3h-8c2: escala " + escalaNoRanking + " com o ranking na tela");
                    EscalaOverlay.Definir(EscalaOverlay.Streak, escalaNoRanking);
                }
                else
                {
                    Logger.Info("diag 3h-8c2: layout " + layoutNoRanking + " com o ranking na tela");
                    layoutAntes = Settings.Default.LayoutCartao;
                    Settings.Default.LayoutCartao = layoutNoRanking;
                    Settings.Default.Save();
                    StreakController.Overlay.TrocarArranjo();
                    var w = StreakController.Overlay; // 3h-8c parte 4: o teste mede a ida aqui, antes da volta
                    Logger.Info($"diag 3h-8c2: ida janela {w.Left:0},{w.Top:0},{w.Width:0},{w.Height:0} gravado {Settings.Default.StreakOverlayRect}");
                    t.Start(); // segue contando pra volta
                }
            };
            t.Start();
        }
    }
}
