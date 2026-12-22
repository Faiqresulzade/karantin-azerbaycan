// Karantin Azərbaycan - oyunçunun kimliyi (hesab yoxdur): telefonda bir dəfə yaradılan gizli kod (oyundan düşüb qayıdanda
// və host dəyişəndə öz yerini tapmaq üçün) və istəyə görə ləqəb. Kod heç yerə göndərilmir, yalnız eyni otaqdakı hosta gedir.
using System.Text;
using UnityEngine;

namespace BakuQuarantine.Core
{
    public static class PlayerIdentity
    {
        public const int MaxName = 12;
        static string _id, _name;

        public static string Id
        {
            get
            {
                if (!string.IsNullOrEmpty(_id)) return _id;
                _id = PlayerPrefs.GetString("bq_pid", "");
                if (_id.Length != 32) { _id = System.Guid.NewGuid().ToString("N"); PlayerPrefs.SetString("bq_pid", _id); PlayerPrefs.Save(); }
                return _id;
            }
        }

        /// <summary>Ləqəb; boşdursa oyunçu personajının adı ilə görünür.</summary>
        public static string Name
        {
            get { return _name ??= Clean(PlayerPrefs.GetString("bq_name", "")); }
            set { _name = Clean(value); PlayerPrefs.SetString("bq_name", _name); PlayerPrefs.Save(); }
        }

        /// <summary>Test: bir kompüterdə iki proses eyni PlayerPrefs-i paylaşır - kimlik ayrılsın.</summary>
        public static void Override(string id, string name) { _id = id; _name = Clean(name); }

        /// <summary>Rəngli mətn teqləri, ayırıcı və idarə simvolları atılır, uzunluq 12 hərf.</summary>
        public static string Clean(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "";
            var sb = new StringBuilder(MaxName);
            foreach (char c in s.Trim())
            {
                if (char.IsControl(c) || char.IsSurrogate(c) || c == '<' || c == '>' || c == '|' || c == ';' || c == '\\') continue;
                if (sb.Length >= MaxName) break;
                sb.Append(c);
            }
            return sb.ToString().Trim();
        }
    }
}
