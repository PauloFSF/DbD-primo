using System;

namespace DBDOverlay.Core.WindowControllers.Streak
{
    // Streak local (etapa 3f): sequencia de vitorias seguidas e o recorde. Logica pura, sem tela e sem configuracao,
    // pra o modo de teste alimentar sem abrir nada. Nada aqui fala com a rede.
    public class Streak
    {
        public int Atual { get; private set; }
        public int Recorde { get; private set; }

        public Streak(int atual = 0, int recorde = 0)
        {
            Atual = Math.Max(0, atual);
            Recorde = Math.Max(Atual, Math.Max(0, recorde)); // o recorde nunca fica abaixo do atual
        }

        // Venceu: +1 no atual; passou do recorde, o recorde acompanha
        public void Venci()
        {
            Atual++;
            if (Atual > Recorde) Recorde = Atual;
        }

        // Perdeu: o atual volta a zero; o recorde fica
        public void Perdi() => Atual = 0;

        // Ajuste manual (esqueceu de apertar, apertou a mais). Nunca abaixo de zero; subindo, o recorde acompanha
        public void Ajustar(int delta)
        {
            Atual = Math.Max(0, Atual + delta);
            if (Atual > Recorde) Recorde = Atual;
        }

        // Zerar o recorde: ele volta pro atual (o recorde nunca fica abaixo do streak que esta valendo)
        public void ZerarRecorde() => Recorde = Atual;

        // 3h-4b: reset zera so a sequencia; o recorde fica (mesmo efeito do Perdi, nome proprio pro atalho)
        public void ZerarSequencia() => Atual = 0;

        // 3h-4b: Set. Grava os dois so se forem validos (>= 0 e recorde >= sequencia); senao nao muda nada
        public bool Definir(int atual, int recorde)
        {
            if (atual < 0 || recorde < 0 || recorde < atual) return false;
            Atual = atual;
            Recorde = recorde;
            return true;
        }
    }
}
