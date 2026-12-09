using DBDOverlay.Properties;
using System;
using System.Linq;
using System.Windows;

namespace DBDOverlay.UI.Styles
{
    // Estilo visual dos overlays (etapa 3h-3a): "BR" (padrao) ou "Primo". Cada estilo e um ResourceDictionary com as
    // MESMAS chaves (EstiloBR.xaml, EstiloPrimo.xaml); trocar = substituir o dicionario no Application.Resources, e quem
    // usa DynamicResource se repinta sozinho. Onde o arranjo muda (cartao do killer), o overlay escolhe o template.
    public static class EstiloOverlay
    {
        public const string BR = "BR", Primo = "Primo";
        public const string Classico = "Classico", Lateral = "Lateral";
        // 3h-4a: cartao "Compacto" em duas versoes (previas C_a fiel e C_b BR)
        public const string CompactoFiel = "CompactoFiel", CompactoBR = "CompactoBR";
        public static readonly string[] Layouts = { Classico, Lateral, CompactoFiel, CompactoBR };
        public static readonly string[] Todos = { BR, Primo };

        public static event EventHandler Mudou;

        // Valor desconhecido (configuracao estragada ou de versao velha) cai no padrao
        public static string Normalizar(string nome) => Todos.Contains(nome) ? nome : BR;
        public static string NormalizarLayout(string nome) => Layouts.Contains(nome) ? nome : Classico;
        public static bool EhCompacto(string layout) => layout == CompactoFiel || layout == CompactoBR;

        public static string Atual
        {
            get
            {
                var d = Dicionario();
                return d != null && d.Contains("EstiloNome") ? (string)d["EstiloNome"] : Primo;
            }
        }

        public static bool EhBR => Atual == BR;

        public static void AplicarDaConfiguracao() => Aplicar(Settings.Default.EstiloOverlay);

        public static void Aplicar(string nome)
        {
            nome = Normalizar(nome);
            var lista = Application.Current.Resources.MergedDictionaries;
            var novo = new ResourceDictionary { Source = new Uri($"pack://application:,,,/UI/Styles/Estilo{nome}.xaml") };
            var velho = Dicionario();
            if (velho == null) lista.Add(novo);
            else lista[lista.IndexOf(velho)] = novo;
            Mudou?.Invoke(null, EventArgs.Empty);
        }

        private static ResourceDictionary Dicionario() =>
            Application.Current.Resources.MergedDictionaries.FirstOrDefault(d => d.Source != null && d.Source.OriginalString.Contains("/Estilo"));
    }
}
