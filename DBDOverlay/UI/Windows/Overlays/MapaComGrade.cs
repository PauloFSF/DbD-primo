using DBDOverlay.Core.WindowControllers.MapOverlay;
using System.Globalization;
using System.Windows;
using System.Windows.Media;
using Color = System.Windows.Media.Color;
using FontFamily = System.Windows.Media.FontFamily;
using FlowDirection = System.Windows.FlowDirection;

namespace DBDOverlay.UI.Windows.Overlays
{
    // A imagem do mapa esticada no tamanho da janela (como o ImageBrush Stretch=Fill do original)
    // e, por cima, a grade numpad desenhada por código. Cartão de espera vem sem análise e fica sem grade.
    public class MapaComGrade : FrameworkElement
    {
        private ImageSource imagem;
        private AnaliseMapa analise;
        private bool gradeLigada = true;

        public LayoutGrade UltimoLayout { get; private set; }

        public void Definir(ImageSource novaImagem, AnaliseMapa novaAnalise, bool ligada)
        {
            imagem = novaImagem;
            analise = novaAnalise;
            gradeLigada = ligada;
            InvalidateVisual();
        }

        public bool GradeLigada
        {
            get => gradeLigada;
            set { gradeLigada = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (imagem != null) dc.DrawImage(imagem, new Rect(0, 0, w, h));
            UltimoLayout = null;
            if (!gradeLigada || analise == null) return;

            var L = LayoutGrade.Calcular(analise, w, h);
            UltimoLayout = L;

            var halo = Pincel("NoiteColor", "#0E1116", MedidasGrade.HaloAlfa);
            var linha = Pincel("TextoColor", "#ECEFF4", MedidasGrade.LinhaAlfa);
            var chip = Pincel("NoiteColor", "#0E1116", MedidasGrade.ChipAlfa);
            var numero = Pincel("LataoColor", "#E0A63A", 1);

            double lw = MedidasGrade.LinhaPx, hw = MedidasGrade.HaloPx;
            foreach (var s in L.Linhas) dc.DrawRectangle(halo, null, Retangulo(s, lw / 2 + hw));
            foreach (var s in L.Linhas) dc.DrawRectangle(linha, null, Retangulo(s, lw / 2));

            var familia = TryFindResource("FonteTitulo") as FontFamily ?? new FontFamily("Segoe UI");
            var tipo = new Typeface(familia, FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            foreach (var p in L.Plaquinhas)
            {
                var caixa = new Rect(p.X, p.Y, p.Lado, p.Lado);
                double raio = p.Lado * MedidasGrade.ChipRaioFrac;
                dc.DrawRoundedRectangle(chip, null, caixa, raio, raio);
                var texto = new FormattedText(p.Numero.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture,
                    FlowDirection.LeftToRight, tipo, L.TamanhoFonte, numero, dip);
                // centro pela caixa do desenho do algarismo (não pela linha de base), como o anchor "mm" da prévia
                var g = texto.BuildGeometry(new Point(0, 0)).Bounds;
                double tx = caixa.X + (caixa.Width - g.Width) / 2 - g.X;
                double ty = caixa.Y + (caixa.Height - g.Height) / 2 - g.Y;
                dc.DrawText(texto, new Point(tx, ty));
            }
        }

        private static Rect Retangulo(SegmentoGrade s, double meia)
        {
            return s.Vertical
                ? new Rect(s.Posicao - meia, s.De, meia * 2, System.Math.Max(0, s.Ate - s.De))
                : new Rect(s.De, s.Posicao - meia, System.Math.Max(0, s.Ate - s.De), meia * 2);
        }

        private SolidColorBrush Pincel(string chave, string reserva, double alfa)
        {
            var cor = TryFindResource(chave) is Color c ? c : (Color)ColorConverter.ConvertFromString(reserva);
            var b = new SolidColorBrush(Color.FromArgb((byte)System.Math.Round(alfa * 255), cor.R, cor.G, cor.B));
            b.Freeze();
            return b;
        }
    }
}
