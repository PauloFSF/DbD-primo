using DBDOverlay.Core.Extensions;
using DBDOverlay.Core.WindowControllers.MapOverlay.Languages;
using DBDOverlay.Properties;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;

namespace DBDOverlay.Core.Utils
{
    public static class FileSystem
    {
        public static readonly string TessData = "Tessdata".ToProjectPath();
        public static readonly string Images = "Images".ToProjectPath();
        private static readonly string png = "png";
        private static readonly string ini = "ini";
        private static readonly string traineddata = "traineddata";
        // 3h-11: o campo ReShade (nome do ini do ReShade) saiu junto com a aba

        public static void CreateDefaultFolders()
        {
            Directory.CreateDirectory(TessData);
            Directory.CreateDirectory(Images);
        }

        public static List<string> GetDownloadedLanguagesAbbs()
        {
            var regex = $@"(?<={TessData.Split(@"\").Last()}\\).*(?=\.{traineddata})";
            var languages = Directory.GetFiles(TessData).Select(x => Regex.Match(x, regex).Value).ToList();
            if (languages.Contains(LanguagesManager.Spa)) languages.Add(LanguagesManager.Mex);
            return languages;
        }

        public static Dictionary<string, string> GetDownloadedLanguages()
        {
            return LanguagesManager.GetOrderedKeyValuePairs(GetDownloadedLanguagesAbbs());
        }

        public static string GetImagePath(string imageName, bool edited = false)
        {
            var path = $@"{Images}\{imageName}.{png}";
            return edited ? path.ReplaceRegex($@"\.{png}", $"_edited.{png}") : path;
        }

        public static string GetImagePath(bool autoMode = false, bool edited = false)
        {
            return GetImagePath(autoMode ? Settings.Default.AutoScreenshotFileName : Settings.Default.ManualScreenshotFileName, edited);
        }

        public static void CreateFile(string filePath)
        {
            if (!File.Exists(filePath)) File.Create(filePath).Dispose();
        }

        public static void DeleteFile(string filePath)
        {
            if (File.Exists(filePath)) File.Delete(filePath);
        }

        // 3h-11 (item 9): GetIniFiles e CopyIniFile eram so do ReShade (saiu); o resto dos .ini fica

        public static bool IniExists(string path)
        {
            return File.Exists($"{path}.{ini}");
        }

        public static string BuildTrainedDataFileFullName(string name)
        {
            return $"{name}.{traineddata}";
        }

        public static bool IsValidFileName(string name)
        {
            if (string.IsNullOrWhiteSpace(name))
                return false;

            if (name.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
                return false;

            if (name.EndsWith(" ") || name.EndsWith("."))
                return false;

            var baseName = Path.GetFileNameWithoutExtension(name)
                               .TrimEnd('.', ' ')
                               .ToUpperInvariant();

            string[] reserved =
            {
                "CON","PRN","AUX","NUL",
                "COM1","COM2","COM3","COM4","COM5","COM6","COM7","COM8","COM9",
                "LPT1","LPT2","LPT3","LPT4","LPT5","LPT6","LPT7","LPT8","LPT9"
            };

            if (reserved.Contains(baseName))
                return false;

            return true;
        }
    }
}
