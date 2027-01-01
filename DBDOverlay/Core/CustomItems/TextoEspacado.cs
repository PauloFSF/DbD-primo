using System;
using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace DBDOverlay.Core.CustomItems
{
    // 3h-11 etapa 5 (tema Flyrie): letra espacada. O WPF 4.8 nao tem CharacterSpacing; aqui cada letra e um FormattedText
    // desenhado no OnRender, somando largura + Espacamento (sem espaco depois da ultima). Perde o kerning, como a previa do
    // design. Usa o TextFormattingMode e o pixelsPerDip do proprio elemento, pra desenhar igual ao resto.
    // Fonte, tamanho, peso e cor herdados como num TextBlock (TextElement.*), entao o ContentPresenter de um botao passa tudo.
    public class TextoEspacado : FrameworkElement
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(nameof(Text), typeof(string), typeof(TextoEspacado),
            new FrameworkPropertyMetadata("", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty EspacamentoProperty = DependencyProperty.Register(nameof(Espacamento), typeof(double), typeof(TextoEspacado),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FontFamilyProperty = TextElement.FontFamilyProperty.AddOwner(typeof(TextoEspacado),
            new FrameworkPropertyMetadata(SystemFonts.MessageFontFamily, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FontSizeProperty = TextElement.FontSizeProperty.AddOwner(typeof(TextoEspacado),
            new FrameworkPropertyMetadata(SystemFonts.MessageFontSize, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FontWeightProperty = TextElement.FontWeightProperty.AddOwner(typeof(TextoEspacado),
            new FrameworkPropertyMetadata(FontWeights.Normal, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FontStyleProperty = TextElement.FontStyleProperty.AddOwner(typeof(TextoEspacado),
            new FrameworkPropertyMetadata(FontStyles.Normal, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(typeof(TextoEspacado),
            new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

        public string Text { get => (string)GetValue(TextProperty); set => SetValue(TextProperty, value); }
        public double Espacamento { get => (double)GetValue(EspacamentoProperty); set => SetValue(EspacamentoProperty, value); }
        public FontFamily FontFamily { get => (FontFamily)GetValue(FontFamilyProperty); set => SetValue(FontFamilyProperty, value); }
        public double FontSize { get => (double)GetValue(FontSizeProperty); set => SetValue(FontSizeProperty, value); }
        public FontWeight FontWeight { get => (FontWeight)GetValue(FontWeightProperty); set => SetValue(FontWeightProperty, value); }
        public FontStyle FontStyle { get => (FontStyle)GetValue(FontStyleProperty); set => SetValue(FontStyleProperty, value); }
        public Brush Foreground { get => (Brush)GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

        FormattedText Letra(string s) => new FormattedText(s, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily, FontStyle, FontWeight, FontStretches.Normal), FontSize, Foreground ?? Brushes.Black,
            null, TextOptions.GetTextFormattingMode(this), VisualTreeHelper.GetDpi(this).PixelsPerDip);

        // As letras por elemento de texto (par substituto inteiro, nao meio caractere)
        static string[] Letras(string t)
        {
            if (string.IsNullOrEmpty(t)) return new string[0];
            var e = StringInfo.GetTextElementEnumerator(t); var l = new System.Collections.Generic.List<string>();
            while (e.MoveNext()) l.Add((string)e.Current);
            return l.ToArray();
        }

        // texto que nao cabe no espaco dado (botao de largura fixa) primeiro APERTA o espacamento, ate 0; se nem
        // assim couber, ENCOLHE a letra por igual, com o centro vertical no lugar. Medido na parte 3: so apertar nao bastava
        // (Zerar recorde, Adicionar o escolhido, Restaurar e Tamanho seguiam cortados com espacamento 0).
        public static bool SemAjuste; // so teste: o mutante do ModoTesteTema --mut-corte desliga o ajuste
        double esp, escala = 1, alt;
        public double Escala => escala;              // so teste: 1 = tamanho do tema; < 1 = encolheu pra caber
        public double LarguraDesenhada { get; private set; } // so teste: a largura que o OnRender pinta
        public double AlturaDesenhada => alt;
        public double EspUsado => esp;               // so teste: o espacamento desenhado, depois do ajuste de caber

        protected override Size MeasureOverride(Size disponivel)
        {
            double w0 = 0, h = 0; var ls = Letras(Text);
            esp = Espacamento; escala = 1;
            if (ls.Length == 0) { alt = Letra("X").Height; LarguraDesenhada = 0; return new Size(0, alt); }
            foreach (var l in ls) { var f = Letra(l); w0 += f.WidthIncludingTrailingWhitespace; h = Math.Max(h, f.Height); }
            int vaos = ls.Length - 1; double w = w0 + Espacamento * vaos;
            if (!SemAjuste && disponivel.Width < w)
            {
                double sobra = disponivel.Width - w0;
                if (sobra >= 0) esp = vaos > 0 ? Math.Min(Espacamento, sobra / vaos) : 0;
                else { esp = Math.Min(Espacamento, 0); escala = Math.Max(0.05, disponivel.Width / (w0 + esp * vaos)); }
            }
            LarguraDesenhada = (w0 + esp * vaos) * escala; alt = h;
            return new Size(Math.Min(Math.Ceiling(LarguraDesenhada), Math.Max(disponivel.Width, LarguraDesenhada)), Math.Ceiling(h));
        }

        protected override void OnRender(DrawingContext dc)
        {
            double x = 0; var ls = Letras(Text);
            if (escala != 1) dc.PushTransform(new ScaleTransform(escala, escala, 0, alt / 2));
            for (int i = 0; i < ls.Length; i++)
            {
                var f = Letra(ls[i]); dc.DrawText(f, new Point(x, 0));
                x += f.WidthIncludingTrailingWhitespace + esp;
            }
            if (escala != 1) dc.Pop();
        }
    }
}
