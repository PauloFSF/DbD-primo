using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Linq;
using System.Runtime.InteropServices;

namespace DBDOverlay.Core.WindowControllers.MapOverlay
{
    // Medidas da grade numpad, em pixel de TELA. Fonte: design\scripts\paleta.py (GRADE) e design\LEIAME.md seção 2.
    public static class MedidasGrade
    {
        public const double LinhaPx = 2, LinhaAlfa = 0.75;
        public const double HaloPx = 1, HaloAlfa = 0.65;
        public const double ChipAlfa = 0.85, ChipRaioFrac = 0.25;
        public const double NumeroFracCelula = 0.18, NumeroMinPx = 11, NumeroMaxPx = 28;
        public const double FolgaPx = 4;
        public static readonly int[][] Ordem = { new[] { 7, 8, 9 }, new[] { 4, 5, 6 }, new[] { 1, 2, 3 } };

        // Desvio do número impresso: o quadradinho não pode cobrir pixel branco do mapa (números e letras do desenho),
        // nem as caixas pretas (M, S, C|H, WT, P, UFO), nem sair da forma do mapa.
        // Margem em volta do quadradinho, na tela, que também tem que estar livre.
        public const double MargemDesvioPx = 2;
        public const double BrancoMaxFrac = 0.002;   // branco + preto juntos
        public const double DentroMinFrac = 0.95;
    }

    // Uma das 9 regiões da grade, em pixel da imagem. Celula = o pedaço entre os cortes; Forma = a parte de mapa dele
    // (retângulo justo), onde o número procura lugar a partir do canto de cima-esquerda.
    public sealed class RegiaoMapa
    {
        public int Linha, Coluna;
        public RectangleF Celula, Forma;
        public double FracArea;            // área de mapa da região / área de mapa inteira (alvo 1/9)
    }

    // Leitura de uma imagem de mapa do original (área lavanda + desenho por dentro), feita uma vez por mapa.
    // Trabalha numa malha de 1 a cada 2 pixels da imagem (2000x2200 vira 1000x1100).
    public sealed class AnaliseMapa
    {
        public const int Passo = 2;
        public int Largura { get; private set; }   // imagem, em pixel
        public int Altura { get; private set; }
        public RectangleF Caixa { get; private set; } // retângulo da área lavanda, em pixel da imagem
        public double Milissegundos { get; private set; }
        // Grade que acompanha a forma: cortes verticais nos tercis da área do mapa ao longo de x; em cada coluna,
        // cortes horizontais nos tercis da área daquela coluna. Pixel da imagem.
        public double[] CortesX { get; private set; }        // 2 valores
        public double[][] CortesY { get; private set; }      // 3 colunas x 2 valores
        public List<RegiaoMapa> Regioes { get; private set; } // 9, linha 0 = em cima

        private int mw, mh;                 // malha
        private int bx0, by0, bx1, by1;     // caixa na malha (inclusiva)
        private bool[] forma;               // dentro do mapa (lavanda + desenho cercado por ela)
        private int[] somaForma, somaBranco, somaPreto; // somas acumuladas (imagem integral), (mw+1)*(mh+1)

        private static readonly object trava = new object();
        private static readonly Dictionary<string, AnaliseMapa> cache = new Dictionary<string, AnaliseMapa>();
        private static readonly Queue<string> ordemCache = new Queue<string>();
        private const int TamanhoCache = 4;

        public static AnaliseMapa ObterDoCache(string chave, Bitmap imagem)
        {
            lock (trava)
            {
                if (cache.TryGetValue(chave, out var pronta)) return pronta;
                var nova = Analisar(imagem);
                cache[chave] = nova;
                ordemCache.Enqueue(chave);
                while (ordemCache.Count > TamanhoCache) cache.Remove(ordemCache.Dequeue());
                return nova;
            }
        }

