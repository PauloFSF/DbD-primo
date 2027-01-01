using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace DBDOverlay.UI.Styles
{
    // 3h-11 etapa 5: tema da JANELA do programa (nao dos overlays nem das imagens do OBS, que sao do EstiloOverlay).
    // Cada tema e uma LISTA de ResourceDictionary de primeiro nivel no Application.Resources (o Classico = os 10 de sempre,
    // do App.xaml, sem mudar nada neles); trocar = tirar os do tema velho e pôr os do novo no lugar do primeiro, e a janela,
    // presa por DynamicResource, se repinta sozinha. NAO junta os 10 num dicionario so (aninhado): medido na etapa 5 parte 1,
    // o StaticResource de dentro dos modelos do dicionario aninhado carregado pelo App.xaml estoura (XamlParseException,
    // StaticResourceHolder) no --teste-3h3b. Nome de arquivo de tema nao pode ter "/Estilo" (e a marca do EstiloOverlay).
    // Atencao: o EstiloOverlay tem uma constante "Classico" que e o LAYOUT do cartao; esta e outra coisa, noutra chave.
    public static class TemaJanela
    {
        public const string Classico = "Classico";
        public const string Flyrie = "Flyrie", FlyrieGrafite = "FlyrieGrafite", FlyrieSangue = "FlyrieSangue";
        // nome fora da lista vira Classico
        public static readonly string[] Todos = { Classico, Flyrie, FlyrieGrafite, FlyrieSangue };

        public static event EventHandler Mudou;

        public static string Normalizar(string nome) => Todos.Contains(nome) ? nome : Classico;

        // Os arquivos de cada tema, na ordem de carga
        // Etapa 5 parte 2: o Classico ganha o Temas/ClassicoExtra (so chaves novas, com o valor de hoje: tinta do botao, larguras,
        // brilho do topo). Cada Flyrie troca o JanelaBR pelo CoresFlyrie* (as mesmas chaves, gerado por script da paleta do design),
        // mantem os outros 9 (o StaticResource deles acha as cores do tema no app) e poe o PecasPincel por ultimo (os modelos novos).
        static readonly string[] Nove = { "ButtonStyle", "ComboBoxStyle", "MenuTabStyle", "ScrollViewerStyle", "SliderStyle",
                                          "TextBlockStyle", "TextBoxStyle", "ToggleButtonStyle", "ToolTipStyle" };
        static string[] Lista(string cores, params string[] depois) =>
            new[] { cores }.Concat(Nove).Select(n => $"UI/Styles/{n}.xaml").Concat(depois.Select(n => $"UI/Styles/Temas/{n}.xaml")).ToArray();
        static readonly Dictionary<string, string[]> Arquivos = new Dictionary<string, string[]>
        {
            [Classico] = Lista("JanelaBR", "ClassicoExtra"),
            [Flyrie] = Lista("Temas/CoresFlyrie", "PecasPincel"),
            [FlyrieGrafite] = Lista("Temas/CoresFlyrieGrafite", "PecasLapis"), // lapis, so contorno
            [FlyrieSangue] = Lista("Temas/CoresFlyrieSangue", "PecasPincel"),
        };

        // O tema que esta carregado agora: o dono do primeiro dicionario de tema da lista
        public static string Atual
        {
            get
            {
                // os 9 do meio sao de todos: o tema e o que tem a lista INTEIRA igual a que esta no app, na ordem
                var ds = Dicionarios();
                foreach (var p in Arquivos)
                    if (p.Value.Length == ds.Count && p.Value.Select((a, k) => Casa(ds[k], a)).All(x => x)) return p.Key;
                return ds.Count == 0 ? null : "?";
            }
        }

        public static void AplicarDaConfiguracao() => Aplicar(Settings.Default.TemaJanela);

        public static void Aplicar(string nome)
        {
            nome = Normalizar(nome);
            var lista = Application.Current.Resources.MergedDictionaries;
            var velhos = Dicionarios();
            int i = velhos.Count == 0 ? lista.Count : lista.IndexOf(velhos[0]);
            // poe os novos ANTES de tirar os velhos. Tirando primeiro, cada Insert repinta a janela com as chaves dos que
            // ainda nao entraram faltando, e o WPF avisava "Resource not found" (~50 por troca, medido no fotos.txt). A ordem final e a mesma
            foreach (var arq in Arquivos[nome])
                lista.Insert(i++, new ResourceDictionary { Source = new Uri("pack://application:,,,/" + arq) });
            foreach (var v in velhos) lista.Remove(v);
            Mudou?.Invoke(null, EventArgs.Empty);
        }

        static bool Casa(ResourceDictionary d, string arq) =>
            d.Source != null && d.Source.OriginalString.EndsWith(arq, StringComparison.OrdinalIgnoreCase);

        // Os dicionarios de tema que estao no app agora, na ordem da lista
        internal static List<ResourceDictionary> Dicionarios() =>
            Application.Current.Resources.MergedDictionaries.Where(d => Arquivos.Values.Any(l => l.Any(a => Casa(d, a)))).ToList();
    }
}

namespace DBDOverlay
{
    // 3h-11 etapa 5 parte 2: liga a propriedade a chave do tema (segue a troca), devolvendo o proprio elemento pra caber num inicializador
    public static class RecursoTema
    {
        public static T Ref<T>(this T e, DependencyProperty p, string chave) where T : FrameworkElement { e.SetResourceReference(p, chave); return e; }
    }
}
