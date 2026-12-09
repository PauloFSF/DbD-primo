using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.Utils;
using DBDOverlay.Core.WindowControllers.KillerOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;
using DBDOverlay.Images.Maps;
using DBDOverlay.Images.SurvivorStates;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Tesseract;
using ImageFormat = System.Drawing.Imaging.ImageFormat;
using PixelFormat = System.Drawing.Imaging.PixelFormat;
using Rectangle = System.Drawing.Rectangle;

namespace DBDOverlay.Core.ImageProcessing
{
    public class ImageReader
    {
        public event EventHandler<UpdateImageEventArgs> UpdatinghooksImage;
        private int width;
        private int height;
        private readonly double maxScaleManual = 3;
        private readonly double maxScaleAuto = 1.0;
        private readonly double scaleStepManual = 1;
        private readonly double scaleStepAuto = 0.5;

        private readonly int maxThresholdForAuto = 750;
        private readonly int maxThresholdForManual = 400;
        private readonly int minThreshold = 300;
        private readonly int thresholdStep = 50;

        private readonly long operationTime = 200L;
        private string text = string.Empty;
        private int hooksThreshold;

        private TesseractEngine engine;
        private static ImageReader instance;

        public static ImageReader Instance
        {
            get
            {
                if (instance == null) instance = new ImageReader();
                return instance;
            }
        }

        public void Initialize()
        {
            SetScreenBounds();
            SetEngine();
            SetHooksThreshold(Settings.Default.HooksThreshold);
        }

        public void SetEngine()
        {
            engine?.Dispose();
            engine = new TesseractEngine(FileSystem.TessData, LanguagesManager.ConvertMexToSpa(Settings.Default.Language));
        }

        public MapInfo GetMapInfo(bool autoMode = false)
        {
            var log = !autoMode;
            if (log) Logger.Info($"=============== Start getting map info ===============");
            var watch = Stopwatch.StartNew();
            var bitmap = CreateFromScreenArea(autoMode ? RectType.Auto : RectType.Manual, log);

            var maxScale = autoMode ? maxScaleAuto : maxScaleManual;
            var scaleStep = autoMode ? scaleStepAuto : scaleStepManual;
            for (double scale = 1; scale <= maxScale; scale += scaleStep)
            {
                for (int threshold = autoMode ? maxThresholdForAuto : maxThresholdForManual; threshold >= minThreshold; threshold -= thresholdStep)
                {
                    if (log) Logger.Info($"===== Size = {scale}, Threshold = {threshold} =====");
                    var saveName = autoMode ? null : Settings.Default.ManualScreenshotFileName;
                    RecognizeText(bitmap.PreProcess(scale, threshold, saveName, true), log);
                    if (IsMapTextCorrect(autoMode))
                    {
                        if (log) Logger.Info("Map text is correct");
                        var mapInfo = ConvertTextToMapInfo(autoMode, log);
                        if (mapInfo.HasImage)
                        {
                            if (log) Logger.Info("Map has image file");
                            watch.Stop();
                            var time = watch.ElapsedMilliseconds;
                            mapInfo.Scale = scale;
                            mapInfo.Threshold = threshold;
                            mapInfo.Time = time;
                            if (log) Logger.Info($"=============== Finish getting map info ===============");
                            if (log) Logger.Info($"=============== ({time} ms) ===============");
                            bitmap.Dispose();
                            return mapInfo;
                        }
                        if (scale == maxScale)
                        {
                            if (log) Logger.Warn($"Map file for '{mapInfo.FullName}' doesn't exist");
                        }
                    }
                    else
                    {
                        if (log) Logger.Warn("Incorrect map text:");
                        if (log) Logger.Warn(text);
                    }
                }
            }
            watch.Stop();
            if (log) Logger.Info($"=============== Finish getting map info ===============");
            if (log) Logger.Info($"=============== ({watch.ElapsedMilliseconds} ms) ===============");
            bitmap.Dispose();

            var delay = (int)(operationTime - watch.ElapsedMilliseconds);
            if (delay > 0) Thread.Sleep(delay);
            return null;
        }

