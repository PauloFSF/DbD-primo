using DBDOverlay.Core.Hotkeys;
using DBDOverlay.Core.ImageProcessing;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;
using DBDOverlay.Core.Windows;
using DBDOverlay.Properties;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Forms;
using System.Windows.Input;
using ComboBox = System.Windows.Controls.ComboBox;
using KeyEventArgs = System.Windows.Input.KeyEventArgs;
using TextBox = System.Windows.Controls.TextBox;
using UserControl = System.Windows.Controls.UserControl;

using DBDOverlay.UI.Styles;

namespace DBDOverlay.UI.Tabs
{
    public partial class SettingsTabView : UserControl
    {
        private readonly Dictionary<ModifierKeys, string> modifiers = new Dictionary<ModifierKeys, string>();

        public SettingsTabView()
        {
            InitializeComponent();
            Core.Utils.EscalaOverlay.LigarOcultar(OcultarNaMinhaTelaCheckBox); // 3h-7b: chave geral; 3h-11 etapa 2 (N2): interruptor no bloco dos outros
            OcultarNaMinhaTelaRotulo.ToolTip = Core.Utils.EscalaOverlay.DicaOcultar;
            SetLanguages();
            SetModifiers();
            SetKeys();
            if (!FuncoesAntigas.GanchosEX1) SalvarCapturasRotulo.Visibility = SalvarCapturasPainel.Visibility = Visibility.Collapsed; // 3h-11 parte 5: sai com os Ganchos
            TemaComboBox.ItemsSource = NomesTema; // 3h-11 etapa 5 parte 3
            TemaComboBox.SelectedIndex = System.Array.IndexOf(TemaJanela.Todos, TemaJanela.Normalizar(Settings.Default.TemaJanela));
            // o seletor acompanha o tema APLICADO, venha de onde vier o Aplicar (nao so da configuracao lida ao abrir)
            Loaded += (s, e) => { TemaJanela.Mudou -= TemaMudou; TemaJanela.Mudou += TemaMudou; SincronizarTema(); };
            Unloaded += (s, e) => TemaJanela.Mudou -= TemaMudou;
            EstiloComboBox.ItemsSource = EstiloOverlay.Todos;
            EstiloComboBox.SelectedItem = EstiloOverlay.Normalizar(Settings.Default.EstiloOverlay);
            NomeKillerComboBox.ItemsSource = new[] { "Português", "Inglês" };
            NomeKillerComboBox.SelectedIndex = Core.WindowControllers.Streak.Killers.NomesEmIngles ? 1 : 0;
        }

