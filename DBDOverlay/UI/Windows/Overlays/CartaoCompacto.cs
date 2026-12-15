using DBDOverlay.Core.WindowControllers.Streak;
using DBDOverlay.UI.Styles;
using System;
using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace DBDOverlay.UI.Windows.Overlays
{
    // Layout "Compacto" do cartao do killer (etapa 3h-4a), em duas versoes no seletor de layout:
    //   CompactoFiel (previa C_a): Poppins, texto branco, etiqueta P. BEST amarela, WR azul;
    //   CompactoBR   (previa C_b): Oswald 700 osso, P. BEST vermelho-sangue com letra osso, WR osso com letra quase-preta.
    // Medidas de design\estilos_3h\previas\medidas_C.json (px a 1920x1080, escala 100%). Desenho NOSSO, montado em codigo:
    // retrato de 96 com nevoa atras (4 degrades radiais borrados), vao 38; a direita o nome e o numero do streak na MESMA
    // linha de base (vao 13 entre as caixas); embaixo a etiqueta + valor, alternando P. BEST e WR (ciclo de 10 s, o WR com
    // 5 s de atraso). Sem WR (null): so a linha do P. BEST, parada. Tamanho: Escala (1 = 100% = medidas), por LayoutTransform.
    public sealed class CartaoCompacto : CartaoBRBase
    {
        public const double PadV = 16, PadH = 24, VaoRetrato = 38, Caixa = 96, ImgMax = 124.8, MargemInfo = 8,
            NomePx = 43.2, NumeroPx = 40, VaoTitulo = 13, MargemTitulo = 13, LinhaAltura = 48, VaoLinha = 13,
            EtqPx = 16.4, EtqPadV = 4.5, EtqMinW = 126, EtqPadH = 10, EtqRaio = 4, ValorPx = 24, Ciclo = 10, Atraso = 5, Sobe = 8;
        public const string RotuloPB = "BEST", RotuloWR = "WR"; // 3h-10a (item 3): era "P. BEST"
        // 3h-7b: o desenho e em px do CSS; o video de referencia mostra 77,5% disso em 1080p. A nevoa nao cabe no padding do CSS,
        // entao o retrato fica a (PadEsq, PadTopo) e o cartao tem tamanho minimo pra a nevoa sumir antes da borda da janela.
        public const double FatorPeca = 0.775, PadEsq = 73, PadTopo = 76, NevoaRaio = 185, NevoaMax = 0.63, NevoaSigma = 97,
            NomeStreakX = 196, NomeStreakTopo = 56, NomeStreakPx = 18;
        public TextBlock NomeStreakTexto { get; }
        public const double EscalaMin = 0.5, EscalaMax = 1.5;

        public static readonly FontFamily Poppins = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Poppins");
        public static readonly FontFamily Oswald = new FontFamily(new Uri("pack://application:,,,/"), "./Fonts/#Oswald");

        // cores (medidas_C.json): fiel e BR
        private static readonly Color Branco = Colors.White, AmareloPB = Rgb(0xEA, 0xBD, 0x54), AzulWR = Rgb(0x00, 0x33, 0x66),
            Osso = Rgb(0xF0, 0xE7, 0xDC), Sangue = Rgb(0xB3, 0x12, 0x1F), QuasePreto = Rgb(0x0B, 0x08, 0x09),
            NevoaFiel = Color.FromRgb(24, 22, 24), NevoaBR = Color.FromRgb(11, 8, 9); // 3h-7b: a forca da nevoa vem do degrade

        private readonly string layout;
        public override string Layout => layout;
        public bool Fiel => layout == EstiloOverlay.CompactoFiel;
        public double Escala { get; }
        public bool Alterna { get; }               // tem WR: as duas linhas alternam
        public Canvas Titulo { get; }
        public FrameworkElement Retrato { get; }   // a caixa de 96
        public StackPanel LinhaPB { get; }
        public StackPanel LinhaWR { get; }         // null sem WR
        public Border EtiquetaPB { get; }
        public Border EtiquetaWR { get; }
        public TextBlock ValorWR { get; }
        public FrameworkElement Raiz { get; }

        // Tamanho da configuracao (em %) -> escala; fora da faixa cai pra dentro (configuracao estragada nao some com o cartao)
        public static double EscalaDe(int porcento) => Math.Max(EscalaMin, Math.Min(EscalaMax, porcento / 100.0));

        // "The Judgment" (nome em ingles, como a previa aprovada); sem killer escolhido, um aviso curto
        public static string NomeDe(Killer k) => k == null ? "Sem killer" : k.NomeExibido;

        public CartaoCompacto(string layout, int atual, int pb, int? wr, Killer k, string arquivo, BitmapSource img, bool contador, bool retrato, double escala,
                              double texto = 1, double foto = 1, Color? corPB = null)
        {
            this.layout = layout == EstiloOverlay.CompactoBR ? EstiloOverlay.CompactoBR : EstiloOverlay.CompactoFiel;
            Normalizar(ref contador, ref retrato);
            Escala = escala;
            if (wr.HasValue && wr.Value <= 0) wr = null;
            Alterna = wr.HasValue && contador;
            var fonte = Fiel ? Poppins : Oswald;
            var corTexto = Fiel ? Branco : Osso;

            var linha = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(PadEsq, PadTopo, PadH, PadV), VerticalAlignment = VerticalAlignment.Top, HorizontalAlignment = HorizontalAlignment.Left };
            MinWidth = PadEsq + Caixa / 2 + NevoaRaio; MinHeight = PadTopo + Caixa / 2 + NevoaRaio;
            // 3h-7b: "Nome do streak" (o "4K" do video), em cima do titulo; vazio = a linha some
            var nomeStreak = (DBDOverlay.Properties.Settings.Default.NomeDoStreak ?? "").Trim();
            NomeStreakTexto = new TextBlock { Text = nomeStreak, FontFamily = layout == EstiloOverlay.CompactoBR ? Oswald : Poppins, FontSize = NomeStreakPx * texto, FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(Color.FromRgb(0xD2, 0xD2, 0xD2)), HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(NomeStreakX, NomeStreakTopo, 0, 0), Visibility = nomeStreak.Length > 0 ? Visibility.Visible : Visibility.Collapsed, Tag = "nome_streak" };
            var sombraNomeStreak = PecasBR.SombraAtras(NomeStreakTexto, Sombra(2, 0.8));
            Children.Add(sombraNomeStreak); // 3h-8b: sombra atras, letra nitida
            Children.Add(NomeStreakTexto);
            if (escala != 1) LayoutTransform = new ScaleTransform(escala, escala); // no cartao inteiro: a margem (padding do CSS) escala junto
            Raiz = linha;
            Children.Add(linha);

            // ---------- retrato (caixa 96, imagem ate 130% centrada, nevoa atras) ----------
            var art = new Canvas { Width = Caixa, Height = Caixa, VerticalAlignment = VerticalAlignment.Center };
            art.Children.Add(Nevoa(Fiel ? NevoaFiel : NevoaBR));
            var imagem = new Image { Source = img, Stretch = Stretch.Uniform, Visibility = img != null ? Visibility.Visible : Visibility.Collapsed };
            RenderOptions.SetBitmapScalingMode(imagem, BitmapScalingMode.HighQuality);
            if (img != null)
            {
                double s = Math.Min(1, Math.Min(ImgMax / img.PixelWidth, ImgMax / img.PixelHeight));
                imagem.Width = img.PixelWidth * s; imagem.Height = img.PixelHeight * s;
                Canvas.SetLeft(imagem, (Caixa - imagem.Width) / 2); Canvas.SetTop(imagem, (Caixa - imagem.Height) / 2);
            }
            art.Children.Add(imagem);
            if (img == null)
            {
                var letra = Texto(k == null ? "?" : k.NomeSemArtigo.Substring(0, 1), 48, fonte, FontWeights.Bold, corTexto);
                letra.Width = Caixa; letra.TextAlignment = TextAlignment.Center; letra.Tag = "inicial";
                Canvas.SetTop(letra, (Caixa - letra.FontSize * fonte.LineSpacing) / 2);
                art.Children.Add(letra);
            }
            RetratoImagem = imagem;
            Retrato = art;
            RetratoParte = art;
            art.Visibility = retrato ? Visibility.Visible : Visibility.Collapsed;
            EstadoRetrato = retrato ? PecasBR.EstadoDe(k, arquivo, img) : "oculto";
            PartesCartao.Escalar(art, foto); // 3h-9b: a foto e a nevoa dela crescem juntas
            linha.Children.Add(art);

            // ---------- texto: titulo (nome + numero na mesma linha de base) e a linha de estatistica ----------
            var info = new StackPanel { Margin = new Thickness(retrato ? VaoRetrato : 0, MargemInfo, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            linha.Children.Add(info);

            NomeTexto = Texto(NomeDe(k), NomePx, fonte, FontWeights.Bold, corTexto);
            SequenciaNumero = Texto(atual.ToString(CultureInfo.InvariantCulture), NumeroPx, fonte, FontWeights.Bold, corTexto);
            NomeTexto.Effect = Sombra(3, 0.9); SequenciaNumero.Effect = Sombra(3, 0.9);
            SequenciaNumero.Visibility = contador ? Visibility.Visible : Visibility.Collapsed;
            Titulo = MontarTitulo(NomeTexto, SequenciaNumero, contador);
            info.Children.Add(Titulo);

            var linhas = new Grid { Height = LinhaAltura, Margin = new Thickness(0, MargemTitulo, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
            // 3h-9b (item 8): cor do P. BEST escolhida; a letra troca entre a clara do layout e a escura pelo contraste (WCAG >= 4,5)
            var letraPB = corPB.HasValue ? PartesCartao.Letra(corPB.Value, corTexto, QuasePreto) : corTexto;
            LinhaPB = Estatistica(RotuloPB, pb, corPB ?? (Fiel ? AmareloPB : Sangue), letraPB, letraPB != QuasePreto && letraPB != Colors.Black, fonte, corTexto, out var epb, out var vpb);
            EtiquetaPB = epb; RecordeNumero = vpb;
            linhas.Children.Add(LinhaPB);
            if (wr.HasValue)
            {
                LinhaWR = Estatistica(RotuloWR, wr.Value, Fiel ? AzulWR : Osso, Fiel ? Branco : QuasePreto, Fiel, fonte, corTexto, out var ewr, out var vwr);
                EtiquetaWR = ewr; ValorWR = vwr;
                linhas.Children.Add(LinhaWR);
            }
            PlacarParte = linhas;
            linhas.Visibility = contador ? Visibility.Visible : Visibility.Collapsed;
            info.Children.Add(linhas);
            if (texto != 1 || foto != 1) AjustarPartes(info, sombraNomeStreak, retrato, texto, foto);

            Perks = PecasBR.LugarPerks(38); // o Compacto nao tem perks; o lugar existe escondido, como nos outros layouts
            MostrarNoTempo(relogio.Elapsed.TotalSeconds);

            if (Alterna)
            {
                relogioTimer = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
                relogioTimer.Tick += (s, e) => MostrarNoTempo(relogio.Elapsed.TotalSeconds);
                Loaded += (s, e) => { MostrarNoTempo(relogio.Elapsed.TotalSeconds); relogioTimer.Start(); };
                Unloaded += (s, e) => relogioTimer.Stop();
            }
        }

        // 3h-9b: texto (nome, numero, P. BEST/WR) em 'texto', foto em 'foto'. O nome do streak acompanha o titulo e o cartao
        // tem tamanho minimo pra a nevoa (que cresce com a foto) sumir antes da borda, como no 100%
        private void AjustarPartes(StackPanel info, TextBlock sombraNomeStreak, bool retrato, double texto, double foto)
        {
            PartesCartao.Escalar(info, texto);
            info.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double infoH = info.DesiredSize.Height, caixa = retrato ? Caixa * foto : 0, linhaH = Math.Max(caixa, infoH);
            double topoTitulo = PadTopo + (linhaH - infoH) / 2 + MargemInfo, esqTitulo = PadEsq + (retrato ? caixa + VaoRetrato : 0);
            // no 100% o nome do streak fica 11 a esquerda e 28 acima do titulo (196,56 com o titulo em 207,84)
            var m = new Thickness(Math.Max(0, esqTitulo - (PadEsq + Caixa + VaoRetrato - NomeStreakX) * texto), Math.Max(0, topoTitulo - (PadTopo + MargemInfo - NomeStreakTopo) * texto), 0, 0);
            NomeStreakTexto.Margin = m; sombraNomeStreak.Margin = m;
            MinWidth = PadEsq + Caixa * foto / 2 + NevoaRaio * foto;
            MinHeight = PadTopo + Math.Max(Caixa * foto, linhaH) / 2 + NevoaRaio * foto;
        }

        // ---------- animacao da linha (CSS de referencia: 0-5% entra subindo 8 px, fica ate 45%, sai ate 50% subindo mais 8) ----------
        private static readonly Stopwatch relogio = Stopwatch.StartNew(); // um relogio so: repintar nao reinicia o ciclo
        private readonly DispatcherTimer relogioTimer;

        // Opacidade e deslocamento vertical de uma linha no tempo t (s); 'atraso' = 0 no P. BEST e 5 no WR
        public static (double opacidade, double y) Quadro(double t, double atraso)
        {
            double u = ((t - atraso) % Ciclo + Ciclo) % Ciclo / Ciclo;
            if (u < 0.05) { var a = u / 0.05; return (a, Sobe * (1 - a)); }
            if (u < 0.45) return (1, 0);
            if (u < 0.50) { var a = (u - 0.45) / 0.05; return (1 - a, -Sobe * a); }
            return (0, -Sobe);
        }

        // Sem WR a linha do P. BEST fica parada e visivel. O teste chama com t fixo (2,5 s = P. BEST; 7,5 s = WR).
        public void MostrarNoTempo(double t)
        {
            if (!Alterna) { Por(LinhaPB, (1, 0)); if (LinhaWR != null) Por(LinhaWR, (0, 0)); return; }
            Por(LinhaPB, Quadro(t, 0));
            Por(LinhaWR, Quadro(t, Atraso));
        }

        private static void Por(UIElement e, (double opacidade, double y) q)
        {
            e.Opacity = q.opacidade;
            if (!(e.RenderTransform is TranslateTransform tt)) e.RenderTransform = tt = new TranslateTransform();
            tt.Y = q.y;
        }

        // ---------- pecas ----------
        private static Color Rgb(byte r, byte g, byte b) => Color.FromRgb(r, g, b);

        private static TextBlock Texto(string t, double tam, FontFamily f, FontWeight peso, Color cor) =>
            new TextBlock { Text = t, FontFamily = f, FontSize = tam, FontWeight = peso, Foreground = PaletaBR.Pincel(cor) };

        // Sombra do CSS "1px 1px Npx #000 a X%": no WPF, direcao 315 (baixo-direita), distancia raiz de 2; o desfoque do CSS e
        // desvio-padrao, o BlurRadius do WPF e raio: x1,5 deixa os dois parecidos (o olho do usuario decide)
        private static DropShadowEffect Sombra(double desfoque, double opacidade) =>
            new DropShadowEffect { Color = Colors.Black, Direction = 315, ShadowDepth = Math.Sqrt(2), BlurRadius = desfoque * 1.5, Opacity = opacidade };

        // Nome e numero na MESMA linha de base, 13 px entre as caixas. A linha tem altura 1 (como o CSS, line-height 1): a base
        // fica a (Baseline - (LineSpacing - 1) / 2) x tamanho do topo. Cada texto e posto no Canvas pela sua propria base.
        private static Canvas MontarTitulo(TextBlock nome, TextBlock numero, bool comNumero)
        {
            var c = new Canvas { Height = NomePx };
            var f = nome.FontFamily;
            double baseCss = NomePx * (f.Baseline - (f.LineSpacing - 1) / 2);
            double wNome = Largura(nome), wNum = comNumero ? Largura(numero) : 0;
            Canvas.SetLeft(nome, 0); Canvas.SetTop(nome, baseCss - nome.FontSize * f.Baseline);
            Canvas.SetLeft(numero, wNome + VaoTitulo); Canvas.SetTop(numero, baseCss - numero.FontSize * f.Baseline);
            c.Children.Add(PecasBR.SombraAtras(nome, nome.Effect)); c.Children.Add(PecasBR.SombraAtras(numero, numero.Effect)); // 3h-8b: sombra atras, letra nitida
            c.Children.Add(nome); c.Children.Add(numero);
            c.Width = comNumero ? wNome + VaoTitulo + wNum : wNome;
            c.Tag = $"base={baseCss.ToString("0.##", CultureInfo.InvariantCulture)}";
            return c;
        }

        private static double Largura(TextBlock t)
        {
            t.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return t.DesiredSize.Width;
        }

        // Etiqueta colorida (estica na altura da linha, 42) + valor ao lado, 13 px entre os dois
        private static StackPanel Estatistica(string rotulo, int valor, Color fundo, Color letra, bool sombraLetra, FontFamily f, Color corValor, out Border etiqueta, out TextBlock numero)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Height = LinhaAltura, Tag = rotulo };
            bool br = f == Oswald;
            FrameworkElement txt;
            if (br) txt = Espacado(rotulo.ToUpperInvariant(), EtqPx, f, FontWeights.Bold, letra, 0.06);
            else { var tb = Texto(rotulo, EtqPx, f, FontWeights.SemiBold, letra); tb.VerticalAlignment = VerticalAlignment.Center; txt = tb; }
            txt.HorizontalAlignment = HorizontalAlignment.Center; txt.VerticalAlignment = VerticalAlignment.Center;
            if (sombraLetra) txt.Effect = Sombra(2, 0.9);
            // a sombra da caixa fica num Border de tras, pra nao borrar a letra
            var g = new Grid();
            g.Children.Add(new Border { CornerRadius = new CornerRadius(EtqRaio), Background = PaletaBR.Pincel(fundo), Effect = Sombra(2, 0.6) });
            etiqueta = new Border { CornerRadius = new CornerRadius(EtqRaio), Background = PaletaBR.Pincel(fundo), Padding = new Thickness(EtqPadH, EtqPadV, EtqPadH, EtqPadV), Child = txt, Tag = rotulo, MinWidth = EtqMinW }; // 3h-7b: largura da etiqueta do video
            g.Children.Add(etiqueta);
            sp.Children.Add(g);
            numero = Texto(valor.ToString(CultureInfo.InvariantCulture), ValorPx, f, FontWeights.Bold, corValor);
            numero.VerticalAlignment = VerticalAlignment.Center; numero.Margin = new Thickness(VaoLinha, 0, 0, 0);
            numero.Effect = Sombra(2, 0.8);
            sp.Children.Add(numero);
            return sp;
        }

        // Espaco entre letras (o WPF nao tem letter-spacing): uma letra por TextBlock. Tag = texto inteiro (o teste le)
        private static StackPanel Espacado(string t, double tam, FontFamily f, FontWeight peso, Color cor, double em)
        {
            var sp = new StackPanel { Orientation = Orientation.Horizontal, Tag = t };
            for (int i = 0; i < t.Length; i++)
            {
                var tb = Texto(t[i].ToString(), tam, f, peso, cor);
                if (i < t.Length - 1) tb.Margin = new Thickness(0, 0, tam * em, 0);
                sp.Children.Add(tb);
            }
            return sp;
        }

        // Nevoa atras do retrato: 200% da caixa, topo -60%, esquerda -50%, opacidade 0,8, desfoque 9 (CSS: desvio-padrao;
        // BlurEffect do WPF: raio, ~3x). Quatro degrades radiais da cor ate transparente (desenho da Maria, medidas_C.json)
        // 3h-7b: nevoa redonda, centrada no retrato, que escurece 55% no maximo e cai a 10% a 115 px de 1080p (alvo da Maria,
        // medido no video de referencia). Perfil gaussiano em degrade radial (sem desfoque: o degrade ja e macio).
        private static FrameworkElement Nevoa(Color cor)
        {
            var b = new RadialGradientBrush { Center = new Point(0.5, 0.5), GradientOrigin = new Point(0.5, 0.5), RadiusX = 0.5, RadiusY = 0.5 };
            for (int i = 0; i <= 12; i++)
            {
                double f = i / 12.0, r = f * NevoaRaio;
                double a = i == 12 ? 0 : NevoaMax * Math.Exp(-(r / NevoaSigma) * (r / NevoaSigma));
                b.GradientStops.Add(new GradientStop(Color.FromArgb((byte)Math.Round(255 * a), cor.R, cor.G, cor.B), f));
            }
            var e = new Ellipse { Width = 2 * NevoaRaio, Height = 2 * NevoaRaio, Fill = b, IsHitTestVisible = false, Tag = "nevoa" };
            Canvas.SetLeft(e, Caixa / 2 - NevoaRaio); Canvas.SetTop(e, Caixa / 2 - NevoaRaio);
            return e;
        }

        private static Grid NevoaAntes(Color cor)
        {
            double lado = Caixa * 2;
            var g = new Grid { Width = lado, Height = lado, Opacity = 0.8, Effect = new BlurEffect { Radius = 27 }, IsHitTestVisible = false };
            var transp = Color.FromArgb(0, cor.R, cor.G, cor.B);
            foreach (var (rx, ry, cx, cy, fim) in new[] { (0.34, 0.30, 0.50, 0.58, 0.72), (0.26, 0.24, 0.33, 0.44, 0.70), (0.24, 0.26, 0.66, 0.40, 0.70), (0.28, 0.22, 0.48, 0.78, 0.70) })
            {
                var b = new RadialGradientBrush { Center = new Point(cx, cy), GradientOrigin = new Point(cx, cy), RadiusX = rx, RadiusY = ry };
                b.GradientStops.Add(new GradientStop(cor, 0));
                b.GradientStops.Add(new GradientStop(transp, fim));
                g.Children.Add(new Rectangle { Fill = b });
            }
            Canvas.SetLeft(g, -0.5 * Caixa); Canvas.SetTop(g, -0.6 * Caixa);
            return g;
        }
    }
}