        public void HandleSurvivors(bool is2v8Mode = false, bool saveImages = false)
        {
            var watch = Stopwatch.StartNew();
            var initBitmap = CreateFromScreenArea(is2v8Mode ? RectType.Survivors2v8 : RectType.Survivors, false);
            if (saveImages) UpdatinghooksImage?.Invoke(this, new UpdateImageEventArgs(initBitmap, hooksThreshold));
            var bitmap = initBitmap.PreProcess(threshold: hooksThreshold, imageName: saveImages ? "survivors_area" : null);

            var amostras = AnalisarArea(bitmap, is2v8Mode, saveImages);
            for (int i = 0; i < amostras.Count; i++)
            {
                KillerOverlayController.Instance.Amostra(i, amostras[i].Gancho, amostras[i].Finais);
            }
            bitmap.Dispose();
            watch.Stop();

            var delay = (int)(operationTime - watch.ElapsedMilliseconds);
            if (delay > 0) Thread.Sleep(delay);
        }

        public sealed class AmostraIcone
        {
            public double Gancho;
            public Dictionary<string, double> Finais;
        }

        // Corta a area dos sobreviventes (ja em preto e branco) em N fatias, tira o quadradinho do icone de cada uma
        // e compara com os moldes. O pedaco e redimensionado pro tamanho do molde antes de comparar: o original
        // comparava pixel a pixel com tamanhos diferentes fora de 1920x1080 (e com a HUD do jogo abaixo de 100%),
        // e a comparacao cortava a lista mais longa calada.
        // As chaves "Sacrificed", "Escaped", "Dead" sao nomes de molde, nao texto de tela: nao traduzir.
        public List<AmostraIcone> AnalisarArea(Bitmap bitmap, bool is2v8Mode, bool saveImages = false)
        {
            int survCount = is2v8Mode ? 8 : 4;
            var width = bitmap.Width;
            var height = bitmap.Height / survCount;
            var statusRectMulti = GetRectMultiplier(is2v8Mode ? RectType.State2v8 : RectType.State);
            var srcRect = GetRect(statusRectMulti, width, height);
            var molde = is2v8Mode ? SurvivorStates.Hooked2v8_0 : SurvivorStates.Hooked;
            var destRect = new Rectangle(0, 0, molde.Width, molde.Height);
            // em 1920x1080 com HUD 100% o pedaco ja tem o tamanho do molde: comparacao do original, sem mudar nada
            bool redimensiona = srcRect.Width != destRect.Width || srcRect.Height != destRect.Height;
            var lista = new List<AmostraIcone>();

            for (int i = 0; i < survCount; i++)
            {
                using (var piece = new Bitmap(destRect.Width, destRect.Height))
                {
                    using (Graphics graphics = Graphics.FromImage(piece))
                    {
                        graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBilinear;
                        graphics.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;
                        graphics.DrawImage(bitmap, destRect, srcRect, GraphicsUnit.Pixel);
                    }

                    var hookComparison = is2v8Mode
                        ? new[] { SurvivorStates.Hooked2v8_0, SurvivorStates.Hooked2v8_1, SurvivorStates.Hooked2v8_2, SurvivorStates.Hooked2v8_3, SurvivorStates.Hooked2v8_4 }.Max(m => Nota(piece, m, redimensiona))
                        : new[] { SurvivorStates.Hooked, SurvivorStates.Hooked2, SurvivorStates.Hooked3 }.Max(m => Nota(piece, m, redimensiona));

                    if (saveImages)
                    {
                        piece.Save(FileSystem.GetImagePath($"survivor_{i}"), ImageFormat.Png);
                        Logger.Info($"--- Survivor {i} 'Hooked' image similarity = {hookComparison * 100} %");
                    }

                    var escapedComparison = is2v8Mode
                        ? new[] { SurvivorStates.Escaped_2v8_0, SurvivorStates.Escaped_2v8_1, SurvivorStates.Escaped_2v8_2, SurvivorStates.Escaped_2v8_3 }.Max(m => Nota(piece, m, redimensiona))
                        : Nota(piece, SurvivorStates.Escaped, redimensiona);

                    var sacrificedComparison = is2v8Mode
                        ? new[] { SurvivorStates.Sacrificed_2v8_0, SurvivorStates.Sacrificed_2v8_1, SurvivorStates.Sacrificed_2v8_2, SurvivorStates.Sacrificed_2v8_3 }.Max(m => Nota(piece, m, redimensiona))
                        : Math.Max(Nota(piece, SurvivorStates.Sacrificed, redimensiona), Nota(piece, SurvivorStates.Sacrificed2, redimensiona));

                    lista.Add(new AmostraIcone
                    {
                        Gancho = hookComparison,
                        Finais = new Dictionary<string, double>
                        {
                            { "Sacrificed", sacrificedComparison },
                            { "Escaped", escapedComparison },
                            { "Dead", Nota(piece, SurvivorStates.Dead, redimensiona) }
                        }
                    });
                }
                srcRect.Y += height;
            }
            return lista;
        }