        // 3h-3b: nome do killer PT/EN em todos os overlays de uma vez, na hora, e grava
        private void NomeKillerComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!IsLoaded || NomeKillerComboBox.SelectedIndex < 0) return;
            Core.WindowControllers.Streak.Killers.AplicarIdiomaDosNomes(NomeKillerComboBox.SelectedIndex == 1
                ? Core.WindowControllers.Streak.Killers.IdiomaEn : Core.WindowControllers.Streak.Killers.IdiomaPt);
            Settings.Default.Save();
        }

        // 3h-11 etapa 5 parte 3: o nome que aparece, na ordem do TemaJanela.Todos
        static readonly string[] NomesTema = { "Clássico", "Flyrie", "Flyrie Grafite", "Flyrie Sangue" };

        // 3h-11 etapa 5 parte 3: troca o tema da janela na hora e grava (como o estilo do overlay). A troca vai pro Dispatcher
        // (Background) pra ninguem tirar o modelo da propria ComboBox no meio do SelectionChanged dela (plano, item 7)
        // poe no seletor o tema que esta aplicado, sem gravar nem aplicar de novo (o "sincronizando" corta o SelectionChanged)
        bool sincronizando;
        void TemaMudou(object sender, System.EventArgs e) => SincronizarTema();
        void SincronizarTema()
        {
            if (Core.Utils.ModoTesteTema.MutSeletor) return; // so teste (--mut-seletor): o seletor volta a nao acompanhar
            int i = System.Array.IndexOf(TemaJanela.Todos, TemaJanela.Atual);
            if (i < 0 || i == TemaComboBox.SelectedIndex) return;
            sincronizando = true;
            try { TemaComboBox.SelectedIndex = i; } finally { sincronizando = false; }
        }

        private void TemaComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (sincronizando || !IsLoaded || TemaComboBox.SelectedIndex < 0 || TemaComboBox.SelectedIndex >= TemaJanela.Todos.Length) return;
            string nome = TemaJanela.Todos[TemaComboBox.SelectedIndex];
            Settings.Default.TemaJanela = nome;
            Settings.Default.Save();
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new System.Action(() => TemaJanela.Aplicar(nome)));
        }

        // 3h-3a: troca o estilo dos overlays na hora (o dicionario de recursos) e grava
        private void EstiloComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!(EstiloComboBox.SelectedItem is string nome) || !IsLoaded) return;
            Settings.Default.EstiloOverlay = nome;
            Settings.Default.Save();
            EstiloOverlay.Aplicar(nome);
        }

        private void InitializeModifiers()
        {
            modifiers.Add(ModifierKeys.None, "-Nenhum-");
            modifiers.Add(ModifierKeys.Alt, "Alt");
            modifiers.Add(ModifierKeys.Control, "Ctrl");
            modifiers.Add(ModifierKeys.Shift, "Shift");
        }

        private void SetModifiers()
        {
            InitializeModifiers();

            ReadModifierComboBox.ItemsSource = modifiers.Values;
            NextModifierComboBox.ItemsSource = modifiers.Values;
            PreviousModifierComboBox.ItemsSource = modifiers.Values;
            CreateScreenshotsComboBox.ItemsSource = modifiers.Values;

            ReadModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.ReadModifier);
            NextModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.NextMapModifier);
            PreviousModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.PreviousMapModifier);
            CreateScreenshotsComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.CreateScreenshotsModifier);

            HideOverlaysButton.IsChecked = Settings.Default.IsHidingOverlaysMode;
            AtalhosForaDoJogoButton.IsChecked = Settings.Default.AtalhosForaDoJogo; // 3h-9a
            XBandejaButton.IsChecked = Settings.Default.XParaBandeja; // 3h-11 etapa 2
        }

        private void SetKeys()
        {
            ReadKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.ReadKey).ToString().ToUpper();
            NextKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.NextMapKey).ToString().ToUpper();
            PreviousKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.PreviousMapKey).ToString().ToUpper();
            CreateScreenshotsTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.CreateScreenshotsKey).ToString().ToUpper();
        }

        private void SetLanguages()
        {
            var languages = FileSystem.GetDownloadedLanguages();
            LanguageComboBox.ItemsSource = languages.Select(x => x.Key);
            LanguageComboBox.SelectedIndex = languages.Select(x => x.Value).ToList().IndexOf(Settings.Default.Language);
        }

        private void LanguageComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (LanguageComboBox.IsVisible)
            {
                var newLanguage = LanguagesManager.GetValue(LanguageComboBox.SelectedItem.ToString());
                Settings.Default.Language = newLanguage;
                Settings.Default.Save();
                ImageReader.Instance.SetEngine();
            }
        }

        private void ReadModifierComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateModifier((ComboBox)sender, HotKeyType.Read);
        }

        private void NextModifierComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateModifier((ComboBox)sender, HotKeyType.NextMap);
        }

        private void PreviousModifierComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateModifier((ComboBox)sender, HotKeyType.PreviousMap);
        }

        private void CreateScreenshotsComboBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            UpdateModifier((ComboBox)sender, HotKeyType.CreateScreenshots);
        }

        private void ReadKeyTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            UpdateKey((TextBox)sender, HotKeyType.Read, e.Key);
        }

        private void NextKeyTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            UpdateKey((TextBox)sender, HotKeyType.NextMap, e.Key);
        }

        private void PreviousKeyTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            UpdateKey((TextBox)sender, HotKeyType.PreviousMap, e.Key);
        }

        private void CreateScreenshotsTextBox_PreviewKeyDown(object sender, KeyEventArgs e)
        {
            UpdateKey((TextBox)sender, HotKeyType.CreateScreenshots, e.Key);
        }

        private void HideOverlays_Checked(object sender, RoutedEventArgs e)
        {
            Settings.Default.IsHidingOverlaysMode = true;
            Settings.Default.Save();
            WindowsServices.Instance.CheckActiveWindow();
        }

        // 3h-9a (item 6): atalhos fora do jogo. A carga da aba marca o botao sem mudar nada (mesmo valor: nao grava)
        private void AtalhosForaDoJogo_Checked(object sender, RoutedEventArgs e) => MudarAtalhosForaDoJogo(true);
        private void AtalhosForaDoJogo_Unchecked(object sender, RoutedEventArgs e) => MudarAtalhosForaDoJogo(false);
        // 3h-11 etapa 2 (item 8): o X manda pra bandeja (ligado de fabrica) ou fecha o app
        private void XBandeja_Checked(object sender, RoutedEventArgs e) => DefinirXBandeja(true);
        private void XBandeja_Unchecked(object sender, RoutedEventArgs e) => DefinirXBandeja(false);
        public static void DefinirXBandeja(bool sim)
        {
            if (Settings.Default.XParaBandeja == sim) return;
            Settings.Default.XParaBandeja = sim;
            Settings.Default.Save();
            Core.Utils.Logger.Info("X manda pra bandeja: " + (sim ? "ligado" : "desligado"));
        }
        private void MudarAtalhosForaDoJogo(bool sim)
        {
            if (Settings.Default.AtalhosForaDoJogo == sim) return;
            Settings.Default.AtalhosForaDoJogo = sim;
            Settings.Default.Save();
            Core.Utils.Logger.Info("Atalhos fora do jogo: " + (sim ? "ligado" : "desligado"));
            WindowsServices.Instance.AtalhosForaDoJogoMudou();
        }

        private void HideOverlays_Unchecked(object sender, RoutedEventArgs e)
        {
            Settings.Default.IsHidingOverlaysMode = false;
            Settings.Default.Save();
            WindowsServices.Instance.CheckActiveWindow();
        }

        private void UpdateModifier(ComboBox comboBox, HotKeyType hotKeyType)
        {
            var settingName = $"{hotKeyType}Modifier";
            var oldModifier = (ModifierKeys)(uint)Settings.Default[settingName];
            var newModifier = modifiers.FirstOrDefault(x => x.Value.Equals(comboBox.SelectedItem.ToString())).Key;

            Settings.Default[settingName] = (uint)newModifier;
            Settings.Default.Save();

            if (newModifier == oldModifier) return;
            Logger.Info($"Modifier for '{hotKeyType}' hotkey is updated");
            Logger.Info($"Old value '{oldModifier}'");
            Logger.Info($"New value '{newModifier}'");
        }

        private void UpdateKey(TextBox textBox, HotKeyType hotKeyType, Key key)
        {
            var settingName = $"{hotKeyType}Key";
            var oldKey = (Keys)(uint)Settings.Default[settingName];
            var newKey = (Keys)KeyInterop.VirtualKeyFromKey(key);

            textBox.Text = KeyboardHook.Instance.GetCharFromKey(newKey).ToString().ToUpper();
            Settings.Default[settingName] = (uint)newKey;
            Settings.Default.Save();

            if (newKey == oldKey) return;
            Logger.Info($"Key for '{hotKeyType}' hotkey is updated");
            Logger.Info($"Old value '{oldKey}'");
            Logger.Info($"New value '{newKey}'");
        }

        // 3h-9c (item 9)
        private void Desinstalar_Click(object sender, RoutedEventArgs e) => Core.Utils.Desinstalador.PedirEApagar();
    }
}
