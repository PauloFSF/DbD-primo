using DBDOverlay.Core.Utils;
using DBDOverlay.Properties;
using DBDOverlay.UI.Windows.Overlays;
using System;

namespace DBDOverlay.Core.WindowControllers.Streak
{
    // Liga o streak (Streak.cs) e o retrato do killer a configuracao, aos atalhos e ao overlay (etapa 3f).
    // Nada aqui fala com a rede: o streak fica na configuracao local e o retrato e lido de uma pasta do computador.
    public class StreakController
    {
        private static StreakController instance;
        private static StreakOverlayWindow overlay;

        // Modo de teste: mexe no streak sem gravar a configuracao do usuario
        public static bool SemGravar { get; set; }

        public Streak Streak { get; }
        // 3h-3a: recorde de cada killer (ranking do estilo BR), guardado em RecordesPorKiller
        public System.Collections.Generic.Dictionary<string, int> RecordesKiller { get; }
        // 3h-4a: WR digitado por killer (Compacto), guardado em WRPorKiller no mesmo formato do recorde
        public System.Collections.Generic.Dictionary<string, int> WRKiller { get; }
        private bool canBeMoved;
        // 3h-9c: com "Ocultar na minha tela" ligado, o overlay em Mover aparece; mudou, reaplica a opacidade
        public bool CanBeMoved { get => canBeMoved; set { if (canBeMoved == value) return; canBeMoved = value; global::DBDOverlay.Core.Utils.EscalaOverlay.ReaplicarTodas(); } }
        public event EventHandler Mudou;

        public static StreakController Instance
        {
            get
            {
                if (instance == null) instance = new StreakController();
                return instance;
            }
        }

        public static StreakOverlayWindow Overlay
        {
            get
            {
                if (overlay == null) overlay = Core.Utils.GuardaFechar.Ligar(new StreakOverlayWindow()); // 3h-8c
                return overlay;
            }
        }

        public static bool OverlayCriado => overlay != null;

        private StreakController()
        {
            Streak = new Streak(Settings.Default.StreakAtual, Settings.Default.StreakRecorde);
            RecordesKiller = Recordes.Ler(Settings.Default.RecordesPorKiller);
            WRKiller = Recordes.Ler(Settings.Default.WRPorKiller);
        }

        // P. BEST do Compacto: o recorde do killer escolhido (0 se ainda nao tem); sem killer, o recorde geral
        public int PBDe(Killer k, Streak s) => k == null ? s.Recorde : RecordesKiller.TryGetValue(k.Slug, out var r) ? r : 0;

        // WR do killer, ou null (vazio: o Compacto nao mostra a etiqueta WR e nao alterna)
        public int? WRDe(Killer k) => k != null && WRKiller.TryGetValue(k.Slug, out var w) ? w : (int?)null;

        // Texto da aba: vazio ou "0" apaga, numero positivo grava, o resto nao muda nada. Devolve se aceitou.
        public bool DefinirWR(string slug, string texto)
        {
            if (!Recordes.DefinirWR(WRKiller, slug, texto)) return false;
            if (!SemGravar) { Settings.Default.WRPorKiller = Recordes.Escrever(WRKiller); Settings.Default.Save(); }
            Avisar();
            return true;
        }

        public Killer Killer => Killers.PorSlug(Settings.Default.RetratoKiller);
        public string PastaRetratos => Killers.Pasta(Settings.Default.RetratosPasta);
        // 3h-11 etapa 3: survivor escolhido = so a foto do cartao muda; o contador, o recorde e o BEST seguem o killer do streak
        public Killer Survivor => Survivors.PorSlug(Settings.Default.RetratoSurvivor);
        public string ArquivoRetrato => Survivor != null ? Survivors.ProcurarRetrato(PastaRetratos, Survivor) : Killers.ProcurarRetrato(PastaRetratos, Killer);
        // 3h-11 etapa 3: de quem e o NOME debaixo da foto do cartao (o ponto unico da troca). 3h-11 etapa 4: o do survivor,
        // quando ha um (o BEST, o WR e o contador continuam os do killer). Junto com o NOME_SEGUE_SURVIVOR do
        // teste de conferencia; a janela do cartao mede tambem o nome mais longo dos survivors (TamanhoPadraoCartao)
        public static readonly bool NomeSegueSurvivor = true;
        public Killer NoCartao => NomeSegueSurvivor && Survivor != null ? Survivor : Killer;

