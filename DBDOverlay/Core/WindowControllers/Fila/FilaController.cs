using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows.Overlays;
using System;

namespace DBDOverlay.Core.WindowControllers.Fila
{
    // Liga a fila de pedidos (FilaPedidos.cs) a configuracao, aos atalhos, a aba e a barra (etapa 3h-5).
    // Manual e offline: a lista fica na configuracao local (FilaPedidos), como o streak. Nada aqui fala com a rede.
    public class FilaController
    {
        private static FilaController instance;
        private static FilaOverlayWindow overlay;

        // Modo de teste: mexe na fila sem gravar a configuracao do usuario
        public static bool SemGravar { get; set; }

        public FilaPedidos Fila { get; }
        private bool canBeMoved;
        // 3h-9c: com "Ocultar na minha tela" ligado, o overlay em Mover aparece; mudou, reaplica a opacidade
        public bool CanBeMoved { get => canBeMoved; set { if (canBeMoved == value) return; canBeMoved = value; global::DBDOverlay.Core.Utils.EscalaOverlay.ReaplicarTodas(); } }
        public event EventHandler Mudou;

        public static FilaController Instance => instance ?? (instance = new FilaController());

        public static FilaOverlayWindow Overlay => overlay ?? (overlay = Core.Utils.GuardaFechar.Ligar(new FilaOverlayWindow())); // 3h-8c

        public static bool OverlayCriado => overlay != null;

        private FilaController()
        {
            Fila = FilaPedidos.Ler(Settings.Default.FilaPedidos);
        }

        // O killer escolhido no streak (grade de retratos e atalhos de retrato): e nele que o +1 e o -1 da fila mexem
        public string Escolhido => Settings.Default.RetratoKiller;

        public bool Adicionar(string slug, int quantidade) => Mexeu(Fila.Adicionar(slug, quantidade), $"Queue: add {slug} {quantidade}");

        public string Definir(string slug, string total, string feitos)
        {
            var erro = Fila.Definir(slug, total, feitos);
            if (erro == null) Mexeu(true, $"Queue: set {slug}");
            return erro;
        }

        // Atalhos: +1/-1 no killer escolhido; fora da fila nao faz nada
        public bool Mais() => Mexeu(Fila.Mais(Escolhido), "Queue: +1");
        public bool Menos() => Mexeu(Fila.Menos(Escolhido), "Queue: -1");
        // 3h-10a (item 6): + e - da aba, no killer da linha (os limites sao os da fila: 0 e o total)
        public bool Mais(string slug) => Mexeu(Fila.Mais(slug), $"Queue: +1 {slug}");
        public bool Menos(string slug) => Mexeu(Fila.Menos(slug), $"Queue: -1 {slug}");
        public bool Remover(string slug) => Mexeu(Fila.Remover(slug), $"Queue: remove {slug}");
        public bool LimparConcluidos() => Mexeu(Fila.LimparConcluidos() > 0, "Queue: clear done");

        // Limpar tudo so com confirmacao (a pergunta vem de fora, pra o teste responder sim ou nao)
        public bool Limpar(Func<bool> confirmar)
        {
            if (Fila.Itens.Count == 0 || confirmar == null || !confirmar()) return false;
            Fila.Limpar();
            return Mexeu(true, "Queue: clear all");
        }

        // A pergunta do "Limpar tudo" (caixinha com foco no Cancelar). O modo de teste troca por respostas prontas.
        public static Func<bool> ConfirmarLimpar = () => UI.Windows.CaixaStreak.ConfirmarLimparFila();

        public void Avisar() => Mudou?.Invoke(this, EventArgs.Empty);

        private bool Mexeu(bool mudou, string log)
        {
            if (!mudou) return false;
            Logger.Info(log);
            if (!SemGravar)
            {
                Settings.Default.FilaPedidos = Fila.Escrever();
                Settings.Default.Save();
            }
            Avisar();
            return true;
        }
    }
}
