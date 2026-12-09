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
            ConfigRaiz.Children.Insert(0, Core.Utils.EscalaOverlay.ControleOcultar()); // 3h-7b: chave geral
            SetLanguages();
            SetModifiers();
            SetKeys();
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
            //NextModifierComboBox.ItemsSource = modifiers.Values;
            //PreviousModifierComboBox.ItemsSource = modifiers.Values;
            CreateScreenshotsComboBox.ItemsSource = modifiers.Values;

            ReadModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.ReadModifier);
            //NextModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.NextMapModifier);
            //PreviousModifierComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.PreviousMapModifier);
            CreateScreenshotsComboBox.SelectedIndex = modifiers.Keys.ToList().IndexOf((ModifierKeys)Settings.Default.CreateScreenshotsModifier);

            HideOverlaysButton.IsChecked = Settings.Default.IsHidingOverlaysMode;
            AtalhosForaDoJogoButton.IsChecked = Settings.Default.AtalhosForaDoJogo; // 3h-9a
        }

        private void SetKeys()
        {
            ReadKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.ReadKey).ToString().ToUpper();
            //NextKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.NextMapKey).ToString().ToUpper();
            //PreviousKeyTextBox.Text = KeyboardHook.Instance.GetCharFromKey((Keys)Settings.Default.PreviousMapKey).ToString().ToUpper();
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
