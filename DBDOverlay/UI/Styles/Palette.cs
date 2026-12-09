using System.Windows;
using System.Windows.Media;

namespace DBDOverlay.UI.Styles
{
    // Pincéis da paleta "Latão na noite" (Palette.xaml), pra quem pinta por código
    public static class Palette
    {
        public static SolidColorBrush NoiteBrush => GetSolidBrushFromResources("NoiteBrush");
        public static SolidColorBrush PainelBrush => GetSolidBrushFromResources("PainelBrush");
        public static SolidColorBrush ControleBrush => GetSolidBrushFromResources("ControleBrush");
        public static SolidColorBrush TextoBrush => GetSolidBrushFromResources("TextoBrush");
        public static SolidColorBrush Texto2Brush => GetSolidBrushFromResources("Texto2Brush");
        public static SolidColorBrush LataoBrush => GetSolidBrushFromResources("LataoBrush");
        public static SolidColorBrush AlertaBrush => GetSolidBrushFromResources("AlertaBrush");
        public static SolidColorBrush OkBrush => GetSolidBrushFromResources("OkBrush");

        // Estilo do overlay (3h-3a): mesmas chaves em EstiloPrimo.xaml e EstiloBR.xaml, lidas na hora (o dicionario pode ter trocado)
        public static SolidColorBrush OvPlaquinhaBrush => GetSolidBrushFromResources("OvPlaquinhaBrush");
        public static SolidColorBrush OvTextoBrush => GetSolidBrushFromResources("OvTextoBrush");
        public static SolidColorBrush OvTexto2Brush => GetSolidBrushFromResources("OvTexto2Brush");
        public static SolidColorBrush OvAlertaBrush => GetSolidBrushFromResources("OvAlertaBrush");
        public static SolidColorBrush OvDestaqueBrush => GetSolidBrushFromResources("OvDestaqueBrush");
        public static SolidColorBrush OvDestaqueTextoBrush => GetSolidBrushFromResources("OvDestaqueTextoBrush");

        private static SolidColorBrush GetSolidBrushFromResources(string resourceName) => (SolidColorBrush)Application.Current.FindResource(resourceName);
    }
}
