using System.Windows.Media;

namespace DBDOverlay.UI.Styles
{
    // Cores do cartao e do ranking no estilo BR (etapa 3h-3a). Fonte dos hex: design\estilos_3h\ARTE_3h.md, secao 5, B (a) e B (c).
    public static class PaletaBR
    {
        public static readonly Color Destaque = Hex("#7A9CC6");   // aco: SEQUENCIA, anel, bordas
        public static readonly Color Contagem = Hex("#E6E8EB");   // prata: RECORDE, numeros
        public static readonly Color Rotulo = Hex("#C9D1D8");
        public static readonly Color Osso = Hex("#F0E7DC");
        public static readonly Color Ouro = Hex("#D39F40");
        public static readonly Color Linha = Hex("#2B2023");
        public static readonly Color LinhaFundo = Hex("#1F191A");
        public static readonly Color PainelCima = Hex("#1D1619"), PainelBaixo = Hex("#151012");
        public static readonly Color PrimeiroCima = Hex("#3A2B19"), PrimeiroBaixo = Hex("#241B14"), PrimeiroBorda = Hex("#B8841F");
        public static readonly Color[] Posicao = { Hex("#D39F40"), Hex("#D8DCE0"), Hex("#CD9A6A"), Hex("#8B959C"), Hex("#8B959C") };
        public static readonly Color RetratoCentro = Hex("#2A3340"), RetratoBorda = Hex("#12161D");
        public static readonly Color MioloCima = Hex("#F50E1119"), MioloBaixo = Hex("#FA08090E");
        public static readonly Color Perk = Hex("#1C232C");

        public static Color Hex(string h) => (Color)ColorConverter.ConvertFromString(h);
        public static Color ComAlfa(Color c, double a) => Color.FromArgb((byte)(a * 255), c.R, c.G, c.B);
        public static SolidColorBrush Pincel(Color c) { var b = new SolidColorBrush(c); b.Freeze(); return b; }
    }
}