        // Devolve null quando a imagem não tem área lavanda que preste (cartão de espera, imagem estranha)
        public static AnaliseMapa Analisar(Bitmap imagem)
        {
            var relogio = System.Diagnostics.Stopwatch.StartNew();
            int w = imagem.Width, h = imagem.Height;
            var dados = imagem.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            byte[] px;
            int stride;
            try
            {
                stride = dados.Stride;
                px = new byte[Math.Abs(stride) * h];
                Marshal.Copy(dados.Scan0, px, 0, px.Length);
            }
            finally { imagem.UnlockBits(dados); }

            var a = new AnaliseMapa { Largura = w, Altura = h, mw = w / Passo, mh = h / Passo };
            int n = a.mw * a.mh;
            var lavanda = new bool[n];
            var fundo = new bool[n];
            var branco = new bool[n];
            var preto = new bool[n];
            int minX = int.MaxValue, minY = int.MaxValue, maxX = -1, maxY = -1, qtdLavanda = 0;

            for (int y = 0; y < a.mh; y++)
            {
                int linha = y * Passo * stride;
                for (int x = 0; x < a.mw; x++)
                {
                    int o = linha + x * Passo * 4;
                    int b = px[o], g = px[o + 1], r = px[o + 2], al = px[o + 3];
                    int i = y * a.mw + x;
                    // lavanda do original: (139,149,232), a mesma régua do design (soma das diferenças < 30)
                    if (al > 200 && Math.Abs(r - 139) + Math.Abs(g - 149) + Math.Abs(b - 232) < 30)
                    {
                        lavanda[i] = true; qtdLavanda++;
                        if (x < minX) minX = x; if (x > maxX) maxX = x;
                        if (y < minY) minY = y; if (y > maxY) maxY = y;
                    }
                    // fundo do cartão: roxo escuro (39,42,66) e as cruzes (83,87,129), ou transparente
                    else if (al < 128 || (b > r + 12 && Math.Max(r, Math.Max(g, b)) < 150 && b >= 45)) fundo[i] = true;
                    if (r >= 200 && g >= 200 && b >= 200) branco[i] = true;
                    // caixas pretas do desenho: (0,0,0); o fundo roxo (40,42,66) fica de fora pelo azul
                    if (al > 200 && Math.Max(r, Math.Max(g, b)) < 40) preto[i] = true;
                }
            }

            // Menos de 3% da imagem em lavanda: não é mapa (cartão de espera, por exemplo)
            if (qtdLavanda < n * 0.03) return null;

            a.bx0 = minX; a.by0 = minY; a.bx1 = maxX; a.by1 = maxY;
            a.Caixa = new RectangleF(minX * Passo, minY * Passo, (maxX - minX + 1) * Passo, (maxY - minY + 1) * Passo);

            // Fundo que encosta na borda da caixa e se espalha por fundo = fora do mapa (pega o recorte dos mapas em L).
            // O que sobra dentro da caixa é o mapa: lavanda, blocos pretos, números brancos e as bordas suavizadas entre eles.
            var fora = new bool[n];
            var fila = new Queue<int>();
            void Semear(int x, int y)
            {
                int i = y * a.mw + x;
                if (fundo[i] && !fora[i]) { fora[i] = true; fila.Enqueue(i); }
            }
            for (int x = minX; x <= maxX; x++) { Semear(x, minY); Semear(x, maxY); }
            for (int y = minY; y <= maxY; y++) { Semear(minX, y); Semear(maxX, y); }
            while (fila.Count > 0)
            {
                int i = fila.Dequeue();
                int x = i % a.mw, y = i / a.mw;
                if (x > minX) Semear(x - 1, y);
                if (x < maxX) Semear(x + 1, y);
                if (y > minY) Semear(x, y - 1);
                if (y < maxY) Semear(x, y + 1);
            }

            a.forma = new bool[n];
            for (int y = minY; y <= maxY; y++)
                for (int x = minX; x <= maxX; x++)
                {
                    int i = y * a.mw + x;
                    a.forma[i] = !fora[i];
                }

            a.somaForma = Integral(a.mw, a.mh, i => a.forma[i]);
            a.somaBranco = Integral(a.mw, a.mh, i => a.forma[i] && branco[i]);
            a.somaPreto = Integral(a.mw, a.mh, i => a.forma[i] && preto[i]);
            a.DividirEmRegioes();
            a.Milissegundos = relogio.Elapsed.TotalMilliseconds;
            return a;
        }

