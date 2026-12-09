using DBDOverlay.Core.Hotkeys;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace DBDOverlay.Core.CustomItems
{
    // 3h-8c parte 3 (achado 7): linha de aviso na aba, com os atalhos que nao vao funcionar (ConflitoAtalhos).
    // Sem nada errado, some. Texto na propria aba: nada de caixa de dialogo no meio da partida.
    public class AvisoAtalhos : TextBlock
    {
        public AvisoAtalhos()
        {
            TextWrapping = TextWrapping.Wrap;
            FontSize = 13;
            Margin = new Thickness(0, 0, 0, 6);
            Foreground = new SolidColorBrush(Color.FromRgb(0xFF, 0x9F, 0x43));
            Atualizar();
            EventHandler h = (s, e) => Dispatcher.BeginInvoke(new Action(Atualizar));
            Loaded += (s, e) => { ConflitoAtalhos.Mudou += h; Atualizar(); };
            Unloaded += (s, e) => ConflitoAtalhos.Mudou -= h;
        }

        private void Atualizar()
        {
            Text = ConflitoAtalhos.Texto;
            Visibility = string.IsNullOrEmpty(Text) ? Visibility.Collapsed : Visibility.Visible;
        }
    }
}
