using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Media3D;

namespace DBDOverlay.Core.Utils
{
    // 3h-9a (item 5): a rodinha do mouse nao fica presa num controle de dentro.
    //   - Rolagem de dentro (a grade dos killers da aba Streak, uma lista) que ja chegou no fim (ou no inicio) passa a
    //     rodinha pra rolagem de fora (a pagina). Antes ela segurava a rodinha mesmo sem ter mais pra onde ir.
    //   - Caixa de escolha (ComboBox) fechada nao segura a rodinha: a pagina rola. Aberta, a lista dela rola como sempre.
    // Vale pra todas as janelas do app (manipulador de classe, ligado uma vez).
    public static class Rodinha
    {
        private static bool ligada;

        public static void Ligar()
        {
            if (ligada) return;
            ligada = true;
            EventManager.RegisterClassHandler(typeof(ScrollViewer), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(NaRolagem));
            EventManager.RegisterClassHandler(typeof(ComboBox), UIElement.PreviewMouseWheelEvent, new MouseWheelEventHandler(NaCaixa));
        }

        private static void NaRolagem(object sender, MouseWheelEventArgs e)
        {
            var sv = (ScrollViewer)sender;
            if (e.Handled || e.Delta == 0) return;
            if (MaisPerto(e.OriginalSource as DependencyObject) != sv) return; // so a rolagem mais de dentro decide
            bool aindaRola = e.Delta > 0 ? sv.VerticalOffset > 0.5 : sv.VerticalOffset < sv.ScrollableHeight - 0.5;
            if (aindaRola) return;
            Passar(sv, e);
        }

        private static void NaCaixa(object sender, MouseWheelEventArgs e)
        {
            var cb = (ComboBox)sender;
            if (e.Handled || e.Delta == 0 || cb.IsDropDownOpen) return;
            Passar(cb, e);
        }

        // Manda a rodinha pra rolagem de fora (a partir do pai de 'de'); sem rolagem de fora, nao mexe em nada
        private static void Passar(DependencyObject de, MouseWheelEventArgs e)
        {
            var pai = Pai(de);
            while (pai != null && !(pai is UIElement)) pai = Pai(pai);
            if (pai == null || MaisPerto(pai) == null) return;
            e.Handled = true;
            ((UIElement)pai).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent, Source = de });
        }

        private static ScrollViewer MaisPerto(DependencyObject d)
        {
            while (d != null)
            {
                if (d is ScrollViewer sv) return sv;
                d = Pai(d);
            }
            return null;
        }

        private static DependencyObject Pai(DependencyObject d)
        {
            if (d is Visual || d is Visual3D) return VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d);
            return LogicalTreeHelper.GetParent(d);
        }
    }
}
