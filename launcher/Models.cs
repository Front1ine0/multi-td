using System;
using System.IO;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;

namespace MultiTDLauncher
{
    /// <summary>Sunucudaki latest.json dosyasi. publish.ps1 tarafindan uretilir.</summary>
    [DataContract]
    public class Manifest
    {
        [DataMember(Name = "game")] public GameInfo Game { get; set; }
        [DataMember(Name = "launcher")] public LauncherInfo Launcher { get; set; }
    }

    [DataContract]
    public class GameInfo
    {
        [DataMember(Name = "version")] public string Version { get; set; }
        [DataMember(Name = "url")] public string Url { get; set; }
        [DataMember(Name = "sha256")] public string Sha256 { get; set; }
        [DataMember(Name = "size")] public long Size { get; set; }
        /// <summary>Zip acildiktan sonra kaplanan alan (byte). Eski manifestlerde yok.</summary>
        [DataMember(Name = "installSize")] public long InstallSize { get; set; }
        [DataMember(Name = "exe")] public string Exe { get; set; }
        [DataMember(Name = "notes")] public string Notes { get; set; }
        [DataMember(Name = "date")] public string Date { get; set; }
    }

    [DataContract]
    public class LauncherInfo
    {
        [DataMember(Name = "version")] public string Version { get; set; }
        [DataMember(Name = "url")] public string Url { get; set; }
        [DataMember(Name = "sha256")] public string Sha256 { get; set; }
    }

    /// <summary>Bilgisayarda kurulu olan oyun surumu (installed.json).</summary>
    [DataContract]
    public class InstalledInfo
    {
        [DataMember(Name = "version")] public string Version { get; set; }
        [DataMember(Name = "exe")] public string Exe { get; set; }
    }

    /// <summary>Kullanicinin launcher icinden yaptigi secimler (settings.json).</summary>
    [DataContract]
    public class UserSettings
    {
        /// <summary>Oyunun kuruldugu klasor; bos ise varsayilan klasor kullanilir.</summary>
        [DataMember(Name = "gameDir", EmitDefaultValue = false)] public string GameDir { get; set; }
    }

    /// <summary>Istege bagli launcher.json (test icin varsayilanlari ezer).</summary>
    [DataContract]
    public class LauncherConfig
    {
        [DataMember(Name = "manifestUrl")] public string ManifestUrl { get; set; }
        [DataMember(Name = "installDir")] public string InstallDir { get; set; }
        [DataMember(Name = "selfInstall")] public bool? SelfInstall { get; set; }
    }

    public static class Json
    {
        public static T Parse<T>(string text)
        {
            text = (text ?? "").TrimStart('﻿');
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream(Encoding.UTF8.GetBytes(text)))
                return (T)ser.ReadObject(ms);
        }

        public static string Write<T>(T value)
        {
            var ser = new DataContractJsonSerializer(typeof(T));
            using (var ms = new MemoryStream())
            {
                ser.WriteObject(ms, value);
                return Encoding.UTF8.GetString(ms.ToArray());
            }
        }
    }

    public static class Versions
    {
        /// <summary>"1.2" ve "1.2.0" gibi surumleri karsilastirir. a &gt; b ise pozitif.</summary>
        public static int Compare(string a, string b)
        {
            var va = Parse(a);
            var vb = Parse(b);
            return va.CompareTo(vb);
        }

        public static Version Parse(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return new Version(0, 0, 0, 0);
            s = s.Trim().TrimStart('v', 'V');
            var parts = s.Split('.');
            var n = new int[4];
            for (int i = 0; i < 4 && i < parts.Length; i++)
                int.TryParse(parts[i], out n[i]);
            return new Version(n[0], n[1], n[2], n[3]);
        }

        public static string Pretty(Version v)
        {
            return v.Revision > 0 ? v.ToString(4) : v.ToString(3);
        }
    }
}
