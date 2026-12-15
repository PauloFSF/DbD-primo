using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using Cursors = System.Windows.Input.Cursors;
using DBDOverlay.Images.Maps;
using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.Windows;
using System;
using System.Drawing;
using DBDOverlay.Properties;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;

namespace DBDOverlay.UI.Windows.Overlays
{
    public partial class MapOverlayWindow : Window
    {
        public int DefaultStyle { get; set; }
        public double DefaultRatio { get; private set; } = 1.1;
        public Rectangle DefaultRect { get; set; } = new Rectangle(0, 0, 200, 220);
        public Rectangle CurrentRect { get; set; }

        public MapOverlayWindow()
        {
            InitializeComponent();
            Core.Utils.ArrastoLimitado.Ligar(this); // 3h-10a (item 4)
            SetOverlaySettings();
            AddImageMapOverlay(new MapInfo(MapNamesContainer.Empty));
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            DefaultStyle = WindowsServices.Instance.SetWindowExTransparent(this);
        }

        public void SetOverlayVisible(bool isVisible)
        {
            if (!Settings.Default.IsMapOverlayOpened) return;
            if (isVisible) Show();
            else Hide();
        }

        private void SetOverlaySettings()
        {
            // 3h-8c: formato errado ou fora de toda tela -> padrao (antes, formato errado derrubava o app)
            CurrentRect = Core.Utils.PosicaoSalva.Ler(Settings.Default.MapOverlayRect, "mapa", out var salvo) ? salvo : DefaultRect;
            Height = CurrentRect.Height;
            Width = CurrentRect.Width;
            // 3h-10c (L1#10): os limites partem do tamanho padrao (200x220), nao do tamanho com que abriu; antes, quem abria com
            // 450x495 ficava com minimo 225x248 e o "Restaurar tamanho" nao voltava a 200x220. O tamanho salvo nunca fica fora
            MinHeight = Math.Min(DefaultRect.Height / 2.0, Height);
            MinWidth = Math.Min(DefaultRect.Width / 2.0, Width);
            MaxHeight = Math.Max(DefaultRect.Height * 3.0, Height);
            MaxWidth = Math.Max(DefaultRect.Width * 3.0, Width);

            Opacity = Core.Utils.EscalaOverlay.Opacidade(this, Settings.Default.MapOverlayOpacity / 100.0); // 3h-7b
            Left = CurrentRect.X;
            Top = CurrentRect.Y;
        }

        private void OverlayMouseDown(object sender, MouseButtonEventArgs e)
        {
            Cursor = Cursors.SizeAll;
            DragMove();
        }

        private void OverlayMouseUp(object sender, MouseButtonEventArgs e)
        {
            Cursor = Cursors.Hand;
            SavePosition();
        }

        public void SavePosition()
        {
            CurrentRect = new Rectangle(Left.Round(), Top.Round(), CurrentRect.Width, CurrentRect.Height);
            Settings.Default.MapOverlayRect = $"{CurrentRect.X},{CurrentRect.Y},{CurrentRect.Width},{CurrentRect.Height}";
            Settings.Default.Save();
        }

        public void SaveSize()
        {
            CurrentRect = new Rectangle(CurrentRect.X, CurrentRect.Y, Width.Round(), Height.Round());
            Settings.Default.MapOverlayRect = $"{CurrentRect.X},{CurrentRect.Y},{CurrentRect.Width},{CurrentRect.Height}";
            Settings.Default.Save();
        }

        public void ResetPosition()
        {
            Left = DefaultRect.X;
            Top = DefaultRect.Y;
            SavePosition();
        }

        public void ResetSize()
        {
            Height = DefaultRect.Height;
            Width = DefaultRect.Width;
            SaveSize();
        }

        public void ChangeMapImageOverlay(MapInfo mapInfo)
        {
            AddImageMapOverlay(mapInfo);
        }

        public void AtualizarGrade()
        {
            Mapa.GradeLigada = Settings.Default.MostrarGradeMapa;
        }

        private void AddImageMapOverlay(MapInfo mapInfo)
        {
            var recurso = mapInfo.ResourceName;
            var analise = default(AnaliseMapa);
            System.Windows.Media.ImageSource fonte;
            var bruto = MapImages.ResourceManager.GetObject(recurso) as Bitmap;
            // Cartão de espera (Empty/NotReady, ou mapa sem imagem, que mostra o NotReady) fica sem grade
            bool cartao = bruto == null || recurso == MapNamesContainer.Empty || recurso == MapNamesContainer.NotReady;
            using (var imagem = bruto ?? MapImages.NotReady)
            {
                if (!cartao) analise = AnaliseMapa.ObterDoCache(recurso, imagem);
                fonte = imagem.ToBitmapImage();
            }
            Mapa.Definir(fonte, analise, Settings.Default.MostrarGradeMapa);
        }
    }
}
