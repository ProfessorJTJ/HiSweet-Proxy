namespace HiSweet_Proxy
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        /// 

        public static readonly bool _isDebug = true;

        public static Form1? parentInstance;

        public static bool DisableTunnel = false;

        public static bool tunnelHTTP = false;


        [STAThread]
        static void Main()
        {
            // To customize application configuration such as set high DPI settings or default font,
            // see https://aka.ms/applicationconfiguration.
            ApplicationConfiguration.Initialize();

            parentInstance = new Form1();
            Application.Run(parentInstance);
        }
    }
}