using DBDOverlay.Core.WindowControllers.Streak;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DBDOverlay.Core.WindowControllers.Fila
{
    // Fila de pedidos por killer (etapa 3h-5): o streamer anota quantas partidas de cada killer pediram (total) e quantas ja
    // jogou (feitos). Manual e offline: nada aqui fala com a rede. Logica pura, sem tela e sem configuracao, pra o modo de
    // teste alimentar sem abrir nada. Guardada na configuracao como "slug=feitos/total;slug=feitos/total" (na ordem da fila).
    public sealed class PedidoFila
    {
        public string Slug { get; }
        public Killer Killer { get; }
        public int Total { get; internal set; }
        public int Feitos { get; internal set; }

        public PedidoFila(Killer killer, int total, int feitos)
        {
            Killer = killer; Slug = killer.Slug; Total = total; Feitos = feitos;
        }

        public int Faltam => Total - Feitos;
        // Concluido sai da barra, mas fica na lista (com marca) ate o streamer limpar
        public bool Concluido => Feitos >= Total;
    }

    public class FilaPedidos
    {
        public const int Maximo = 99999;
        private readonly List<PedidoFila> itens = new List<PedidoFila>();

        public IReadOnlyList<PedidoFila> Itens => itens;
        // "N na fila" = soma de (total - feitos) de todos os pedidos
        public int NaFila => itens.Sum(p => p.Faltam);
        // O que a barra mostra: os que ainda faltam, na ordem da fila
        public IList<PedidoFila> NaBarra => itens.Where(p => !p.Concluido).ToList();

        public PedidoFila De(string slug) => itens.FirstOrDefault(p => p.Slug == slug);

        // Adiciona o killer com a quantidade; se ele ja esta na fila, soma no total. Quantidade 1 a 99999; killer desconhecido nao entra
        public bool Adicionar(string slug, int quantidade)
        {
            var k = Survivors.PersonagemPorSlug(slug); // 3h-11 etapa 3: survivor tambem entra
            if (k == null || quantidade < 1 || quantidade > Maximo) return false;
            if ((long)NaFila + quantidade > Maximo) return false; // 3h-11 etapa 2 (N7): o "N na fila" (a fila inteira) tambem para em 99999
            var p = De(k.Slug);
            if (p == null) { itens.Add(new PedidoFila(k, quantidade, 0)); return true; }
            if (p.Total + quantidade > Maximo) return false;
            p.Total += quantidade;
            return true;
        }

        // Editar total e feitos. null = gravou; senao o aviso (e nao muda nada)
        public string Definir(string slug, string total, string feitos)
        {
            var p = De(slug);
            if (p == null) return "Esse killer não está na fila.";
            if (!Numero(total, out int t) || t < 1 || t > Maximo) return "Total: use um número inteiro de 1 a 99999.";
            if (!Numero(feitos, out int f) || f > Maximo) return "Feitos: use um número inteiro de 0 a 99999.";
            if (f > t) return "Feitos não pode passar do total.";
            if ((long)NaFila - p.Faltam + (t - f) > Maximo) return "A fila inteira passaria de 99999."; // 3h-11 etapa 2 (N7)
            p.Total = t; p.Feitos = f;
            return null;
        }

        // +1 em feitos (nunca passa do total). Killer fora da fila ou ja concluido: nao muda nada e devolve false
        public bool Mais(string slug)
        {
            var p = De(slug);
            if (p == null || p.Feitos >= p.Total) return false;
            p.Feitos++;
            return true;
        }

        // -1 em feitos (desfaz o +1; nunca abaixo de 0)
        public bool Menos(string slug)
        {
            var p = De(slug);
            if (p == null || p.Feitos <= 0) return false;
            p.Feitos--;
            return true;
        }

        public bool Remover(string slug) => itens.RemoveAll(p => p.Slug == slug) > 0;

        public int LimparConcluidos() => itens.RemoveAll(p => p.Concluido);

        public void Limpar() => itens.Clear();

        public static bool Numero(string texto, out int n) =>
            int.TryParse((texto ?? string.Empty).Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out n);

        // Texto estragado nunca derruba: entrada sem '=' ou '/', numero invalido, total < 1, killer desconhecido ou repetido
        // e ignorada; feitos fora de 0..total vai pro limite.
        public static FilaPedidos Ler(string texto)
        {
            var f = new FilaPedidos();
            foreach (var parte in (texto ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                try
                {
                    var p = parte.Split('=');
                    if (p.Length != 2) continue;
                    var n = p[1].Split('/');
                    if (n.Length != 2 || !Numero(n[0], out int feitos) || !Numero(n[1], out int total)) continue;
                    var k = Survivors.PersonagemPorSlug(p[0].Trim());
                    if (k == null || total < 1 || total > Maximo || f.De(k.Slug) != null) continue;
                    f.itens.Add(new PedidoFila(k, total, Math.Min(feitos, total)));
                }
                catch (Exception) { /* entrada estragada: ignora e segue */ }
            }
            return f;
        }

        public string Escrever() => string.Join(";", itens.Select(p => $"{p.Slug}={p.Feitos}/{p.Total}"));
    }
}