        private static int[] Integral(int w, int h, Func<int, bool> valor)
        {
            var s = new int[(w + 1) * (h + 1)];
            for (int y = 0; y < h; y++)
            {
                int acc = 0;
                for (int x = 0; x < w; x++)
                {
                    if (valor(y * w + x)) acc++;
                    s[(y + 1) * (w + 1) + x + 1] = s[y * (w + 1) + x + 1] + acc;
                }
            }
            return s;
        }

        private int Soma(int[] s, int x0, int y0, int x1, int y1) // malha, x1/y1 exclusivos
        {
            x0 = Math.Max(0, Math.Min(mw, x0)); x1 = Math.Max(0, Math.Min(mw, x1));
            y0 = Math.Max(0, Math.Min(mh, y0)); y1 = Math.Max(0, Math.Min(mh, y1));
            if (x1 <= x0 || y1 <= y0) return 0;
            int W = mw + 1;
            return s[y1 * W + x1] - s[y0 * W + x1] - s[y1 * W + x0] + s[y0 * W + x0];
        }

        // Os 2 cortes que dividem uma faixa em 3 partes com a mesma área de mapa. perfil[i] = área do mapa na fatia
        // ini + i (malha). Devolve a malha onde cada parte termina (exclusivo).
        private static int[] Tercis(int[] perfil, int ini)
        {
            long total = 0;
            foreach (var v in perfil) total += v;
            var cortes = new[] { ini + perfil.Length / 3, ini + perfil.Length * 2 / 3 };
            if (total <= 0) return cortes;
            long acc = 0;
            int k = 0;
            for (int i = 0; i < perfil.Length && k < 2; i++)
            {
                acc += perfil[i];
                while (k < 2 && acc * 3 >= total * (k + 1)) cortes[k++] = ini + i + 1;
            }
            if (cortes[1] <= cortes[0]) cortes[1] = cortes[0] + 1; // nunca uma parte vazia
            return cortes;
        }

        private void DividirEmRegioes()
        {
            var perfilX = new int[bx1 - bx0 + 1];
            for (int x = bx0; x <= bx1; x++) perfilX[x - bx0] = Soma(somaForma, x, by0, x + 1, by1 + 1);
            var cx = Tercis(perfilX, bx0);
            int[] colunas = { bx0, cx[0], cx[1], bx1 + 1 };
            double total = Math.Max(1, Soma(somaForma, bx0, by0, bx1 + 1, by1 + 1));

            CortesX = new double[] { cx[0] * Passo, cx[1] * Passo };
            CortesY = new double[3][];
            var regioes = new RegiaoMapa[9];
            for (int c = 0; c < 3; c++)
            {
                int xa = colunas[c], xb = colunas[c + 1];
                var perfilY = new int[by1 - by0 + 1];
                for (int y = by0; y <= by1; y++) perfilY[y - by0] = Soma(somaForma, xa, y, xb, y + 1);
                var cy = Tercis(perfilY, by0);
                CortesY[c] = new double[] { cy[0] * Passo, cy[1] * Passo };
                int[] linhas = { by0, cy[0], cy[1], by1 + 1 };
                for (int r = 0; r < 3; r++)
                {
                    int ya = linhas[r], yb = linhas[r + 1];
                    int fx0 = int.MaxValue, fy0 = int.MaxValue, fx1 = -1, fy1 = -1;
                    for (int y = ya; y < yb; y++)
                        for (int x = xa; x < xb; x++)
                            if (forma[y * mw + x])
                            {
                                if (x < fx0) fx0 = x; if (x > fx1) fx1 = x;
                                if (y < fy0) fy0 = y; if (y > fy1) fy1 = y;
                            }
                    var celula = new RectangleF(xa * Passo, ya * Passo, (xb - xa) * Passo, (yb - ya) * Passo);
                    regioes[r * 3 + c] = new RegiaoMapa
                    {
                        Linha = r, Coluna = c, Celula = celula,
                        Forma = fx1 < 0 ? celula : new RectangleF(fx0 * Passo, fy0 * Passo, (fx1 - fx0 + 1) * Passo, (fy1 - fy0 + 1) * Passo),
                        FracArea = Soma(somaForma, xa, ya, xb, yb) / total,
                    };
                }
            }
            Regioes = regioes.ToList();
        }

