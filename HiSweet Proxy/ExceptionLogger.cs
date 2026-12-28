using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;

namespace HiSweet_Proxy
{
    internal class ExceptionLogger
    {
        private static JArray _errors = new JArray();

        public static void RegisterException(Exception ex, bool critical = true)
        {
            lock (_errors) {
                string exception_string = ex.Message + ((critical) ? ("\r\n" + ex.StackTrace) : "");
                _errors.Add(exception_string);
            }
        }

        public static JArray GetPendingExceptions()
        {
            lock (_errors)
            {
                JArray output = new JArray();
                output.Add(HTTP_Requests_Logger.LogType.Exception);
                if (_errors.Count > 0)
                {
                    output.Add((JArray)_errors.DeepClone());
                    _errors.Clear();
                }
                return output;
            }
        }
    }
}
