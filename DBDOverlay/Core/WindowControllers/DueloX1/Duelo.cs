using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace DBDOverlay.Core.WindowControllers.DueloX1
{
    // X1 (duelo de dois jogadores), 100% local: logica pura, sem WPF, sem rede, sem configuracao.
    // Cada lado joga uma vez com o cronometro correndo; um atalho so avanca as etapas:
    //   Pronto -> Lado1Correndo -> Lado1Feito -> Lado2Correndo -> Fim -> (avancar de novo) Pronto
    // No Fim, o criterio (menor ou maior tempo) decide o vencedor e soma no placar; a rodada vai pro historico.
    // O relogio vem de fora (ms), entao o modo de teste --teste-duelo controla o tempo.
    // Comparacao em centesimos, o que o overlay mostra: tempos que aparecem iguais sao empate.
    public enum FaseDuelo { Pronto, Lado1Correndo, Lado1Feito, Lado2Correndo, Fim }

    public sealed class RodadaDuelo
    {
        public string Nome1 { get; set; }
        public string Nome2 { get; set; }
        public long Ms1 { get; set; }
        public long Ms2 { get; set; }
        public int Vencedor { get; set; }        // 0 empate, 1 ou 2
    }

    public sealed class Duelo
    {
        public const int MaxHistorico = 20;

        private readonly Func<long> relogio;
        private long inicio1 = -1, inicio2 = -1;  // relogio na largada de cada lado
        private long ms1, ms2;                     // tempo fechado de cada lado
        private readonly List<RodadaDuelo> historico = new List<RodadaDuelo>();

        public FaseDuelo Fase { get; private set; } = FaseDuelo.Pronto;
        public int Vitorias1 { get; private set; }
        public int Vitorias2 { get; private set; }
        public int Vencedor { get; private set; }  // vale so no Fim
        public bool MenorTempoVence { get; set; } = true;
        public IReadOnlyList<RodadaDuelo> Historico => historico;

        public Duelo(Func<long> relogio)
        {
            this.relogio = relogio ?? throw new ArgumentNullException(nameof(relogio));
        }

        public bool Correndo => Fase == FaseDuelo.Lado1Correndo || Fase == FaseDuelo.Lado2Correndo;

        public long Ms1Agora => Fase == FaseDuelo.Lado1Correndo ? Math.Max(0, relogio() - inicio1) : (Fase == FaseDuelo.Pronto ? 0 : ms1);
        public long Ms2Agora => Fase == FaseDuelo.Lado2Correndo ? Math.Max(0, relogio() - inicio2) : (Fase == FaseDuelo.Fim ? ms2 : 0);

        // O que o proximo avancar faz, pra botao e dica (nomes ja resolvidos por quem chama)
        public string ProximaAcao(string nome1, string nome2)
        {
            switch (Fase)
            {
                case FaseDuelo.Pronto: return "Começar " + nome1;
                case FaseDuelo.Lado1Correndo: return "Parar " + nome1;
                case FaseDuelo.Lado1Feito: return "Começar " + nome2;
                case FaseDuelo.Lado2Correndo: return "Parar " + nome2;
                default: return "Nova rodada";
            }
        }

        // Devolve a fase nova. nome1/nome2 so entram no historico quando a rodada fecha.
        public FaseDuelo Avancar(string nome1, string nome2)
        {
            long agora = relogio();
            switch (Fase)
            {
                case FaseDuelo.Pronto:
                    ms1 = ms2 = 0;
                    inicio1 = agora;
                    Fase = FaseDuelo.Lado1Correndo;
                    break;
                case FaseDuelo.Lado1Correndo:
                    ms1 = Math.Max(0, agora - inicio1);
                    Fase = FaseDuelo.Lado1Feito;
                    break;
                case FaseDuelo.Lado1Feito:
                    inicio2 = agora;
                    Fase = FaseDuelo.Lado2Correndo;
                    break;
                case FaseDuelo.Lado2Correndo:
                    ms2 = Math.Max(0, agora - inicio2);
                    Fase = FaseDuelo.Fim;
                    Decidir(nome1, nome2);
                    break;
                default:
                    ZerarRodada();
                    break;
            }
            return Fase;
        }

        // Cancela a rodada em andamento (nao mexe no placar nem no historico)
        public void ZerarRodada()
        {
            ms1 = ms2 = 0;
            inicio1 = inicio2 = -1;
            Vencedor = 0;
            Fase = FaseDuelo.Pronto;
        }

        public void ZerarPlacar()
        {
            Vitorias1 = Vitorias2 = 0;
        }

        public void LimparHistorico() => historico.Clear();

        public static long Centesimos(long ms) => ms / 10;

        private void Decidir(string nome1, string nome2)
        {
            long c1 = Centesimos(ms1), c2 = Centesimos(ms2);
            if (c1 == c2) Vencedor = 0;
            else if (MenorTempoVence) Vencedor = c1 < c2 ? 1 : 2;
            else Vencedor = c1 > c2 ? 1 : 2;
            if (Vencedor == 1) Vitorias1++;
            if (Vencedor == 2) Vitorias2++;
            historico.Add(new RodadaDuelo { Nome1 = nome1, Nome2 = nome2, Ms1 = ms1, Ms2 = ms2, Vencedor = Vencedor });
            if (historico.Count > MaxHistorico) historico.RemoveRange(0, historico.Count - MaxHistorico);
        }

        // ---------- historico salvo na configuracao: uma rodada por linha, campos separados por TAB ----------
        public string HistoricoComoTexto()
        {
            var sb = new StringBuilder();
            foreach (var r in historico)
                sb.Append(Limpo(r.Nome1)).Append('\t').Append(Limpo(r.Nome2)).Append('\t')
                  .Append(r.Ms1.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.Ms2.ToString(CultureInfo.InvariantCulture)).Append('\t')
                  .Append(r.Vencedor.ToString(CultureInfo.InvariantCulture)).Append('\n');
            return sb.ToString();
        }

        // Linha estragada e ignorada (nao derruba o app); fica so o fim da lista, ate MaxHistorico.
        public void CarregarHistorico(string texto)
        {
            historico.Clear();
            foreach (var linha in (texto ?? string.Empty).Split(new[] { '\n', '\r' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var c = linha.Split('\t');
                if (c.Length != 5) continue;
                if (!long.TryParse(c[2], NumberStyles.Integer, CultureInfo.InvariantCulture, out var a) || a < 0) continue;
                if (!long.TryParse(c[3], NumberStyles.Integer, CultureInfo.InvariantCulture, out var b) || b < 0) continue;
                if (!int.TryParse(c[4], NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) || v < 0 || v > 2) continue;
                historico.Add(new RodadaDuelo { Nome1 = c[0], Nome2 = c[1], Ms1 = a, Ms2 = b, Vencedor = v });
            }
            if (historico.Count > MaxHistorico) historico.RemoveRange(0, historico.Count - MaxHistorico);
        }

        private static string Limpo(string s) => (s ?? string.Empty).Replace('\t', ' ').Replace('\r', ' ').Replace('\n', ' ');

        // ---------- formato do tempo ----------
        // ate 1 min: "7,05"; ate 1 h: "1:02,30"; depois: "1:00:02,30". Separador decimal vem de quem chama.
        public static string Formatar(long ms, char decimalSep)
        {
            if (ms < 0) ms = 0;
            long cent = ms / 10;
            long seg = cent / 100, cc = cent % 100;
            long h = seg / 3600, m = seg / 60 % 60, s = seg % 60;
            string resto = cc.ToString("00", CultureInfo.InvariantCulture);
            if (h > 0) return $"{h}:{m:00}:{s:00}{decimalSep}{resto}";
            if (m > 0) return $"{m}:{s:00}{decimalSep}{resto}";
            return $"{s}{decimalSep}{resto}";
        }

        // Diferenca entre os dois lados, no mesmo formato, em centesimos (o que aparece na tela)
        public static string FormatarDiferenca(long msA, long msB, char decimalSep)
            => Formatar(Math.Abs(Centesimos(msA) - Centesimos(msB)) * 10, decimalSep);

        public static string NomeOuPadrao(string nome, int lado)
            => string.IsNullOrWhiteSpace(nome) ? $"Jogador {lado}" : nome.Trim();
    }
}