        // Frações do retângulo (em pixel da imagem) que caem dentro da forma do mapa, sobre branco e sobre preto do mapa
        public void Medir(double x0, double y0, double x1, double y1, out double fracDentro, out double fracBranco, out double fracPreto)
        {
            int mx0 = (int)Math.Floor(x0 / Passo), my0 = (int)Math.Floor(y0 / Passo);
            int mx1 = (int)Math.Ceiling(x1 / Passo), my1 = (int)Math.Ceiling(y1 / Passo);
            double area = Math.Max(1, (mx1 - mx0) * (my1 - my0)); // o que sai da imagem conta como fora
            fracDentro = Soma(somaForma, mx0, my0, mx1, my1) / area;
            fracBranco = Soma(somaBranco, mx0, my0, mx1, my1) / area;
            fracPreto = Soma(somaPreto, mx0, my0, mx1, my1) / area;
        }

        // Trechos de uma linha da grade que ficam dentro da forma, em pixel da imagem; de/ate (pixel da imagem)
        // limitam a linha horizontal à sua coluna. Buraco menor que 8 px da imagem é emendado (borda suavizada);
        // trecho menor que 12 px é descartado.
        public List<Tuple<double, double>> Trechos(bool vertical, double posicaoImg, double de = double.NaN, double ate = double.NaN)
        {
            var res = new List<Tuple<double, double>>();
            int fixo = (int)Math.Round(posicaoImg / Passo);
            int ini = vertical ? by0 : bx0, fim = vertical ? by1 : bx1;
            if (!double.IsNaN(de)) ini = Math.Max(ini, (int)Math.Round(de / Passo));
            if (!double.IsNaN(ate)) fim = Math.Min(fim, (int)Math.Round(ate / Passo) - 1);
            if (vertical ? (fixo < 0 || fixo >= mw) : (fixo < 0 || fixo >= mh)) return res;
            int comeco = -1, ultimo = -10;
            const int emenda = 4, minimo = 6;
            for (int t = ini; t <= fim; t++)
            {
                bool dentro = vertical ? forma[t * mw + fixo] : forma[fixo * mw + t];
                if (!dentro) continue;
                if (comeco < 0) comeco = t;
                else if (t - ultimo > emenda)
                {
                    if (ultimo - comeco + 1 >= minimo) res.Add(Tuple.Create((double)comeco * Passo, (double)(ultimo + 1) * Passo));
                    comeco = t;
                }
                ultimo = t;
            }
            if (comeco >= 0 && ultimo - comeco + 1 >= minimo) res.Add(Tuple.Create((double)comeco * Passo, (double)(ultimo + 1) * Passo));
            return res;
        }
    }

    public sealed class Plaquinha
    {
        public int Numero;
        public double X, Y, Lado;          // tela
        public double FracBranco, FracPreto, FracDentro;
        public bool Desviou;               // saiu do canto A da parte de mapa da região
        public bool Livre;                 // achou lugar sem branco, sem preto e dentro do mapa
        public RegiaoMapa Regiao;
    }

    public sealed class SegmentoGrade
    {
        public bool Vertical;
        public double Posicao, De, Ate;    // tela
    }

    // Onde vão as linhas e as plaquinhas para um tamanho de janela. Não desenha nada: o MapaComGrade desenha,
    // e o modo de teste grava estes números em JSON.
    public sealed class LayoutGrade
    {
        public double TamanhoFonte, Lado;
        public List<SegmentoGrade> Linhas = new List<SegmentoGrade>();
        public List<Plaquinha> Plaquinhas = new List<Plaquinha>();

