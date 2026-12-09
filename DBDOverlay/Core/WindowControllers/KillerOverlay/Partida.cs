using System;
using System.Collections.Generic;
using System.Linq;

namespace DBDOverlay.Core.WindowControllers.KillerOverlay
{
    // Logica da partida, sem WPF, sem tela e sem configuracao: so numeros e tempo.
    // Quem le a tela (ImageReader) manda uma amostra por sobrevivente a cada leitura;
    // quem desenha (KillerOverlayController) pergunta o estado e pinta.
    // Por ser pura, o modo de teste --teste-partida alimenta sequencias de amostras e confere o resultado.
    //
    // O que muda em relacao ao original (uma leitura acima do limiar ja contava gancho, uma abaixo ja soltava):
    //  1. gancho so conta depois de AmostrasParaGancho leituras seguidas acima do limiar;
    //  2. saida do gancho so vale depois de MsParaSoltar ms seguidos abaixo do limiar (e AmostrasParaSoltar leituras);
    //     uma piscada do icone no meio nao zera nada e nao dispara timer;
    //  3. gancho de novo menos de MsReganchoFalso ms depois da saida = a saida era falsa: volta pro gancho sem contar;
    //  4. no maximo MaxGanchos;
    //  5. o timer sai do relogio (agora - origem), sem laco ocupado; volta a cor padrao quando reengancha;
    //  6. sobrevivente que terminou (Sacrificed, Escaped, Dead) tem a contagem zerada na hora, como no original
    //     (escolha de projeto), mas so com AmostrasParaTerminar leituras; depois disso o lugar dele
    //     ignora leitura de gancho ate a partida acabar;
    //  7. fim da partida: todos os sobreviventes terminaram -> depois de MsSegurarFim, zera tudo.
    public sealed class RegrasPartida
    {
        public double LimiarIcone = 0.9;           // o mesmo limiar do original
        public int AmostrasParaGancho = 2;
        public int AmostrasParaSoltar = 3;
        public long MsParaSoltar = 1000;
        public long MsReganchoFalso = 4000;
        public int AmostrasParaTerminar = 2;
        public long MsLacunaMaxima = 1500;         // leitura parada por mais que isso descarta o que estava pendente
        public int MaxGanchos = 3;
        public long MsAnimacaoResgate = 1500;      // o original esperava 1,5 s antes de comecar a contar
        public long MsResistencia = 15000;         // janela latao (10 s no 2v8)
        public long MsTimerMaximo = 60000;         // o timer some depois disso (10 s no 2v8, como o original)
        public long MsSegurarFim = 4000;           // tempo mostrando o placar final antes de zerar

        public static RegrasPartida Padrao(bool modo2v8)
        {
            var r = new RegrasPartida();
            if (modo2v8)
            {
                r.MsResistencia = 10000;
                r.MsTimerMaximo = 10000;
            }
            return r;
        }
    }

    public enum EstadoSobrevivente { Livre, NoGancho, Solto, Terminou }

    public enum FaseTimer { Parado, Esperando, Resistencia, Contando }

    public enum EventoPartida { Enganchou, Soltou, SaidaFalsaDesfeita, Terminou, FimDaPartida, NovaPartida }

    public sealed class SobreviventeRastreado
    {
        public EstadoSobrevivente Estado { get; internal set; } = EstadoSobrevivente.Livre;
        public int Ganchos { get; internal set; }
        public string ComoTerminou { get; internal set; }
        public long OrigemSoltura { get; internal set; } = -1;   // primeira leitura abaixo do limiar da saida confirmada

        internal int seguidasAcima;
        internal int seguidasAbaixo;
        internal long abaixoDesde = -1;
        internal int seguidasTerminal;
        internal string ultimoTerminal;
        internal long ultimaAmostra = -1;

        internal void LimparPendentes()
        {
            seguidasAcima = 0;
            seguidasAbaixo = 0;
            abaixoDesde = -1;
            seguidasTerminal = 0;
            ultimoTerminal = null;
        }
    }

