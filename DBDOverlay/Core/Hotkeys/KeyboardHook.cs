using DBDOverlay.Core.Utils;
using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;
using System.Windows.Input;

namespace DBDOverlay.Core.Hotkeys
{
    public sealed class KeyboardHook : IDisposable
    {
        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(int hWnd, int id, uint fsModifiers, uint vk);
        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(int hWnd, int id);

        [DllImport("user32.dll")]
        public static extern bool GetKeyboardState(byte[] lpKeyState);

        // 3h-11 p12: a declaracao de antes tinha so 1 parametro (MapVirtualKey(uCode)) e o tipo do mapa ia lixo
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern uint MapVirtualKeyEx(uint uCode, uint uMapType, IntPtr dwhkl);
        private const uint MAPVK_VK_TO_CHAR = 2;

        [DllImport("user32.dll")]
        public static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
            [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, IntPtr dwhkl);

        [DllImport("user32.dll")]
        private static extern IntPtr GetKeyboardLayout(uint idThread);

        private readonly HotKeyWindow _window = new HotKeyWindow();
        private static KeyboardHook instance;

        public static KeyboardHook Instance
        {
            get
            {
                if (instance == null) instance = new KeyboardHook();
                return instance;
            }
        }

        // Atalho do Windows (RegisterHotKey), sem gancho de teclado: decisao de projeto.
        // Devolve se o Windows aceitou (outro programa pode ja ter a mesma combinacao).
        public bool RegisterHotKey(int id, ModifierKeys modifier, Keys key, Action<object, KeyPressedEventArgs> action)
        {
            if (_window.KeyPressedEvents.ContainsKey(id)) return true;
            bool aceito = RegisterHotKey(_window.Handle.ToInt32(), id, (uint)modifier, (uint)key);
            if (!aceito) Logger.Info($"Hotkey {id} ({modifier} + {key}) was not accepted by Windows (already in use?)");
            aceitos[id] = aceito; // 3h-8c (achado 7): a aba de atalhos le (ConflitoAtalhos)
            _window.KeyPressedEvents.Add(id, delegate (object sender, KeyPressedEventArgs args)
            {
                new EventHandler<KeyPressedEventArgs>(action).Invoke(this, args);
            });
            return aceito;
        }

        // 3h-8c (achado 7): o que o Windows respondeu no ultimo registro de cada atalho (null = nao registrado agora)
        private readonly System.Collections.Generic.Dictionary<int, bool> aceitos = new System.Collections.Generic.Dictionary<int, bool>();
        public bool? Aceito(int id) => _window.KeyPressedEvents.ContainsKey(id) && aceitos.TryGetValue(id, out var a) ? a : (bool?)null;

        // Pergunta ao Windows se a combinacao esta livre: registra com um id de sonda e solta na hora. Falso = outro programa
        // (ou este app, se o atalho ja estiver registrado aqui) tem a combinacao
        public bool Livre(ModifierKeys modifier, Keys key)
        {
            const int sonda = 0xBFF0;
            if (!RegisterHotKey(_window.Handle.ToInt32(), sonda, (uint)modifier, (uint)key)) return false;
            UnregisterHotKey(_window.Handle.ToInt32(), sonda);
            return true;
        }

        // So pro modo de teste: a janela que recebe o WM_HOTKEY
        internal IntPtr JanelaDosAtalhos => _window.Handle;

        public void UnregisterHotKey(int id)
        {
            UnregisterHotKey(_window.Handle.ToInt32(), id);
            _window?.KeyPressedEvents.Remove(id);
            aceitos.Remove(id);
        }

        public void UnregisterAllHotKeys()
        {
            _window.KeyPressedEvents.Keys.ToList().ForEach(UnregisterHotKey);
            _window?.KeyPressedEvents.Clear();
        }

        public void Dispose()
        {
            _window.Dispose();
        }

        public char GetCharFromKey(Keys virtualKey)
        {
            // 3h-11: o layout do teclado do usuario. O 1033 de antes nao e um HKL valido (o ingles seria 0x04090409) e, num PC
            // so com o ABNT2 (0x04160416), nem o ingles esta carregado: o ToUnicodeEx devolvia 0 e a caixa da tecla ficava vazia
            var layout = GetKeyboardLayout(0);
            // 3h-11 p12: MapVirtualKeyEx (VK_TO_CHAR) e nao ToUnicodeEx. O ToUnicodeEx le o acento pendente (tecla morta) que
            // fica no estado de teclado do sistema, de qualquer programa: com um ´ pendente, o R saia "´r" e a caixa mostrava ´.
            // A flag 4 (nao mexer no estado) nao resolve, so deixa de consumir: o acento continua entrando. O MapVirtualKeyEx
            // nao olha esse estado nem o muda. O bit 31 marca tecla morta; a parte de baixo e o caractere
            uint valor = MapVirtualKeyEx((uint)virtualKey, MAPVK_VK_TO_CHAR, layout);
            char c = (char)(valor & 0xFFFF);
            return c == '\0' ? ' ' : char.ToLowerInvariant(c);
        }
    }
}