        public Rectangle GetRect(RectType rectType, int w = 0, int h = 0)
        {
            return GetRect(GetRectMultiplier(rectType), w, h);
        }

        public Rectangle GetRect(RectMultiplier rectMultiplier, int w = 0, int h = 0)
        {
            if (w == 0) w = width;
            if (h == 0) h = height;
            var imageWidth = (w * rectMultiplier.Width).Round();
            var imageHeight = (h * rectMultiplier.Height).Round();
            return new Rectangle((w * rectMultiplier.X).Round(), (h * rectMultiplier.Y).Round(), imageWidth, imageHeight);
        }

        public void SetHooksThreshold(int value)
        {
            hooksThreshold = value;
        }

        private void SetScreenBounds()
        {
            var bounds = Screen.PrimaryScreen?.Bounds;
            if (bounds != null)
            {
                width = bounds.Value.Width;
                Logger.Info($"Screen width = {width}");
                height = bounds.Value.Height;
                Logger.Info($"Screen height = {height}");
            }
            else
            {
                Logger.Error("Screen bounds was not found");
            }
        }

        private Bitmap CreateFromScreenArea(RectType rectType, bool save = true)
        {
            var rect = GetRect(rectType);
            var bitmap = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppRgb);
            var graphics = Graphics.FromImage(bitmap);
            graphics.CopyFromScreen(rect.Left, rect.Top, 0, 0, rect.Size);
            graphics.Dispose();

            if (save)
            {
                var path = FileSystem.GetImagePath();
                bitmap.Save(path, ImageFormat.Png);
                Logger.Info($"Image is saved to '{path}'");
                Logger.Info($"Area coordinates: x={rect.Left}, y={rect.Top}");
            }
            return bitmap;
        }

        private RectMultiplier GetRectMultiplier(RectType rectType)
        {
            switch (rectType)
            {
                case RectType.Manual: return new RectMultiplier(0.34, 0.8, 0.32, 0.08);
                case RectType.Auto: return new RectMultiplier(0.04, 0.81, 0.56, 0.05);
                case RectType.Gear: return new RectMultiplier(0.0472, 0.918, 0.0228, 0.0394);
                case RectType.Survivors: return NaEscalaDaHud(new RectMultiplier(0.04, 0.38, 0.055, 0.326));
                case RectType.Survivors2v8: return NaEscalaDaHud(new RectMultiplier(0.048, 0.186, 0.03, 0.524));
                case RectType.State: return new RectMultiplier(0.32, 0.25, 0.31, 0.5);
                case RectType.State2v8: return new RectMultiplier(0.134, 0.236, 0.64, 0.522);
                default: return null;
            }
        }

