using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class Decompressor
    {
        public static string DeCompress(string s)
        {
            var b64 = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789-_";
            var b64d = new Dictionary<char, int>();
            for (var i = 0; i < 64; i++)
            {
                b64d[b64[i]] = i;
            }
            var d = new Dictionary<int, string>();
            var num = 256;
            string word = ((char)((b64d[s[0]] + (b64d[s[1]] << 6) + (b64d[s[2]] << 12)) - 0x18)).ToString();
            var prev = word;
            var o = new List<char>();
            o.AddRange(word);

            for (var i = 3; i < s.Length; i += 3)
            {
                int key = (b64d[s[i]] + (b64d[s[i + 1]] << 6) + (b64d[s[i + 2]] << 12));
                word = key < 256 ? ((char)(key - 0x18)).ToString() : d.ContainsKey(key) ? d[key] : (word + word[0]);
                o.AddRange(word);

                d[num++] = prev + word[0];
                prev = word;
                if (num == (1 << 18) - 1)
                {
                    d.Clear();
                    num = 256;
                }
            }
            return String.Join("", o);
        }
    }
}