        public void Venci() { Streak.Venci(); Recordes.Registrar(RecordesKiller, Settings.Default.RetratoKiller, Streak.Atual); Logger.Info($"Streak: win ({Streak.Atual}, best {Streak.Recorde})"); Gravar(); }

        public void Perdi() { Streak.Perdi(); Logger.Info($"Streak: loss (best {Streak.Recorde})"); Gravar(); }

        public void Ajustar(int delta) { Streak.Ajustar(delta); Recordes.Registrar(RecordesKiller, Settings.Default.RetratoKiller, Streak.Atual); Gravar(); }

        // 3h-4b: reset da sequencia (atalho e botao); o recorde nao muda
        public void Resetar() { Streak.ZerarSequencia(); Logger.Info($"Streak: reset (best {Streak.Recorde})"); Gravar(); }

        // 3h-4b: Set (caixinha). Texto da sequencia e do recorde; devolve null se gravou, ou o aviso (e nao muda nada)
        public string Definir(string sequencia, string recorde)
        {
            var erro = ValidarSet(sequencia, recorde, out int a, out int r);
            if (erro != null) return erro;
            Streak.Definir(a, r);
            Recordes.Fixar(RecordesKiller, Settings.Default.RetratoKiller, Streak.Recorde); // 3h-8c: P. BEST e ranking do killer = o recorde setado
            Logger.Info($"Streak: set ({Streak.Atual}, best {Streak.Recorde})");
            Gravar();
            return null;
        }

        // So digitos (inteiro >= 0, ate 6 algarismos) e recorde >= sequencia. null = valido
        public static string ValidarSet(string sequencia, string recorde, out int a, out int r)
        {
            a = r = 0;
            bool Ler(string t, out int n) => int.TryParse((t ?? string.Empty).Trim(), System.Globalization.NumberStyles.None,
                System.Globalization.CultureInfo.InvariantCulture, out n) && n <= 999999;
            if (!Ler(sequencia, out a)) return "Sequência: use um número inteiro de 0 a 999999.";
            if (!Ler(recorde, out r)) return "Recorde: use um número inteiro de 0 a 999999.";
            if (r < a) return "O recorde não pode ser menor que a sequência.";
            return null;
        }

        // Zerar o recorde so com confirmacao (a pergunta vem de fora, pra o teste responder sim ou nao)
        public bool ZerarRecorde(Func<bool> confirmar)
        {
            if (!ZerarRecordeSeConfirmar(Streak, confirmar)) return false;
            Recordes.Fixar(RecordesKiller, Settings.Default.RetratoKiller, Streak.Recorde); // 3h-8c: P. BEST e ranking do killer voltam junto
            Logger.Info("Streak: best reset");
            Gravar();
            return true;
        }

        // Mesmo caminho da aba, sem tela: o modo de teste chama com "sim" e com "nao"
        public static bool ZerarRecordeSeConfirmar(Streak s, Func<bool> confirmar)
        {
            if (confirmar == null || !confirmar()) return false;
            s.ZerarRecorde();
            return true;
        }

        public void TrocarKiller(int passo)
        {
            var k = Killers.Vizinho(Settings.Default.RetratoKiller, passo);
            EscolherKiller(k?.Slug ?? string.Empty);
        }

        public void EscolherKiller(string slug)
        {
            Settings.Default.RetratoKiller = slug ?? string.Empty;
            Settings.Default.RetratoSurvivor = string.Empty; // 3h-11 etapa 3: a foto segue a ultima escolha (killer depois de survivor volta pro killer)
            if (!SemGravar) Settings.Default.Save();
            Avisar();
        }

        // 3h-11 etapa 3: so a foto do cartao; o killer do streak (contador, recorde, BEST) nao muda. Vazio ou desconhecido = sem survivor
        public void EscolherSurvivor(string slug)
        {
            Settings.Default.RetratoSurvivor = Survivors.PorSlug(slug)?.Slug ?? string.Empty;
            if (!SemGravar) Settings.Default.Save();
            Avisar();
        }

        public void Avisar() => Mudou?.Invoke(this, EventArgs.Empty);

        private void Gravar()
        {
            if (!SemGravar)
            {
                Settings.Default.StreakAtual = Streak.Atual;
                Settings.Default.StreakRecorde = Streak.Recorde;
                Settings.Default.RecordesPorKiller = Recordes.Escrever(RecordesKiller);
                Settings.Default.Save();
            }
            Avisar();
        }
    }
}
