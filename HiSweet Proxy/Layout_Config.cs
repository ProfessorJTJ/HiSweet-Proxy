using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class Layout_Config
    {
        private static readonly string Dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "HiSweet_Proxy");

        private static CheckBox[]? _checkboxes;

        public static void Initialize(CheckBox manualproxy, CheckBox panelonStart, CheckBox httpTunnel)
        {
            if (!Directory.Exists(Dir))     
                Directory.CreateDirectory(Dir);
            

            string configFile = Dir + @"\config.txt";
            if (!File.Exists(configFile))
            {
                File.WriteAllLines(configFile, new string[] { "0", "0", "0" });
            }

            string[] data = File.ReadAllLines(configFile);

            int manualProx = 0;
            if (int.TryParse(data[0], out manualProx))
            {
                manualproxy.Checked = manualProx > 0;
                Program.DisableTunnel = manualproxy.Checked;
            }

            int panelon = 0;
            if (int.TryParse(data[1], out panelon))
            {
                panelonStart.Checked = panelon > 0;
            }

            // http tunnel
            int tunnhttp = 0;
            if (data.Length > 2 && int.TryParse(data[2], out tunnhttp))
            {
                httpTunnel.Checked = tunnhttp > 0;
                Program.DisableTunnel = httpTunnel.Checked;
            }

            manualproxy.CheckedChanged += SaveConfiguration;
            panelonStart.CheckedChanged += SaveConfiguration;
            httpTunnel.CheckedChanged += SaveConfiguration;

            _checkboxes = new CheckBox[] { manualproxy, panelonStart, httpTunnel };
        }

        private static void SaveConfiguration(object? sender, EventArgs e)
        {
            string configFile = Dir + @"\config.txt";
            if (_checkboxes == null)
            {
                File.WriteAllLines(configFile, new string[] { "0", "0", "0" });
                return;
            }

            Program.DisableTunnel = _checkboxes[0].Checked;
            Program.tunnelHTTP = _checkboxes[2].Checked;

            File.WriteAllLines(configFile, new string[] { _checkboxes[0].Checked ? "1" : "0", _checkboxes[1].Checked ? "1" : "0", _checkboxes[2].Checked ? "1" : "0" });
        }
    }
}
