using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.UI.Styles;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace DBDOverlay.UI.Windows.Overlays
{
    // Pecas do estilo BR (etapa 3h-3a): cartao do killer "Classico" e "Lateral" e o ranking "Maiores recordes".
    // Desenho NOSSO pela especificacao do design (design\estilos_3h\ARTE_3h.md, secao 5, B a e B c), montado em codigo.
    // Fontes OFL embutidas (Barlow Condensed); icones de biblioteca livre lidos dos SVG da pasta Icones (licencas em Licencas\).
    public static class PecasBR
    {
        public static readonly FontFamily Barlow = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Barlow Condensed");

        // O que cada cartao mostrou no retrato: retrato | faltando | sem_killer | erro | oculto (o teste le)
        public static string EstadoDe(Killer k, string arquivo, BitmapSource img) =>
            img != null ? "retrato" : k == null ? "sem_killer" : arquivo == null ? "faltando" : "erro";

        // "A Enfermeira" -> "ENFERMEIRA" (o cartao mostra o nome curto, como a previa aprovada)
        public static string NomeCurto(Killer k)
        {
            if (k == null) return "SEM KILLER";
            var n = k.NomeSemArtigo; // 3h-3b: PT ou EN pela configuracao
            return n.ToUpperInvariant();
        }

        public static TextBlock Texto(string t, double tam, FontWeight peso, Color cor)
        {
            return new TextBlock
            {
                Text = t, FontFamily = Barlow, FontSize = tam, FontWeight = peso, Foreground = PaletaBR.Pincel(cor),
                VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center,
            };
        }

        // Texto com espaco entre letras (o WPF nao tem letter-spacing): uma letra por TextBlock. Tag = texto inteiro (o teste le)
        public static StackPanel Espacado(string t, double tam, FontWeight peso, Color cor, double em)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Tag = t, VerticalAlignment = VerticalAlignment.Center };
            var els = PartesCartao.Elementos(t); // 3h-11 etapa 2 (N1): uma LETRA por TextBlock (o par de surrogates fica junto)
            for (int i = 0; i < els.Count; i++)
            {
                var tb = Texto(els[i], tam, peso, cor);
                if (i < els.Count - 1) tb.Margin = new Thickness(0, 0, tam * em, 0);
                sp.Children.Add(tb);
            }
            return sp;
        }

        public static DropShadowEffect Brilho(Color cor, double raio, double opacidade) =>
            new DropShadowEffect { Color = cor, BlurRadius = raio, ShadowDepth = 0, Opacity = opacidade };

        // 3h-8b: Effect (sombra ou brilho) no PROPRIO texto faz o WPF desenhar a letra num bitmap intermediario, que sai borrado
        // na tela e no PNG do OBS (medido no script de teste). O efeito vai numa COPIA igual, atras (o pai poe
        // a copia antes do texto); a letra de cima fica sem Effect. Mesma posicao (margem, alinhamento, Canvas) e fonte.
        // A copia desenha SO a sombra: a letra dela tem a cor da sombra, a opacidade da sombra, o deslocamento da sombra e o
        // desfoque dela (BlurEffect com o mesmo raio da o mesmo perfil, medido no script de teste). O
        // DropShadowEffect pinta a sombra com a cor em valor LINEAR (ScRGB) gravado como se fosse sRGB (o azul #7A9CC6 sai
        // 21,36,62 e nao 54,69,87: script de teste); a copia usa a mesma cor, pra sombra ficar igual a de antes.
        // Uma copia com a letra na cor do texto somava uma segunda letra (borrada) por baixo da de cima e clareava o texto.
        public static TextBlock SombraAtras(TextBlock t, Effect efeito)
        {
            var c = new CopiaSombra
            {
                Text = t.Text, FontFamily = t.FontFamily, FontSize = t.FontSize, FontWeight = t.FontWeight, FontStyle = t.FontStyle, FontStretch = t.FontStretch,
                Foreground = t.Foreground, Margin = t.Margin, HorizontalAlignment = t.HorizontalAlignment, VerticalAlignment = t.VerticalAlignment,
                TextAlignment = t.TextAlignment, TextTrimming = t.TextTrimming, TextWrapping = t.TextWrapping, MaxWidth = t.MaxWidth, Width = t.Width,
                Visibility = t.Visibility, IsHitTestVisible = false, Effect = efeito, Tag = "sombra",
            };
            if (efeito is DropShadowEffect s)
            {
                double ang = s.Direction * Math.PI / 180;
                c.Foreground = new SolidColorBrush(Color.FromArgb(s.Color.A, Linear(s.Color.ScR), Linear(s.Color.ScG), Linear(s.Color.ScB))); c.Opacity = s.Opacity;
                c.Desl = new Vector(s.ShadowDepth * Math.Cos(ang), -s.ShadowDepth * Math.Sin(ang));
                c.RenderTransform = new TranslateTransform(c.Desl.X, c.Desl.Y);
                c.Effect = new BlurEffect { Radius = s.BlurRadius, KernelType = KernelType.Gaussian, RenderingBias = s.RenderingBias };
            }
            Canvas.SetLeft(c, Canvas.GetLeft(t)); Canvas.SetTop(c, Canvas.GetTop(t));
            t.Effect = null;
            return c;
        }

        private static byte Linear(float v) => (byte)Math.Round(255 * Math.Max(0, Math.Min(1, v)));

        // 3h-8b parte 3: no RenderTargetBitmap (PNG do OBS, desenho por software) o DropShadowEffect anda a sombra em pixel
        // INTEIRO, com piso, em cada eixo (deslocamento x escala: 0,775 px vira 0, 1,5 vira 1; script de teste);
        // na TELA (GPU) anda o deslocamento exato (sonda_desloc4_tela_3h8b.ps1). A copia faz igual: o ExportadorObs.Desenhar
        // chama com a escala do PNG (piso) antes de desenhar e com 0 depois (volta pro exato da tela).
        private sealed class CopiaSombra : TextBlock { public Vector Desl; public double Encaixe; }

        // 3h-11: anda a copia junto do texto que foi encaixado no pixel (soma ao deslocamento da sombra, nos dois modos do Piso)
        public static void AndarSombra(TextBlock sombra, double dx)
        {
            if (!(sombra is CopiaSombra c)) return;
            if (c.RenderTransform is TranslateTransform t && !t.IsFrozen) t.X += dx - c.Encaixe;
            c.Encaixe = dx;
        }

        static PecasBR() { DBDOverlay.Core.Obs.ExportadorObs.AjustarEscala = PisoSombras; }

        // k = pixels por DIP do PNG (piso); k <= 0 = tela (deslocamento exato)
        public static void PisoSombras(Visual raiz, double k)
        {
            for (int i = 0, n = raiz == null ? 0 : VisualTreeHelper.GetChildrenCount(raiz); i < n; i++)
            {
                if (!(VisualTreeHelper.GetChild(raiz, i) is Visual f)) continue;
                if (f is CopiaSombra c) Piso(c, raiz, k);
                PisoSombras(f, k);
            }
        }

        private static void Piso(CopiaSombra c, Visual raiz, double k)
        {
            if (!(c.RenderTransform is TranslateTransform t) || t.IsFrozen) return;
            if (k <= 0) { t.X = c.Desl.X + c.Encaixe; t.Y = c.Desl.Y; return; }
            if (VisualTreeHelper.GetParent(raiz) is Visual pai) raiz = pai; // o RenderTargetBitmap leva a transformacao da raiz junto
            if (!c.IsDescendantOf(raiz) || !(c.TransformToAncestor(raiz) is Transform tr)) return;
            var m = tr.Value;
            double ex = Math.Sqrt(m.M11 * m.M11 + m.M12 * m.M12) * k, ey = Math.Sqrt(m.M21 * m.M21 + m.M22 * m.M22) * k;
            if (ex <= 0 || ey <= 0) return;
            double x = Math.Floor(c.Desl.X * ex + 1e-6) / ex, y = Math.Floor(c.Desl.Y * ey + 1e-6) / ey; // 1e-6: raiz de 2 x cos 45 = 0,9999...
            t.X = x + c.Encaixe; t.Y = y;
        }

        // Numero com brilho em 3 camadas (branco 6 + cor 16 + cor a 70% 30), como a especificacao
        // 3h-7b: miolo (null = Contagem) e a forca das camadas de cor, pra casar o brilho medido na referencia
        public static Grid NumeroComBrilho(string t, double tam, FontWeight peso, Color cor, out TextBlock frente, double branco = 6, double perto = 16, double longe = 30,
                                           Color? miolo = null, double opPerto = 1, double opLonge = 0.7)
        {
            var g = new Grid();
            var m = miolo ?? PaletaBR.Contagem;
            var a = Texto(t, tam, peso, m); a.Effect = Brilho(cor, longe, opLonge);
            var b = Texto(t, tam, peso, m); b.Effect = Brilho(cor, perto, opPerto);
            frente = Texto(t, tam, peso, m); frente.Effect = Brilho(Colors.White, branco, 1);
            g.Children.Add(a); g.Children.Add(b); g.Children.Add(frente);
            return g;
        }

        // ---------- icones (SVG da pasta Icones, embutidos no exe; licencas em Licencas\) ----------
        private static readonly Dictionary<string, Geometry> icones = new Dictionary<string, Geometry>();

        public static Geometry Icone(string arquivo)
        {
            if (icones.TryGetValue(arquivo, out var g)) return g;
            try
            {
                var info = Application.GetResourceStream(new Uri("pack://application:,,,/Icones/" + arquivo));
                string svg;
                using (var r = new StreamReader(info.Stream)) svg = r.ReadToEnd();
                var d = Regex.Match(svg, "<path[^>]*\\sd=\"([^\"]+)\"").Groups[1].Value;
                g = Geometry.Parse(d);
                g.Freeze();
            }
            catch (Exception) { g = null; }
            icones[arquivo] = g;
            return g;
        }

        // 3h-7b: raio da SEQUENCIA no Lateral, desenho NOSSO (poligono feito a mao numa grade 24x24, sem arquivo de fora)
        public const string Raio = "raio";
        // caixa do raio = 29x33 px de 1080p, medida do design na referencia (ARTE_3h.md, Folha de diferencas 3h-7, "Lateral, icone da Sequencia")
        static readonly double RaioLargura = 29.0 / 33.0;
        public static readonly Geometry RaioGeometria = Geometry.Parse("M14.5,1 L4,13.5 L10.6,13.5 L8.2,23 L20,9.2 L13.2,9.2 L16.4,1 Z");

        public static FrameworkElement IconePath(string arquivo, double tam, Color cor)
        {
            if (arquivo == Raio) return new Path { Data = RaioGeometria, Fill = PaletaBR.Pincel(cor), Stretch = Stretch.Uniform, Width = tam * RaioLargura, Height = tam, Tag = "icone:raio", VerticalAlignment = VerticalAlignment.Center };
            var g = Icone(arquivo);
            if (g == null) return new Border { Width = tam, Height = tam, Tag = "icone_faltando:" + arquivo };
            return new Path { Data = g, Fill = PaletaBR.Pincel(cor), Stretch = Stretch.Uniform, Width = tam, Height = tam, Tag = "icone:" + arquivo, VerticalAlignment = VerticalAlignment.Center };
        }

        public const string Trofeu = "material-emoji_events.svg", Chama = "fa-fire.svg";

        // ---------- retrato redondo ----------
        // diametro: tamanho do circulo; anel: espessura; img 150% da largura, topo -6% (especificacao B a)
        public static Grid Retrato(BitmapSource img, Killer k, double diametro, double anel, out Image imagem)
        {
            var g = new Grid { Width = diametro, Height = diametro };
            g.Children.Add(new Ellipse { Fill = new RadialGradientBrush(PaletaBR.RetratoCentro, PaletaBR.RetratoBorda) { Center = new Point(0.5, 0.35), GradientOrigin = new Point(0.5, 0.35), RadiusX = 0.75, RadiusY = 0.75 } });
            var dentro = new Canvas { Width = diametro, Height = diametro, ClipToBounds = true, Clip = new EllipseGeometry(new Point(diametro / 2, diametro / 2), diametro / 2 - anel, diametro / 2 - anel) };
            imagem = new Image { Source = img, Width = diametro * 1.5, Stretch = Stretch.Uniform, Visibility = img != null ? Visibility.Visible : Visibility.Collapsed };
            RenderOptions.SetBitmapScalingMode(imagem, BitmapScalingMode.HighQuality);
            Canvas.SetLeft(imagem, -diametro * 0.25); Canvas.SetTop(imagem, -diametro * 0.06);
            dentro.Children.Add(imagem);
            g.Children.Add(dentro);
            if (img == null)
            {
                // sem retrato: a inicial do killer (ou "?") no lugar, pra o cartao nao ficar oco
                var letra = k == null ? "?" : NomeCurto(k).Substring(0, 1);
                var t = Texto(letra, diametro * 0.42, FontWeights.ExtraBold, PaletaBR.Rotulo);
                t.Margin = new Thickness(0, 0, 0, diametro * 0.12);
                t.Tag = "inicial";
                g.Children.Add(t);
            }
            g.Children.Add(new Ellipse { Stroke = PaletaBR.Pincel(PaletaBR.Destaque), StrokeThickness = anel });
            return g;
        }

        // Caixa de canto chanfrado (cima-esquerda e baixo-direita a 45 graus), borda em degrade de luz
        public static Grid CaixaChanfrada(double w, double h, double ch, Color cor)
        {
            var g = new Grid { Width = w, Height = h };
            var borda = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            borda.GradientStops.Add(new GradientStop(Colors.White, 0));
            borda.GradientStops.Add(new GradientStop(cor, 0.28));
            borda.GradientStops.Add(new GradientStop(PaletaBR.ComAlfa(cor, 0.25), 0.6));
            borda.GradientStops.Add(new GradientStop(cor, 1));
            g.Children.Add(new Path { Data = Chanfro(0, w, h, ch), Fill = borda });
            var miolo = new LinearGradientBrush(PaletaBR.MioloCima, PaletaBR.MioloBaixo, new Point(0.33, 0), new Point(0.67, 1));
            g.Children.Add(new Path { Data = Chanfro(2, w, h, ch - 1), Fill = miolo });
            var luz = new RadialGradientBrush(PaletaBR.ComAlfa(cor, 0.30), Colors.Transparent) { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.6, RadiusY = 0.7 };
            g.Children.Add(new Path { Data = Chanfro(2, w, h, ch - 1), Fill = luz });
            g.Effect = Brilho(PaletaBR.ComAlfa(cor, 1), 12, 0.4);
            return g;
        }

        private static Geometry Chanfro(double m, double w, double h, double c)
        {
            var f = new PathFigure { StartPoint = new Point(m + c, m), IsClosed = true };
            foreach (var p in new[] { new Point(w - m, m), new Point(w - m, h - m - c), new Point(w - m - c, h - m), new Point(m, h - m), new Point(m, m + c) })
                f.Segments.Add(new LineSegment(p, false));
            var g = new PathGeometry(new[] { f }); g.Freeze(); return g;
        }

        // Paralelogramo (barra inclinada do Lateral)
        public static Grid Barra(double w, double h, double inclina, Color cor)
        {
            var g = new Grid { Width = w, Height = h };
            Geometry Forma(double m)
            {
                var f = new PathFigure { StartPoint = new Point(inclina + m, m), IsClosed = true };
                foreach (var p in new[] { new Point(w - m, m), new Point(w - inclina - m, h - m), new Point(m, h - m) }) f.Segments.Add(new LineSegment(p, false));
                var pg = new PathGeometry(new[] { f }); pg.Freeze(); return pg;
            }
            var borda = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 1) };
            borda.GradientStops.Add(new GradientStop(Colors.White, 0));
            borda.GradientStops.Add(new GradientStop(cor, 0.2));
            borda.GradientStops.Add(new GradientStop(PaletaBR.ComAlfa(cor, 0.35), 0.6));
            borda.GradientStops.Add(new GradientStop(cor, 1));
            g.Children.Add(new Path { Data = Forma(0), Fill = borda });
            g.Children.Add(new Path { Data = Forma(2), Fill = new LinearGradientBrush(PaletaBR.MioloCima, PaletaBR.MioloBaixo, new Point(0.33, 0), new Point(0.67, 1)) });
            g.Children.Add(new Path { Data = Forma(2), Fill = new RadialGradientBrush(PaletaBR.ComAlfa(cor, 0.28), Colors.Transparent) { Center = new Point(0.5, 0), GradientOrigin = new Point(0.5, 0), RadiusX = 0.6, RadiusY = 0.9 } });
            g.Effect = Brilho(cor, 10, 0.35);
            return g;
        }

        // Lugar dos 4 perks (o app ainda nao le perks: fica INVISIVEL ate a etapa da leitura de perks)
        public static StackPanel LugarPerks(double lado)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 12, 0, 0), Visibility = Visibility.Collapsed };
            for (int i = 0; i < 4; i++)
                sp.Children.Add(new Border { Width = lado, Height = lado, CornerRadius = new CornerRadius(9), Margin = new Thickness(i == 0 ? 0 : 8, 0, 0, 0),
                    BorderThickness = new Thickness(1.5), BorderBrush = PaletaBR.Pincel(PaletaBR.ComAlfa(PaletaBR.Destaque, 0.5)), Background = PaletaBR.Pincel(PaletaBR.Perk) });
            return sp;
        }
    }

    // Base dos dois cartoes: o que o overlay e o teste leem
    // 3h-9b (itens 3, 7 e 8): tamanho do texto e da foto do cartao, separados do tamanho do cartao, e a cor do P. BEST.
    // 100% = nada muda (o cartao nem ganha transformacao). Texto e foto crescem por LayoutTransform na PARTE (nao no cartao
    // todo), entao o painel em volta abre espaco: nada fica cortado nem por cima.
    public static class PartesCartao
    {
        public const int Min = 50, Max = 200, Padrao = 100;
        public static int Limitar(int p) => Math.Max(Min, Math.Min(Max, p));
        public static double Texto => Limitar(DBDOverlay.Properties.Settings.Default.StreakTextoTamanho) / 100.0;
        public static double Foto => Limitar(DBDOverlay.Properties.Settings.Default.StreakFotoTamanho) / 100.0;

        // 3h-11 etapa 2 (item 3): o texto da caixa do BEST (Compacto) e o tamanho dele, separados do resto do cartao.
        // Vazio = "BEST"; caractere de controle sai; no maximo MaxTextoBest LETRAS (elementos de texto: um emoji de 2 unidades
        // UTF-16 conta 1). 3h-11 etapa 2 (N1): a letra que nenhuma fonte desenha (nem a do cartao, nem a reserva de emoji e
        // simbolo do Windows) sai do texto, e o surrogate solto tambem: na tela nunca aparece o quadrado vazio
        public const int MaxTextoBest = 12;
        public static string TextoBest(string texto)
        {
            var t = Regex.Replace(texto ?? "", @"\p{Cc}", "").Trim();
            var sb = new System.Text.StringBuilder();
            foreach (var el in Elementos(t)) if (Desenhavel(el)) sb.Append(el);
            var els = Elementos(sb.ToString().Trim());
            t = string.Concat(els.Take(MaxTextoBest)).TrimEnd();
            return t.Length == 0 ? CartaoCompacto.RotuloPB : t;
        }

        // As letras do texto (elemento de texto do .NET: par de surrogates e acento combinado ficam juntos)
        public static List<string> Elementos(string t)
        {
            var r = new List<string>();
            var e = System.Globalization.StringInfo.GetTextElementEnumerator(t ?? "");
            while (e.MoveNext()) r.Add((string)e.Current);
            return r;
        }

        // Reserva pra letra que a fonte do cartao nao tem (emoji, simbolo): fontes do proprio Windows, so na letra que precisa
        public const string FontesReserva = "Segoe UI Emoji, Segoe UI Symbol";
        private static readonly Dictionary<string, IDictionary<int, ushort>> mapas = new Dictionary<string, IDictionary<int, ushort>>();
        private static IDictionary<int, ushort> Mapa(FontFamily f, FontWeight peso)
        {
            var chave = f.Source + "|" + peso;
            if (mapas.TryGetValue(chave, out var m)) return m;
            m = null;
            try
            {
                if (new Typeface(f, FontStyles.Normal, peso, FontStretches.Normal).TryGetGlyphTypeface(out var gt)
                    && (f.BaseUri != null || gt.Win32FamilyNames.Values.Any(n => string.Equals(n, f.Source, StringComparison.OrdinalIgnoreCase))))
                    m = gt.CharacterToGlyphMap;
            }
            catch (Exception) { m = null; }
            mapas[chave] = m;
            return m;
        }
        private static readonly FontFamily[] reserva = { new FontFamily("Segoe UI Emoji"), new FontFamily("Segoe UI Symbol") };
        private static bool Ignoravel(int cp) => cp == 0x200C || cp == 0x200D || cp == 0xFE0E || cp == 0xFE0F;
        private static IEnumerable<int> Pontos(string el)
        {
            for (int i = 0; i < el.Length; i++)
            {
                if (char.IsHighSurrogate(el[i]) && i + 1 < el.Length && char.IsLowSurrogate(el[i + 1])) { yield return char.ConvertToUtf32(el[i], el[i + 1]); i++; }
                else if (char.IsSurrogate(el[i])) yield return -1; // solto: nenhuma fonte desenha
                else yield return el[i];
            }
        }
        private static bool Tem(IDictionary<int, ushort> m, int cp) => m != null && m.ContainsKey(cp);
        private static bool NaReserva(int cp) => reserva.Any(r => Tem(Mapa(r, FontWeights.Normal), cp));
        // A letra sai desenhada nos dois estilos do Compacto (Oswald no BR, Poppins no Fiel), direto ou pela reserva
        public static bool Desenhavel(string el)
        {
            foreach (var cp in Pontos(el))
            {
                if (cp < 0) return false;
                if (Ignoravel(cp) || char.IsWhiteSpace((char)Math.Min(cp, 0xFFFF)) && cp <= 0xFFFF) continue;
                if (NaReserva(cp)) continue;
                if (!Tem(Mapa(CartaoCompacto.Oswald, FontWeights.Bold), cp) || !Tem(Mapa(CartaoCompacto.Poppins, FontWeights.SemiBold), cp)) return false;
            }
            return true;
        }
        // A fonte do texto: a do cartao; se alguma letra nao esta nela, a mesma com a reserva atras (o resto sai igual)
        private static readonly Dictionary<string, FontFamily> comReserva = new Dictionary<string, FontFamily>();
        public static FontFamily Fonte(string texto, FontFamily f, FontWeight peso)
        {
            var m = Mapa(f, peso);
            if (m == null || Elementos(texto).SelectMany(Pontos).All(cp => cp < 0 || Ignoravel(cp) || m.ContainsKey(cp))) return f;
            if (!comReserva.TryGetValue(f.Source, out var r)) comReserva[f.Source] = r = new FontFamily(f.BaseUri, f.Source + ", " + FontesReserva);
            return r;
        }
        public static double TamanhoBest => Limitar(DBDOverlay.Properties.Settings.Default.StreakBestTamanho) / 100.0;

        // 8 cores prontas pro P. BEST (nomes provisorios, a revisar)
        public static readonly string[] Nomes = { "Amarelo", "Vermelho", "Laranja", "Verde", "Ciano", "Azul", "Roxo", "Rosa" };
        public static readonly string[] Cores = { "#EABD54", "#B3121F", "#E8731A", "#2E9E4F", "#1BA6B8", "#2F6FE0", "#7E4BD0", "#D9437F" };

        // "#RRGGBB" (o # e opcional, espacos fora); qualquer outra coisa: null (= a cor padrao do layout)
        public static Color? LerCor(string texto)
        {
            var t = (texto ?? "").Trim().TrimStart('#');
            if (t.Length != 6 || !Regex.IsMatch(t, "^[0-9A-Fa-f]{6}$")) return null;
            return Color.FromRgb(Convert.ToByte(t.Substring(0, 2), 16), Convert.ToByte(t.Substring(2, 2), 16), Convert.ToByte(t.Substring(4, 2), 16));
        }

        public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

        // WCAG 2.x: luminancia relativa e contraste (1 a 21)
        public static double Luminancia(Color c)
        {
            double L(byte v) { var s = v / 255.0; return s <= 0.03928 ? s / 12.92 : Math.Pow((s + 0.055) / 1.055, 2.4); }
            return 0.2126 * L(c.R) + 0.7152 * L(c.G) + 0.0722 * L(c.B);
        }

        public static double Contraste(Color a, Color b)
        {
            double la = Luminancia(a), lb = Luminancia(b);
            return (Math.Max(la, lb) + 0.05) / (Math.Min(la, lb) + 0.05);
        }

        public const double ContrasteMin = 4.5;

        // A letra do selo sobre 'fundo': a clara ou a escura do layout, a de MAIS contraste; se nem ela chega a 4,5, branco ou
        // preto puro (o par que mais contrasta com qualquer cor)
        public static Color Letra(Color fundo, Color clara, Color escura)
        {
            var melhor = Contraste(fundo, clara) >= Contraste(fundo, escura) ? clara : escura;
            if (Contraste(fundo, melhor) >= ContrasteMin) return melhor;
            return Contraste(fundo, Colors.White) >= Contraste(fundo, Colors.Black) ? Colors.White : Colors.Black;
        }

        public static void Escalar(FrameworkElement e, double k) { if (k != 1) e.LayoutTransform = new ScaleTransform(k, k); }
    }

    public abstract class CartaoBRBase : Grid
    {
        public string EstadoRetrato { get; protected set; } = "oculto";
        public FrameworkElement RetratoParte { get; protected set; }
        public FrameworkElement PlacarParte { get; protected set; }
        public StackPanel Perks { get; protected set; }
        public TextBlock NomeTexto { get; protected set; }
        public TextBlock SequenciaNumero { get; protected set; }
        public TextBlock RecordeNumero { get; protected set; }
        public Image RetratoImagem { get; protected set; }
        public abstract string Layout { get; }

        // nada ligado: mostra o placar, pra o overlay nao sumir calado (mesma regra do Primo)
        protected static void Normalizar(ref bool contador, ref bool retrato) { if (!contador && !retrato) contador = true; }
    }

    // Layout "Classico" (previa B_a): retrato redondo de 120 com anel, arco, faisca e halo, nome dentro do circulo;
    // a direita, 30 px, as caixas SEQUENCIA e RECORDE (180x116, chanfro 15), 15 px entre elas
    public sealed class CartaoBRClassico : CartaoBRBase
    {
        public override string Layout => EstiloOverlay.Classico;
        public const double FatorPeca = 1.5603; // 3h-7b: px do desenho -> px de 1080p (caixa 116 -> 181 da referencia)

        public CartaoBRClassico(int atual, int recorde, Killer k, string arquivo, BitmapSource img, bool contador, bool retrato, double texto = 1, double foto = 1)
        {
            Normalizar(ref contador, ref retrato);
            var linha = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20) };
            Children.Add(linha);

            // retrato (156x156: 120 do circulo + 18 de cada lado pro halo e o arco)
            var col = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            var mold = new Grid { Width = 156, Height = 156, Margin = new Thickness(-18, -18, -18, -18) };
            var halo = new RadialGradientBrush { GradientOrigin = new Point(0.5, 0.5) };
            halo.GradientStops.Add(new GradientStop(PaletaBR.ComAlfa(PaletaBR.Destaque, 0.38), 0.70));
            halo.GradientStops.Add(new GradientStop(Colors.Transparent, 1));
            mold.Children.Add(new Ellipse { Width = 152, Height = 152, Fill = halo, Effect = new BlurEffect { Radius = 4 } });
            mold.Children.Add(Arco(78, 67.5, 3, 164, 294));
            var ret = PecasBR.Retrato(img, k, 120, 3, out var imagem);
            RetratoImagem = imagem;
            mold.Children.Add(ret);
            // nome dentro do circulo, embaixo, sobre degrade preto
            var nomeFundo = new Border
            {
                Width = 114, Height = 46, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 21),
                Background = new LinearGradientBrush(Colors.Transparent, Color.FromArgb(204, 0, 0, 0), 90),
            };
            nomeFundo.Clip = new CombinedGeometry(GeometryCombineMode.Intersect, new RectangleGeometry(new Rect(0, 0, 114, 46)), new EllipseGeometry(new Point(57, -11), 57, 57));
            mold.Children.Add(nomeFundo);
            NomeTexto = PecasBR.Texto(PecasBR.NomeCurto(k), 16.5, FontWeights.Bold, Colors.White);
            NomeTexto.VerticalAlignment = VerticalAlignment.Bottom; NomeTexto.Margin = new Thickness(0, 0, 0, 29);
            NomeTexto.MaxWidth = 104; NomeTexto.TextTrimming = TextTrimming.CharacterEllipsis;
            {
                // 3h-9b: o nome mora dentro do circulo (que cresce com a foto) mas segue o tamanho do TEXTO; nunca passa da faixa de 104
                bool cem = texto == 1 && foto == 1;
                if (!cem) NomeTexto.FontSize = 16.5 * texto / foto;
                var livre = new TextBlock { Text = NomeTexto.Text, FontFamily = NomeTexto.FontFamily, FontSize = NomeTexto.FontSize, FontWeight = NomeTexto.FontWeight };
                livre.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); // sem o MaxWidth (com ele a medida nunca passa de 104)
                // 3h-9c: a 100% so encolhe o nome que hoje sai cortado (passa dos 104 do MaxWidth, onde a reticencia aparece);
                // o resto fica igual ao de antes, pixel por pixel
                if (livre.DesiredSize.Width > (cem ? 104 : 103)) NomeTexto.FontSize *= 103 / livre.DesiredSize.Width;
            }
            mold.Children.Add(PecasBR.SombraAtras(NomeTexto, PecasBR.Brilho(PaletaBR.Destaque, 10, 1))); // 3h-8b: brilho atras, letra nitida
            mold.Children.Add(NomeTexto);
            var faisca = new Ellipse { Width = 7, Height = 7, Fill = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(134, 36, 0, 0), Effect = PecasBR.Brilho(Colors.White, 12, 1) };
            mold.Children.Add(faisca);
            if (foto != 1)
            {
                // 3h-9b: a foto cresce com o halo e o arco; a margem negativa (o halo passa do circulo) e a borda acompanham
                PartesCartao.Escalar(mold, foto);
                mold.Margin = new Thickness(-18 * foto);
                linha.Margin = new Thickness(20 + 18 * Math.Max(0, foto - 1));
            }
            col.Children.Add(mold);
            Perks = PecasBR.LugarPerks(38);
            col.Children.Add(Perks);
            RetratoParte = col;
            col.Visibility = retrato ? Visibility.Visible : Visibility.Collapsed;
            linha.Children.Add(col);
            EstadoRetrato = retrato ? PecasBR.EstadoDe(k, arquivo, img) : "oculto";

            // placar
            var placar = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(retrato ? 30 : 0, 9, 0, 0), VerticalAlignment = VerticalAlignment.Top };
            placar.Children.Add(Caixa("SEQUÊNCIA", atual, PaletaBR.Destaque, false, out var sn));
            var rc = Caixa("RECORDE", recorde, PaletaBR.Contagem, true, out var rn);
            rc.Margin = new Thickness(16, 0, 0, 0);
            placar.Children.Add(rc);
            SequenciaNumero = sn; RecordeNumero = rn;
            PlacarParte = placar;
            PartesCartao.Escalar(placar, texto); // 3h-9b
            placar.Visibility = contador ? Visibility.Visible : Visibility.Collapsed;
            linha.Children.Add(placar);
        }

        private static Grid Caixa(string rotulo, int n, Color cor, bool trofeu, out TextBlock numero)
        {
            var g = new Grid();
            g.Children.Add(PecasBR.CaixaChanfrada(193, 116, 15, cor));
            var sp = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            var rot = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            if (trofeu) { var t = PecasBR.IconePath(PecasBR.Trofeu, 20, PaletaBR.Contagem); t.Margin = new Thickness(0, 0, 9, 0); rot.Children.Add(t); }
            else rot.Children.Add(Traco(cor, false));
            var txt = PecasBR.Espacado(rotulo, 18, FontWeights.Bold, PaletaBR.Rotulo, 0.12);
            txt.Effect = PecasBR.Brilho(Colors.Black, 4, 0.9);
            rot.Children.Add(txt);
            if (!trofeu) rot.Children.Add(Traco(cor, true));
            sp.Children.Add(rot);
            var num = PecasBR.NumeroComBrilho(n.ToString(), 69, FontWeights.Bold, cor, out numero, 8, 20, 40, Colors.White, 0.6, 0.55);
            sp.Children.Add(new Viewbox { Child = num, StretchDirection = StretchDirection.DownOnly, MaxWidth = 160, Height = 78, Margin = new Thickness(0, -2, 0, -8) });
            g.Children.Add(sp);
            return g;
        }

        private static Border Traco(Color cor, bool direita) =>
            new Border { Width = 15, Height = 3, CornerRadius = new CornerRadius(2), Margin = new Thickness(direita ? 9 : 0, 0, direita ? 0 : 9, 0),
                Background = direita ? new LinearGradientBrush(cor, Colors.Transparent, 0) : new LinearGradientBrush(Colors.Transparent, cor, 0) };

        // Arco de luz por fora do anel: de 'de' ate 'ate' graus (0 = topo, sentido horario), degrade transparente -> cor -> branco
        private static Path Arco(double centro, double raio, double esp, double de, double ate)
        {
            Point P(double graus) { var r = (graus - 90) * Math.PI / 180; return new Point(centro + raio * Math.Cos(r), centro + raio * Math.Sin(r)); }
            var f = new PathFigure { StartPoint = P(de) };
            f.Segments.Add(new ArcSegment(P(ate), new Size(raio, raio), 0, ate - de > 180, SweepDirection.Clockwise, true));
            var pincel = new LinearGradientBrush { StartPoint = new Point(0.7, 1), EndPoint = new Point(0.3, 0) };
            pincel.GradientStops.Add(new GradientStop(Colors.Transparent, 0));
            pincel.GradientStops.Add(new GradientStop(PaletaBR.Destaque, 0.6));
            pincel.GradientStops.Add(new GradientStop(Colors.White, 0.95));
            return new Path { Data = new PathGeometry(new[] { f }), Stroke = pincel, StrokeThickness = esp, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                Effect = PecasBR.Brilho(PaletaBR.Destaque, 8, 0.9) };
        }
    }

    // Layout "Lateral" (referencia B_streak_lateral): retrato pequeno com o nome ao lado; embaixo, duas barras inclinadas
    // com o numero a esquerda, o rotulo no meio e o icone a direita (chama na SEQUENCIA, trofeu no RECORDE)
    public sealed class CartaoBRLateral : CartaoBRBase
    {
        public override string Layout => EstiloOverlay.Lateral;
        public const double FatorPeca = 1.85; // 3h-7b: px do desenho -> px de 1080p (barra 54 -> 100 da referencia)

        public CartaoBRLateral(int atual, int recorde, Killer k, string arquivo, BitmapSource img, bool contador, bool retrato, double texto = 1, double foto = 1)
        {
            Normalizar(ref contador, ref retrato);
            var col = new StackPanel { Margin = new Thickness(16) };
            Children.Add(col);

            var cab = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(8, 0, 0, 12) };
            var ret = PecasBR.Retrato(img, k, 51, 2.5, out var imagem);
            // 3h-8b: o brilho vai num circulo igual ATRAS do retrato; com o Effect no proprio retrato a imagem era desenhada
            // num bitmap intermediario e saia borrada
            var comBrilho = new Grid { Width = ret.Width, Height = ret.Height };
            comBrilho.Children.Add(new Ellipse { Fill = ((Ellipse)ret.Children[0]).Fill, Effect = PecasBR.Brilho(PaletaBR.Destaque, 12, 0.6), IsHitTestVisible = false, Tag = "sombra" });
            comBrilho.Children.Add(ret);
            RetratoImagem = imagem;
            cab.Children.Add(comBrilho);
            NomeTexto = PecasBR.Texto(PecasBR.NomeCurto(k), 24, FontWeights.ExtraBold, PaletaBR.Osso);
            NomeTexto.Margin = new Thickness(12, 0, 0, 0); NomeTexto.MaxWidth = 220; NomeTexto.TextTrimming = TextTrimming.CharacterEllipsis;
            {
                // 3h-11 etapa 4 parte 3: com o nome seguindo o survivor, 3 nomes passavam dos 220 do MaxWidth e saiam com reticencia
                // ("AESTRI YAZAR & BAER..."). Como no Classico (3h-9c), so o nome que passa encolhe a letra pra caber; o resto fica igual
                var livre = new TextBlock { Text = NomeTexto.Text, FontFamily = NomeTexto.FontFamily, FontSize = NomeTexto.FontSize, FontWeight = NomeTexto.FontWeight };
                livre.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity)); // sem o MaxWidth
                if (livre.DesiredSize.Width > 220) NomeTexto.FontSize *= 219 / livre.DesiredSize.Width;
            }
            var nomeComSombra = new Grid(); // 3h-8b: sombra atras, letra nitida (no StackPanel a copia precisa de um Grid pra ficar por baixo)
            nomeComSombra.Children.Add(PecasBR.SombraAtras(NomeTexto, PecasBR.Brilho(Colors.Black, 6, 0.9)));
            nomeComSombra.Children.Add(NomeTexto);
            cab.Children.Add(nomeComSombra);
            PartesCartao.Escalar(comBrilho, foto); PartesCartao.Escalar(nomeComSombra, texto); // 3h-9b
            RetratoParte = cab;
            cab.Visibility = retrato ? Visibility.Visible : Visibility.Collapsed;
            col.Children.Add(cab);
            EstadoRetrato = retrato ? PecasBR.EstadoDe(k, arquivo, img) : "oculto";

            var placar = new StackPanel();
            placar.Children.Add(Linha("SEQUÊNCIA", atual, PaletaBR.Destaque, PecasBR.Raio, out var sn)); // 3h-7b: raio, como a referencia
            var r2 = Linha("RECORDE", recorde, PaletaBR.Contagem, PecasBR.Trofeu, out var rn);
            r2.Margin = new Thickness(0, 11, 0, 0);
            placar.Children.Add(r2);
            SequenciaNumero = sn; RecordeNumero = rn;
            PlacarParte = placar;
            PartesCartao.Escalar(placar, texto); // 3h-9b
            placar.Visibility = contador ? Visibility.Visible : Visibility.Collapsed;
            col.Children.Add(placar);

            Perks = PecasBR.LugarPerks(38);
            Perks.HorizontalAlignment = HorizontalAlignment.Left; Perks.Margin = new Thickness(18, 14, 0, 0);
            col.Children.Add(Perks);
        }

        private static Grid Linha(string rotulo, int n, Color cor, string icone, out TextBlock numero)
        {
            const double w = 280, h = 54;
            var g = new Grid { Width = w, Height = h };
            g.Children.Add(PecasBR.Barra(w, h, 16, cor));
            var dentro = new Grid { Margin = new Thickness(28, 0, 34, 0) };
            dentro.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(56) });
            dentro.ColumnDefinitions.Add(new ColumnDefinition());
            dentro.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var num = PecasBR.NumeroComBrilho(n.ToString(), 42, FontWeights.Bold, Colors.White, out numero, 12, 28, 44, Colors.White, 1.0, 1.0); // 3h-7b: halo branco como a referencia
            var vb = new Viewbox { Child = num, StretchDirection = StretchDirection.DownOnly, MaxWidth = 60, Height = 46, HorizontalAlignment = HorizontalAlignment.Left };
            dentro.Children.Add(vb);
            var rot = PecasBR.Espacado(rotulo, 18, FontWeights.Bold, PaletaBR.Rotulo, 0.2);
            rot.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(rot, 1); dentro.Children.Add(rot);
            var ic = PecasBR.IconePath(icone, 18, PaletaBR.Contagem);
            Grid.SetColumn(ic, 2); dentro.Children.Add(ic);
            g.Children.Add(dentro);
            return g;
        }
    }

    // Ranking "Maiores recordes" (previa B_c): painel 310 px, top 5 com posicao, retrato redondo, nome e recorde
    public sealed class RankingBR : Grid
    {
        public const double FatorPeca = 1.40625; // 3h-7b: o ranking fica do tamanho de antes (desenho de 768 DIP numa tela de 1080)
        public List<string> Ordem { get; } = new List<string>();          // slugs na ordem desenhada (o teste le)
        public List<string> EstadosRetrato { get; } = new List<string>(); // retrato | faltando por linha
        public TextBlock Titulo { get; }

        public RankingBR(IList<ItemRanking> itens, Func<Killer, string> achar)
        {
            var painel = new Border
            {
                Width = 310, Padding = new Thickness(16, 18, 16, 16), CornerRadius = new CornerRadius(14), Margin = new Thickness(24, 6, 24, 40),
                Background = new LinearGradientBrush(PaletaBR.PainelCima, PaletaBR.PainelBaixo, 90),
                BorderBrush = PaletaBR.Pincel(PaletaBR.Linha), BorderThickness = new Thickness(1),
                Effect = new DropShadowEffect { Color = Colors.Black, BlurRadius = 40, ShadowDepth = 18, Direction = 270, Opacity = 0.6 },
            };
            Children.Add(painel);
            var col = new StackPanel();
            painel.Child = col;
            var t1 = PecasBR.Espacado("RANKING DE RECORDES", 14, FontWeights.Bold, PaletaBR.Ouro, 0.2);
            t1.HorizontalAlignment = HorizontalAlignment.Left;
            col.Children.Add(t1);
            Titulo = PecasBR.Texto("Maiores recordes", 30, FontWeights.ExtraBold, PaletaBR.Osso);
            Titulo.HorizontalAlignment = HorizontalAlignment.Left; Titulo.Margin = new Thickness(0, 4, 0, 14);
            col.Children.Add(Titulo);

            if (itens.Count == 0)
            {
                var vazio = PecasBR.Texto("Nenhum recorde ainda", 19, FontWeights.SemiBold, PaletaBR.Rotulo);
                vazio.HorizontalAlignment = HorizontalAlignment.Left; vazio.Tag = "vazio";
                col.Children.Add(vazio);
            }
            for (int i = 0; i < itens.Count; i++)
            {
                var it = itens[i];
                Ordem.Add(it.Slug);
                var arq = achar(it.Killer);
                var img = arq == null ? null : StreakOverlayWindow.Carregar(arq);
                EstadosRetrato.Add(img != null ? "retrato" : arq == null ? "faltando" : "erro");
                col.Children.Add(Linha(i, it, img));
            }
        }

        private static Border Linha(int i, ItemRanking it, BitmapSource img)
        {
            var b = new Border { Height = 56, CornerRadius = new CornerRadius(10), BorderThickness = new Thickness(1), Padding = new Thickness(14, 0, 14, 0), Margin = new Thickness(0, i == 0 ? 0 : 8, 0, 0) };
            if (i == 0) { b.Background = new LinearGradientBrush(PaletaBR.PrimeiroCima, PaletaBR.PrimeiroBaixo, 0); b.BorderBrush = PaletaBR.Pincel(PaletaBR.PrimeiroBorda); }
            else { b.Background = PaletaBR.Pincel(PaletaBR.LinhaFundo); b.BorderBrush = PaletaBR.Pincel(PaletaBR.Linha); }
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(16) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(62) });
            g.ColumnDefinitions.Add(new ColumnDefinition());
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var pos = PecasBR.Texto((i + 1).ToString(), 24, FontWeights.ExtraBold, PaletaBR.Posicao[Math.Min(i, PaletaBR.Posicao.Length - 1)]);
            pos.HorizontalAlignment = HorizontalAlignment.Right;
            g.Children.Add(pos);
            var av = PecasBR.Retrato(img, it.Killer, 38, 1.5, out _);
            av.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(av, 1); g.Children.Add(av);
            var nome = PecasBR.Texto(it.Killer.NomeExibido, 19, FontWeights.SemiBold, PaletaBR.Osso);
            nome.HorizontalAlignment = HorizontalAlignment.Left; nome.TextTrimming = TextTrimming.CharacterEllipsis;
            Grid.SetColumn(nome, 2); g.Children.Add(nome);
            var num = PecasBR.NumeroComBrilho(it.Recorde.ToString(), 26, FontWeights.ExtraBold, PaletaBR.Contagem, out _, 4, 10, 10);
            num.Margin = new Thickness(8, 0, 0, 0);
            // 3h-10a (L1#4): nome longo (sobretudo em portugues) nao cabia na coluna e saia com reticencias. Como no Classico,
            // so o nome que nao cabe encolhe; o resto fica igual. Coluna do nome = 310 - 2x1 - 2x16 (painel) - 2x1 - 2x14 (linha)
            // - 16 - 62 - o numero com a margem dele
            num.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            var livre = new TextBlock { Text = nome.Text, FontFamily = nome.FontFamily, FontSize = nome.FontSize, FontWeight = nome.FontWeight, FontStretch = nome.FontStretch, FontStyle = nome.FontStyle };
            livre.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double cabe = 310 - 2 - 32 - 2 - 28 - 16 - 62 - num.DesiredSize.Width;
            if (livre.DesiredSize.Width > cabe - 1) nome.FontSize *= (cabe - 1.5) / livre.DesiredSize.Width;
            Grid.SetColumn(num, 3); g.Children.Add(num);
            b.Child = g;
            return b;
        }
    }
}
