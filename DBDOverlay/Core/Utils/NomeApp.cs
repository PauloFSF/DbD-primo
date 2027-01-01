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
        public const string JanelaRanking = JanelaStreak + " (ranking)"; // 3h-10a (L1#1): a janela do ranking no "Mover o overlay"

        // Etapa 3h-5: barra da fila de pedidos
        public const string JanelaFila = Nome + ", fila";
        public const string JanelaCaixaStreak = Nome + ", streak (editar)"; // 3h-10b: a caixinha do Set/Zerar

        public static string Versao
        {
            get
            {
                // v1.3.1: a tela mostra o numero publico (<Version> do csproj, gravado no AssemblyInformationalVersion como
                // "1.3.1+commit"); o numero interno (AssemblyVersion, 1.3.10) fica no exe, pro Upgrade da config
                var a = Assembly.GetExecutingAssembly();
                var info = (AssemblyInformationalVersionAttribute)System.Attribute.GetCustomAttribute(a, typeof(AssemblyInformationalVersionAttribute));
                string s = info?.InformationalVersion;
                if (!string.IsNullOrEmpty(s))
                {
                    int mais = s.IndexOf('+');
                    return mais >= 0 ? s.Substring(0, mais) : s;
                }
                var v = a.GetName().Version;
                return $"{v.Major}.{v.Minor}.{v.Build}";
            }
        }
    }
}
