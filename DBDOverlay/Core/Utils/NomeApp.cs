using System.Reflection;

namespace DBDOverlay.Core.Utils
{
    // Fonte única do nome do app e dos títulos de janela.
    // O WindowsServices reconhece as janelas do app pelo título: os XAML leem daqui (x:Static).
    public static class NomeApp
    {
        public const string Nome = "Overlay Primo";

        public const string JanelaPrincipal = Nome;
        public const string JanelaCarregando = Nome + ", carregando";
        public const string JanelaGanchos = Nome + ", ganchos";
        public const string JanelaMapa = Nome + ", mapa";
        public const string JanelaAviso = Nome + ", aviso";
        public const string JanelaFiltros = Nome + ", filtros";
        public const string JanelaX1 = Nome + ", X1";

        // Instância única: nome do Mutex (Local\ = só a sessão do usuário)
        public const string MutexInstancia = @"Local\OverlayPrimo.InstanciaUnica";

        // Crédito da aba Sobre (único endereço que o app abre, e só no clique)
        public const string RepoOriginal = "https://github.com/H4RDC0RN/dbd-overlay";

        // Etapa 3f: overlay do streak e do retrato do killer
        public const string JanelaStreak = Nome + ", streak";

        // Etapa 3h-5: barra da fila de pedidos
        public const string JanelaFila = Nome + ", fila";

        public static string Versao
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version;
                return $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }
    }
}
