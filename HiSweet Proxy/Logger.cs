using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class Logger
    {
        public static void WriteLog(string message)
        {
            if (Program._isDebug)
            {
                try
                {
                    File.AppendAllText("logs.txt", message + "\r\n");
                }
                catch
                {

                }
            }
        }
    }
}
