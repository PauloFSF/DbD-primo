using DBDOverlay.Core.Utils;
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Media.Imaging;

namespace DBDOverlay.Core.Extensions
{
    public static class BitmapExtensions
    {
        public static BitmapImage ToBitmapImage(this Bitmap bitmap)
        {
            using (var memory = new MemoryStream())
            {
                bitmap.Save(memory, ImageFormat.Png);
                memory.Position = 0;

                var bitmapImage = new BitmapImage();
                bitmapImage.BeginInit();
                bitmapImage.StreamSource = memory;
                bitmapImage.CacheOption = BitmapCacheOption.OnLoad;
                bitmapImage.EndInit();
                bitmapImage.Freeze();

                return bitmapImage;
            }
        }

        public static Bitmap Resize(this Bitmap bitmap, double scale)
        {
            if (scale == 1) return bitmap;

            var newWidth = bitmap.Width * scale;
            var newHeight = bitmap.Height * scale;
            return Resize(bitmap, newWidth, newHeight);
        }

        public static Bitmap Resize(this Bitmap bitmap, double newWidth, double newHeight)
        {
            var result = new Bitmap((int)newWidth, (int)newHeight);
            using (var graphics = Graphics.FromImage(result))
            {
                graphics.CompositingQuality = CompositingQuality.HighQuality;
                graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
                graphics.SmoothingMode = SmoothingMode.HighQuality;
                graphics.DrawImage(bitmap, 0, 0, (int)newWidth, (int)newHeight);
            }
            return result;
        }

        public static Bitmap ToBlackWhite(this Bitmap bitmap, int thresholdValue, bool isMapText = false)
        {
            var bitmapData = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadWrite, bitmap.PixelFormat);
            int size = bitmapData.Stride * bitmapData.Height;
            byte[] data = new byte[size];
            Marshal.Copy(bitmapData.Scan0, data, 0, size);

            for (int i = 0; i < size; i += 4)
            {
                var totalRGB = data[i] + data[i + 1] + data[i + 2] + (isMapText ? data[i + 3] : 0);
                if (totalRGB <= thresholdValue)
                {
                    data[i] = 0;
                    data[i + 1] = 0;
                    data[i + 2] = 0;
                    if (isMapText) data[i + 3] = 0;
                }
                else
                {
                    data[i] = 255;
                    data[i + 1] = 255;
                    data[i + 2] = 255;
                    if (isMapText) data[i + 3] = 255;
                }
            }
            Marshal.Copy(data, 0, bitmapData.Scan0, data.Length);

            bitmap.UnlockBits(bitmapData);
            return bitmap;
        }

        public static Bitmap PreProcess(this Bitmap bitmap, double scale = 1, int threshold = 400, string imageName = null, bool isMapText = false)
        {
            bitmap = bitmap.Resize(scale).ToBlackWhite(threshold, isMapText);
            if (imageName != null)
            {
                var path = FileSystem.GetImagePath(imageName, edited: true);
                bitmap.Save(path);
                Logger.Info($"Preprocessed image is saved to '{path}'");
            }
            return bitmap;
        }

        public static double Compare(this Bitmap bitmap, Bitmap bitmapToCompare, int thresholdValue = 400)
        {
            var current = bitmap.ToHashList(thresholdValue);
            var toCompare = bitmapToCompare.ToHashList(thresholdValue);
            //var equals = current.Zip(toCompare, (i, j) => i && i == j).Count(x => x);
            var equals = current.Zip(toCompare, (i, j) => i == j).Count(x => x);
            //var equality = equals / (double)current.Where(x => x).ToList().Count;
            var equality = equals / (double)current.Count;
            return equality.Round(2);
        }

        // Comparacao pra icone que precisou ser redimensionado (outra resolucao ou HUD do jogo fora de 100%):
        // o Compare acima conta pixel igual na mesma posicao, e a borda que anda 1 px na reamostragem derruba a nota.
        // Aqui so os pixels brancos contam, com folga de "raio" px: cobertura = brancos de um que tem branco do outro
        // por perto; a nota e a menor das duas coberturas (pedaco vazio da 0, icone com traco a mais ou a menos cai).
        public static double CompararComFolga(this Bitmap bitmap, Bitmap molde, int raio = 1, int thresholdValue = 400)
        {
            if (bitmap.Width != molde.Width || bitmap.Height != molde.Height) return 0;
            var a = bitmap.ToHashList(thresholdValue);
            var b = molde.ToHashList(thresholdValue);
            int w = bitmap.Width, h = bitmap.Height;
            double ca = Cobertura(a, b, w, h, raio), cb = Cobertura(b, a, w, h, raio);
            return Math.Min(ca, cb).Round(2);
        }

        private static double Cobertura(List<bool> de, List<bool> em, int w, int h, int raio)
        {
            int brancos = 0, achados = 0;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (!de[x + y * w]) continue;
                    brancos++;
                    bool achou = false;
                    for (int dy = -raio; dy <= raio && !achou; dy++)
                        for (int dx = -raio; dx <= raio && !achou; dx++)
                        {
                            int xx = x + dx, yy = y + dy;
                            if (xx >= 0 && yy >= 0 && xx < w && yy < h && em[xx + yy * w]) achou = true;
                        }
                    if (achou) achados++;
                }
            return brancos == 0 ? 0 : achados / (double)brancos;
        }

        public static double Find(this Bitmap bitmap, Bitmap bitmapToFind, int thresholdValue = 400)
        {
            var full = bitmap.ToHashMap(thresholdValue);
            var toFind = bitmapToFind.ToHashMap(thresholdValue);
            var width = toFind.GetLength(1);
            var height = toFind.GetLength(0);
            var truePixCount = (double)toFind.Cast<bool>().Where(x => x).ToList().Count;

            double maxEquality = 0.0;
            for (int yShift = 0; yShift < bitmap.Height - bitmapToFind.Height; yShift++)
            {
                for (int xShift = 0; xShift < bitmap.Width - bitmapToFind.Width; xShift++)
                {
                    int equals = 0;
                    for (int y = 0; y < width; y++)
                    {
                        for (int x = 0; x < height; x++)
                        {
                            //if (toFind[x, y] && full[x + xShift, y + yShift] == toFind[x, y]) equals++;
                            if (full[x + xShift, y + yShift] == toFind[x, y]) equals++;
                        }
                    }
                    var equality = equals / (double)toFind.Length;
                    if (equality > maxEquality) maxEquality = equality;
                }
            }
            return maxEquality.Round(2);
        }

        private static List<bool> ToHashList(this Bitmap bitmap, int thresholdValue = 400)
        {
            var hashList = new List<bool>();
            var bitmapData = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height),
                ImageLockMode.ReadWrite, PixelFormat.Format32bppRgb);

            int size = bitmapData.Stride * bitmapData.Height;
            byte[] data = new byte[size];
            Marshal.Copy(bitmapData.Scan0, data, 0, size);

            for (int i = 0; i < size; i += 4)
            {
                var totalRGB = data[i] + data[i + 1] + data[i + 2];
                hashList.Add(totalRGB >= thresholdValue);
            }
            Marshal.Copy(data, 0, bitmapData.Scan0, data.Length);
            bitmap.UnlockBits(bitmapData);
            return hashList;
        }

        private static bool[,] ToHashMap(this Bitmap bitmap, int thresholdValue = 400)
        {
            var width = bitmap.Width;
            var height = bitmap.Height;
            var hashList = bitmap.ToHashList(thresholdValue);
            bool[,] hashmap = new bool[width, height];

            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    hashmap[x, y] = hashList[x + y * width];
                }
            }
            return hashmap;
        }
    }
}
