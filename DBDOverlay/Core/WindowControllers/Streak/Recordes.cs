using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace DBDOverlay.Core.WindowControllers.Streak
{
    // Recorde de cada killer (etapa 3h-3a), pro ranking "Maiores recordes" do estilo BR. Logica pura, sem tela.
    // Guardado na configuracao como "slug=numero;slug=numero". O recorde de um killer e o maior streak que o app
    // contou com ele escolhido (sobe no Venci e no ajuste manual; nunca desce sozinho;
    // 3h-8c: o Set e o Zerar recorde fixam o valor, e ai pode descer). Nada aqui fala com a rede.
    public sealed class ItemRanking
    {
        public string Slug { get; }
        public Killer Killer { get; }
        public int Recorde { get; }

        public ItemRanking(string slug, Killer killer, int recorde)
        {
            Slug = slug; Killer = killer; Recorde = recorde;
        }
    }

    public static class Recordes
    {
        private static readonly CultureInfo pt = new CultureInfo("pt-BR");

        // Entrada estragada (sem '=', numero invalido, negativo, slug vazio) e ignorada; slug repetido fica com o maior
        public static Dictionary<string, int> Ler(string texto)
        {
            var d = new Dictionary<string, int>();
            foreach (var parte in (texto ?? string.Empty).Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries))
            {
                var p = parte.Split('=');
                if (p.Length != 2) continue;
                var slug = p[0].Trim();
                if (slug.Length == 0 || !int.TryParse(p[1].Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out var n) || n <= 0) continue;
                d[slug] = d.TryGetValue(slug, out var velho) ? Math.Max(velho, n) : n;
            }
            return d;
        }

        public static string Escrever(Dictionary<string, int> d) =>
            string.Join(";", d.Where(kv => kv.Value > 0).OrderBy(kv => kv.Key, StringComparer.Ordinal)
                .Select(kv => kv.Key + "=" + kv.Value.ToString(CultureInfo.InvariantCulture)));

        // Sobe o recorde do killer se o streak atual passou dele. Sem killer escolhido, nada muda. Devolve se mudou.
        public static bool Registrar(Dictionary<string, int> d, string slug, int atual)
        {
            if (string.IsNullOrEmpty(slug) || atual <= 0) return false;
            if (d.TryGetValue(slug, out var r) && r >= atual) return false;
            d[slug] = atual;
            return true;
        }

        // 3h-8c (achado 6): o "Set" e o "Zerar recorde" FIXAM o recorde do killer (pode descer); 0 tira o killer do ranking.
        // Sem killer escolhido, nada muda. Devolve se mudou.
        public static bool Fixar(Dictionary<string, int> d, string slug, int valor)
        {
            if (string.IsNullOrEmpty(slug)) return false;
            if (valor <= 0) return d.Remove(slug);
            if (d.TryGetValue(slug, out var r) && r == valor) return false;
            d[slug] = valor;
            return true;
        }

        // WR digitado por killer (3h-4a), mesmo dicionario e mesmo formato: vazio ou 0 apaga; inteiro positivo grava;
        // texto que nao e numero (ou negativo, ou sem killer) nao muda nada e devolve false
        public static bool DefinirWR(Dictionary<string, int> d, string slug, string texto)
        {
            if (string.IsNullOrEmpty(slug)) return false;
            var t = (texto ?? string.Empty).Trim();
            if (t.Length == 0) { d.Remove(slug); return true; }
            if (!int.TryParse(t, NumberStyles.None, CultureInfo.InvariantCulture, out var n)) return false;
            if (n == 0) d.Remove(slug); else d[slug] = n;
            return true;
        }

        // Os n maiores: recorde maior primeiro; EMPATE em ordem alfabetica do nome em portugues (depois o slug), pra
        // ordem nao pular entre uma pintura e outra. Slug que nao esta na lista de killers fica de fora (nao tem nome).
        public static List<ItemRanking> Top(Dictionary<string, int> d, int n = 5) =>
            d.Where(kv => kv.Value > 0)
             .Select(kv => new ItemRanking(kv.Key, Killers.PorSlug(kv.Key), kv.Value))
             .Where(i => i.Killer != null)
             .OrderByDescending(i => i.Recorde)
             .ThenBy(i => i.Killer.NomePt, StringComparer.Create(pt, true))
             .ThenBy(i => i.Slug, StringComparer.Ordinal)
             .Take(n)
             .ToList();
    }
}
