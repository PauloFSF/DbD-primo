using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.Utils;
using DBDOverlay.UI.Windows.Overlays;
using System.Linq;

namespace DBDOverlay.Core.WindowControllers.MapOverlay
{
    public class MapOverlayController
    {
        private bool canBeMoved;
        // 3h-9c: com "Ocultar na minha tela" ligado, o overlay em Mover aparece; mudou, reaplica a opacidade
        public bool CanBeMoved { get => canBeMoved; set { if (canBeMoved == value) return; canBeMoved = value; global::DBDOverlay.Core.Utils.EscalaOverlay.ReaplicarTodas(); } }
        private string realm = string.Empty;
        private string name = string.Empty;
        private readonly int suffixLength = 2;

        private static MapOverlayController instance;
        private static MapOverlayWindow overlay;

        public static MapOverlayController Instance
        {
            get
            {
                if (instance == null) instance = new MapOverlayController();
                return instance;
            }
        }

        public static MapOverlayWindow Overlay
        {
            get
            {
                if (overlay == null) overlay = Core.Utils.GuardaFechar.Ligar(new MapOverlayWindow()); // 3h-8c
                return overlay;
            }
        }

        public void ChangeMap(MapInfo mapInfo)
        {
            if (CanMapOverlayBeApplied(mapInfo))
            {
                realm = mapInfo.Realm;
                name = mapInfo.Name;
                Overlay.ChangeMapImageOverlay(mapInfo);
            }
        }

        public bool CanMapOverlayBeApplied(MapInfo mapInfo)
        {
            return mapInfo != null && !name.Equals(mapInfo.Name);
        }

        public void SwitchMapVariationToNext()
        {
            // 3h-11 etapa 2 (N4): sem mapa lido o nome e vazio e o GetLast dava ArgumentOutOfRangeException no log
            if (string.IsNullOrEmpty(name) || name.Length < suffixLength) { Logger.Info("Map variation: no map read yet"); return; }
            var suffix = name.GetLast(suffixLength);
            suffix = suffix.First().ToString().Equals("_") && suffix.Last().ToString().IsInt()
                ? $"_{suffix.Increment()}" : "_2";

            var newName = suffix.Equals("_2") ? $"{name}{suffix}" : name.Replace(name.GetLast(suffixLength), $"{suffix}");
            var mapInfo = new MapInfo(realm, newName);
            if (mapInfo.HasImage)
            {
                name = newName;
                Logger.Info($"Switching map variation to '{name}'");
                Overlay.ChangeMapImageOverlay(mapInfo);
            }
        }

        public void SwitchMapVariationToPrevious()
        {
            // 3h-11 etapa 2 (N4): sem mapa lido o nome e vazio e o GetLast dava ArgumentOutOfRangeException no log
            if (string.IsNullOrEmpty(name) || name.Length < suffixLength) { Logger.Info("Map variation: no map read yet"); return; }
            var suffix = name.GetLast(suffixLength);
            if (suffix.First().ToString().Equals("_") && suffix.Last().ToString().IsInt())
            {
                if (suffix.Last().ToString().Equals("2"))
                {
                    name = name.RemoveRegex(suffix);
                    Logger.Info($"Switching map variation to '{name}'");
                    Overlay.ChangeMapImageOverlay(new MapInfo(realm, name));
                }
                else
                {
                    name = name.Replace(suffix, $"_{suffix.Decrement()}");
                    Logger.Info($"Switching map variation to '{name}'");
                    Overlay.ChangeMapImageOverlay(new MapInfo(realm, name));
                }
            }
        }

        public void HandleNewMapRecognized(object sender, NewMapEventArgs e)
        {
            e.Log();
            ChangeMap(e.MapInfo);
            // mapa novo na tela de carregamento = partida nova: zera ganchos e timers que sobraram da anterior
            KillerOverlay.KillerOverlayController.Instance.NovaPartidaDetectada();
        }
    }
}
