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

        [DllImport("user32.dll")]
        public static extern uint MapVirtualKey(uint uCode);

        [DllImport("user32.dll")]
        public static extern int ToUnicodeEx(uint wVirtKey, uint wScanCode, byte[] lpKeyState,
            [Out, MarshalAs(UnmanagedType.LPWStr)] StringBuilder pwszBuff, int cchBuff, uint wFlags, int dwhkl);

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
            var keyboardState = new byte[256];
            GetKeyboardState(keyboardState);
            uint scanCode = MapVirtualKey((uint)virtualKey);
            var stringBuilder = new StringBuilder(2);
            var engLayout = 1033;
            var result = ToUnicodeEx((uint)virtualKey, scanCode, keyboardState, stringBuilder, 5, 0, engLayout);

            if (result != 0 && result != -1) return stringBuilder[0];
            else return ' ';
        }
    }
}