        private static double Nota(Bitmap piece, Bitmap molde, bool redimensiona)
            => redimensiona ? piece.CompararComFolga(molde, 2) : piece.Compare(molde);

        // Multiplicadores sao fracoes da tela (altura da tela = 1). Escala da HUD do jogo: Partida.cs, EscalaHud.
        private static RectMultiplier NaEscalaDaHud(RectMultiplier r)
        {
            var v = EscalaHud.Aplicar(r.X, r.Y, r.Width, r.Height, 1.0, Settings.Default.EscalaHud);
            return new RectMultiplier(v[0], v[1], v[2], v[3]);
        }

        private void RecognizeText(Bitmap bitmap, bool log = true)
        {
            var watch = Stopwatch.StartNew();
            var pixImage = PixConverter.ToPix(bitmap);
            SetText(pixImage);
            watch.Stop();
            if (log) Logger.Info($"Text from image is recognized ({watch.ElapsedMilliseconds} ms)");
        }

        private void SetText(Pix pixImage)
        {
            Page page;
            try
            {
                page = engine.Process(pixImage);
            }
            catch (InvalidOperationException)
            {
                SetEngine();
                page = engine.Process(pixImage);
            }
            text = page.GetText();
            page.Dispose();
        }

        private bool IsMapTextCorrect(bool autoMode = false)
        {
            return autoMode
                ? text.Length > 5 && text.ContainsRegex(@"\w")
                : text.Length > 5 && text.Contains('\n') && text.ContainsRegex(" - ");
        }

        private MapInfo ConvertTextToMapInfo(bool autoMode = false, bool log = true)
        {
            var mapInfo = autoMode ? ConvertStartTextToMapInfo() : ConvertEscTextToMapInfo();
            if (log) Logger.Info($"Map info: realm = {mapInfo.Realm}, name = {mapInfo.Name}");
            return mapInfo;
        }

        private MapInfo ConvertEscTextToMapInfo()
        {
            var res = text.Split(" - ");
            var realm = res[0].RemoveRegex("'").Replace(" ", "_").ToUpper();
            var mapName = res[1].Split('\n')[0].RemoveRegex("'").Replace(" ", "_").ToUpper();
            return new MapInfo(realm, HandleBadhamIssues(mapName));
        }

        private MapInfo ConvertStartTextToMapInfo()
        {
            var mapName = text.RemoveRegex(@"\n|'|\.").Replace(" ", "_").RemoveRegex(@"^_{1,}").ToUpper();
            return new MapInfo(HandleBadhamIssues(mapName, false), true);
        }

        private string HandleBadhamIssues(string mapName, bool log = true)
        {
            var tessWicknessPattern = @"(I|L|\||1|!)";
            var badhamSuffixPattern = $"_{tessWicknessPattern}{{1,3}}$";

            if (mapName.ContainsRegex(badhamSuffixPattern))
            {
                var oldMapName = mapName;
                var suffix = Regex.Match(mapName, badhamSuffixPattern).Value.Replace("|", @"\|");
                mapName = $"{mapName.RemoveRegex(suffix)}{suffix.ReplaceRegex(tessWicknessPattern, "I")}".RemoveRegex(@"\\");

                if (log) Logger.Info("Specific symbols are replaced");
                if (log) Logger.Info($"Old map name: '{oldMapName}'");
                if (log) Logger.Info($"New map name: '{mapName}'");
            }
            mapName = ReplaceSymbol(mapName, "№", "IV", log);
            mapName = ReplaceSymbol(mapName, @"\/", "V", log);
            return mapName;
        }

        private string ReplaceSymbol(string mapName, string oldString, string newString, bool log = true)
        {
            if (!mapName.EndsWith(oldString)) return mapName;
            if (oldString.StartsWith(@"\")) oldString = $@"\{oldString}";
            mapName = mapName.ReplaceRegex(oldString, newString);
            if (log) Logger.Info($"'{oldString}' symbol is replaced with '{newString}'");
            return mapName;
        }
    }
}