    public struct VisualTimer
    {
        public FaseTimer Fase;
        public double Segundos;
    }

    public sealed class Partida
    {
        private readonly object trava = new object();
        private readonly List<SobreviventeRastreado> sobreviventes = new List<SobreviventeRastreado>();
        private long todosTerminaramEm = -1;

        public RegrasPartida Regras { get; private set; }
        public int Quantidade => sobreviventes.Count;

        public Partida(int quantidade, RegrasPartida regras)
        {
            Reconfigurar(quantidade, regras);
        }

        public void Reconfigurar(int quantidade, RegrasPartida regras)
        {
            lock (trava)
            {
                Regras = regras ?? new RegrasPartida();
                sobreviventes.Clear();
                for (int i = 0; i < quantidade; i++) sobreviventes.Add(new SobreviventeRastreado());
                todosTerminaramEm = -1;
            }
        }

        public void Zerar()
        {
            lock (trava)
            {
                for (int i = 0; i < sobreviventes.Count; i++) sobreviventes[i] = new SobreviventeRastreado();
                todosTerminaramEm = -1;
            }
        }

        // Copia pra quem desenha (nao segura a trava fora daqui).
        public SobreviventeRastreado Ler(int i)
        {
            lock (trava)
            {
                var s = sobreviventes[i];
                return new SobreviventeRastreado { Estado = s.Estado, Ganchos = s.Ganchos, ComoTerminou = s.ComoTerminou, OrigemSoltura = s.OrigemSoltura };
            }
        }

        // simGancho: maior semelhanca com os icones de gancho; terminal: nome do icone final mais parecido
        // ("Sacrificed", "Escaped", "Dead", as chaves do ImageReader) e a semelhanca dele.
        public List<EventoPartida> Amostra(int i, double simGancho, string terminal, double simTerminal, long agora)
        {
            var eventos = new List<EventoPartida>();
            lock (trava)
            {
                var r = Regras;
                var s = sobreviventes[i];
                if (s.ultimaAmostra >= 0 && (agora < s.ultimaAmostra || agora - s.ultimaAmostra > r.MsLacunaMaxima)) s.LimparPendentes();
                s.ultimaAmostra = agora;

                if (s.Estado == EstadoSobrevivente.Terminou) return eventos;

                // 1. fim do sobrevivente (vem antes, como no original)
                if (terminal != null && simTerminal > r.LimiarIcone)
                {
                    if (s.ultimoTerminal == terminal) s.seguidasTerminal++;
                    else { s.ultimoTerminal = terminal; s.seguidasTerminal = 1; }
                    if (s.seguidasTerminal >= r.AmostrasParaTerminar)
                    {
                        s.Estado = EstadoSobrevivente.Terminou;
                        s.ComoTerminou = terminal;
                        s.Ganchos = 0;                 // zera na hora (o original tambem zerava)
                        s.OrigemSoltura = -1;
                        s.LimparPendentes();
                        eventos.Add(EventoPartida.Terminou);
                        if (todosTerminaramEm < 0 && sobreviventes.All(x => x.Estado == EstadoSobrevivente.Terminou)) todosTerminaramEm = agora;
                        return eventos;
                    }
                }
                else
                {
                    s.seguidasTerminal = 0;
                    s.ultimoTerminal = null;
                }

                // 2. gancho
                if (simGancho > r.LimiarIcone)
                {
                    s.seguidasAbaixo = 0;
                    s.abaixoDesde = -1;
                    if (s.Estado == EstadoSobrevivente.NoGancho) return eventos;
                    s.seguidasAcima++;
                    if (s.seguidasAcima < r.AmostrasParaGancho) return eventos;
                    s.seguidasAcima = 0;

                    if (s.Estado == EstadoSobrevivente.Solto && s.OrigemSoltura >= 0 && agora - s.OrigemSoltura < r.MsReganchoFalso)
                    {
                        s.Estado = EstadoSobrevivente.NoGancho;
                        s.OrigemSoltura = -1;
                        eventos.Add(EventoPartida.SaidaFalsaDesfeita);
                        return eventos;
                    }
                    s.Estado = EstadoSobrevivente.NoGancho;
                    s.OrigemSoltura = -1;
                    if (s.Ganchos < r.MaxGanchos) s.Ganchos++;
                    eventos.Add(EventoPartida.Enganchou);
                    return eventos;
                }

                // 3. abaixo do limiar
                s.seguidasAcima = 0;
                if (s.Estado != EstadoSobrevivente.NoGancho) return eventos;
                if (s.abaixoDesde < 0) s.abaixoDesde = agora;
                s.seguidasAbaixo++;
                if (s.seguidasAbaixo >= r.AmostrasParaSoltar && agora - s.abaixoDesde >= r.MsParaSoltar)
                {
                    s.Estado = EstadoSobrevivente.Solto;
                    s.OrigemSoltura = s.abaixoDesde;
                    s.seguidasAbaixo = 0;
                    s.abaixoDesde = -1;
                    eventos.Add(EventoPartida.Soltou);
                }
            }
            return eventos;
        }