        public static LayoutGrade Calcular(AnaliseMapa a, double largura, double altura)
        {
            var L = new LayoutGrade();
            if (a == null || largura < 1 || altura < 1) return L;
            double sx = largura / a.Largura, sy = altura / a.Altura;
            double y0 = a.Caixa.Top * sy, y1 = a.Caixa.Bottom * sy;
            double ch = (y1 - y0) / 3; // o tamanho do número segue a altura da caixa / 3 (igual em todas as regiões)

            // Linhas: os 2 cortes verticais de ponta a ponta; os horizontais só dentro da sua coluna. Sempre só dentro da forma.
            double[] colunas = { a.Caixa.Left, a.CortesX[0], a.CortesX[1], a.Caixa.Right };
            foreach (var xi in a.CortesX)
            {
                double x = Math.Round(xi * sx);
                foreach (var t in a.Trechos(true, xi))
                    L.Linhas.Add(new SegmentoGrade { Vertical = true, Posicao = x, De = t.Item1 * sy, Ate = t.Item2 * sy });
            }
            for (int c = 0; c < 3; c++)
                foreach (var yi in a.CortesY[c])
                {
                    double y = Math.Round(yi * sy);
                    foreach (var t in a.Trechos(false, yi, colunas[c], colunas[c + 1]))
                        L.Linhas.Add(new SegmentoGrade { Vertical = false, Posicao = y, De = t.Item1 * sx, Ate = t.Item2 * sx });
                }

            // Mesma conta da prévia do design: int(max(11, min(28, 18% da altura da célula))), lado = round(1,5 x tamanho)
            L.TamanhoFonte = (int)Math.Max(MedidasGrade.NumeroMinPx, Math.Min(MedidasGrade.NumeroMaxPx, ch * MedidasGrade.NumeroFracCelula));
            L.Lado = Math.Round(L.TamanhoFonte * 1.5);
            double lado = L.Lado;
            double fi = MedidasGrade.FolgaPx + MedidasGrade.LinhaPx / 2 + MedidasGrade.HaloPx;
            double m = MedidasGrade.MargemDesvioPx;

            for (int r = 0; r < 3; r++)
                for (int c = 0; c < 3; c++)
                {
                    // Procura dentro da parte de mapa da região (retângulo justo da forma), a partir do canto A dela
                    var reg = a.Regioes[r * 3 + c];
                    double xa = reg.Forma.Left * sx + fi, ya = reg.Forma.Top * sy + fi;
                    double xb = Math.Max(xa, reg.Forma.Right * sx - fi - lado);
                    double yb = Math.Max(ya, reg.Forma.Bottom * sy - fi - lado);

                    // Candidatos: a partir do canto A, do mais perto pro mais longe
                    double passo = Math.Max(2, lado / 6);
                    var xs = Passos(xa, xb, passo); var ys = Passos(ya, yb, passo);
                    var candidatos = (from yy in ys from xx in xs
                                      select new { x = xx, y = yy, d = (xx - xa) + (yy - ya), dy = yy - ya })
                                     .OrderBy(k => k.d).ThenBy(k => k.dy).ToList();

                    Plaquinha escolhida = null, melhor = null;
                    double melhorNota = double.MaxValue;
                    foreach (var k in candidatos)
                    {
                        a.Medir((k.x - m) / sx, (k.y - m) / sy, (k.x + lado + m) / sx, (k.y + lado + m) / sy, out var dentro, out var bra, out var pre);
                        var p = new Plaquinha { Numero = MedidasGrade.Ordem[r][c], X = k.x, Y = k.y, Lado = lado, FracBranco = bra, FracPreto = pre, FracDentro = dentro, Regiao = reg };
                        double ocupado = bra + pre;
                        if (ocupado <= MedidasGrade.BrancoMaxFrac && dentro >= MedidasGrade.DentroMinFrac) { p.Livre = true; escolhida = p; break; }
                        // sem lugar livre: o pior é cobrir número impresso, depois sair do mapa, depois a linha preta
                        double nota = bra * 8 + pre * 2 + (1 - dentro) * 4;
                        if (nota < melhorNota) { melhorNota = nota; melhor = p; }
                    }
                    var final = escolhida ?? melhor;
                    final.Desviou = Math.Abs(final.X - xa) > 0.01 || Math.Abs(final.Y - ya) > 0.01;
                    L.Plaquinhas.Add(final);
                }
            return L;
        }

        private static List<double> Passos(double a, double b, double passo)
        {
            var l = new List<double>();
            for (double v = a; v < b - 0.01; v += passo) l.Add(v);
            l.Add(b);
            return l;
        }
    }
}
