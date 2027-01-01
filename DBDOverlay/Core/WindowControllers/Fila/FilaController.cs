using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows.Overlays;
using System;
using System.Linq;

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

        // 3h-11 (item 1): ate a v1.1 o "Adicionar" da fila usava o killer do streak, entao o atalho (que mexe nele) sempre
        // achava o killer na fila. Desde a v1.2 a fila tem escolha propria e o killer do streak pode nao estar nela: o atalho
        // nao fazia nada, calado. Agora: o killer do streak, se estiver na fila (como antes); senao o escolhido na grade da
        // fila; senao o primeiro que ainda falta. Fila vazia: nada.
        public static string EscolhidoNaFila { get; set; } = string.Empty; // a aba atualiza (grade da fila)
        public string AlvoDoAtalho()
        {
            bool Tem(string s) => !string.IsNullOrEmpty(s) && Fila.Itens.Any(i => i.Slug == s);
            // 3h-11 etapa 3: o survivor da foto do cartao, se estiver na fila, vem antes (e ele que aparece no cartao)
            if (Tem(Settings.Default.RetratoSurvivor)) return Settings.Default.RetratoSurvivor;
            if (Tem(Escolhido)) return Escolhido;
            if (Tem(EscolhidoNaFila)) return EscolhidoNaFila;
            return Fila.Itens.FirstOrDefault(i => i.Feitos < i.Total)?.Slug ?? Fila.Itens.FirstOrDefault()?.Slug ?? string.Empty;
        }
        public bool Mais() { var s = AlvoDoAtalho(); return Mexeu(Fila.Mais(s), $"Queue: +1 (hotkey) {s}"); }
        public bool Menos() { var s = AlvoDoAtalho(); return Mexeu(Fila.Menos(s), $"Queue: -1 (hotkey) {s}"); }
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
