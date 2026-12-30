using System.Diagnostics;

namespace HiSweet_Proxy
{
    public partial class Form1 : Form
    {

        private string _version = "1.0.0.0";

        public Form1()
        {
            InitializeComponent();

            this.FormClosing += Form1_FormClosing;

            // manual proxy, open panel on start, httptunnel, enable third proxy, third proxy address
            Layout_Config.Initialize(checkBox2, checkBox1, checkBox3, checkBox4, textBox1);

            Program._titaniumProxy = new TitaniumHandler(7777);
            TunnelTraffic tunnelTraffic = new TunnelTraffic();

            LocalHttpServer.Initialzie();

            this.Load += Form1_Load;

            label2.Text = _version;
        }

        private void Form1_Load(object? sender, EventArgs e)
        {
            if (checkBox1.Checked)
            {
                OpenPanel();
            }
        }

        private void Form1_FormClosing(object? sender, FormClosingEventArgs e)
        {
            Program._titaniumProxy?.Stop();
        }


        private void button1_Click(object sender, EventArgs e)
        {
            OpenPanel();
        }

        private void OpenPanel()
        {
            System.Diagnostics.Process.Start(new ProcessStartInfo
            {
                FileName = "http://127.0.0.1:6969/",
                UseShellExecute = true
            });
        }
    }
}