        // Chamado de tempos em tempos (desenho). Devolve true quando a partida acabou e foi zerada agora.
        public bool Tique(long agora, bool zerarNoFim)
        {
            lock (trava)
            {
                if (todosTerminaramEm < 0 || !zerarNoFim) return false;
                if (agora - todosTerminaramEm < Regras.MsSegurarFim) return false;
                for (int i = 0; i < sobreviventes.Count; i++) sobreviventes[i] = new SobreviventeRastreado();
                todosTerminaramEm = -1;
                return true;
            }
        }

        public bool AlgumaCoisaMarcada()
        {
            lock (trava) return sobreviventes.Any(s => s.Ganchos > 0 || s.Estado != EstadoSobrevivente.Livre);
        }

        public VisualTimer Timer(int i, long agora)
        {
            lock (trava)
            {
                var r = Regras;
                var s = sobreviventes[i];
                var v = new VisualTimer { Fase = FaseTimer.Parado, Segundos = 0 };
                if (s.Estado != EstadoSobrevivente.Solto || s.OrigemSoltura < 0) return v;
                long inicio = s.OrigemSoltura + r.MsAnimacaoResgate;
                if (agora < inicio) { v.Fase = FaseTimer.Esperando; return v; }
                long passou = agora - inicio;
                if (passou > r.MsTimerMaximo) return v;
                v.Segundos = Math.Round(passou / 1000.0, 1);
                v.Fase = passou < r.MsResistencia - 100 ? FaseTimer.Resistencia : FaseTimer.Contando;
                return v;
            }
        }
    }

    // Escala da HUD do jogo (opcao do jogo, em %). O quadro dos sobreviventes encolhe em direcao ao canto
    // de baixo-esquerda da tela; aplicar a escala num retangulo pensado pra 100% e uma transformacao afim:
    // x*k, alturaTela - (alturaTela - y)*k, largura*k, altura*k.
    public static class EscalaHud
    {
        public const int Minima = 50, Maxima = 150, Padrao = 100;

        public static int Valida(int pct) => pct < Minima || pct > Maxima ? Padrao : pct;

        public static double[] Aplicar(double x, double y, double largura, double altura, double alturaTela, int pct)
        {
            double k = Valida(pct) / 100.0;
            return new[] { x * k, alturaTela - (alturaTela - y) * k, largura * k, altura * k };
        }

        // Leva um retangulo que estava certo na escala "de" pra escala "para".
        public static double[] Trocar(double x, double y, double largura, double altura, double alturaTela, int de, int para)
        {
            double k = Valida(para) / (double)Valida(de);
            return new[] { x * k, alturaTela - (alturaTela - y) * k, largura * k, altura * k };
        }
    }
}
