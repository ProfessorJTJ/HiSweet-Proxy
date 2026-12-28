using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace HiSweet_Proxy
{
    internal class LocalHttpServer
    {
        public static void Initialzie()
        {
            Thread runnerThread = new Thread(() =>
            {
                runner();
            }) { IsBackground = true };

            runnerThread.Start();
        }

        private static void runner()
        {
            TcpListener listener = new TcpListener(IPAddress.Any, 6969);
            listener.Start();

            while (true)
            {
                TcpClient tcpClient = listener.AcceptTcpClient();

                new Thread(() =>
                {
                    HandleTCP(tcpClient);
                })
                { IsBackground= true }.Start();
            }
        }


        private static void HandleTCP(TcpClient client)
        {
            NetworkStream networkStream = client.GetStream();
            while (true)
            {
                try
                {
                    HttpRequest httpRequest = new HttpRequest(networkStream);
                    if (HandleDirectories(httpRequest))
                        continue;

                    if (!HandleMethods(httpRequest))
                        httpRequest.Respond(JSONResponse(404, "Not found"), "application/json");
                    
                }
                catch
                {
                    break;
                }
                
            }

            try
            {
                client.Dispose();
            }
            catch
            {

            }
        }

        private static bool HandleDirectories(HttpRequest httpRequest)
        {
            if (httpRequest.Path == "/")
            {
                httpRequest.Respond(ResponsesDefiner.Index());
                return true;
            }
            if (httpRequest.Path == "/script.js")
            {
                httpRequest.Respond(ResponsesDefiner.JS(), "text/javascript");
                return true;
            }

            if (httpRequest.Path == "/style.css")
            {
                httpRequest.Respond(ResponsesDefiner.CSS(), "text/css");
                return true;
            }

            if (httpRequest.Path == "/alert.mp3")
            {
                httpRequest.Respond(ResponsesDefiner.AUDIO(), "audio/mpeg");
                return true;
            }

            if (httpRequest.Path == "/favicon.ico")
            {
                httpRequest.Respond(ResponsesDefiner.FAVICO(), "image/x-icon");
                return true;
            }

            return false;
        }

        private static bool HandleMethods(HttpRequest httpRequest)
        {
            if (httpRequest.Path == "/LOGS")
            {
                httpRequest.Respond(HTTP_Requests_Logger.GetPendingLogs(), "application/json");
                return true;
            }

            if (httpRequest.Path == "/GETCLIPBOARD")
            {
                string clipboard = "";
                Program.parentInstance?.Invoke(new Action(() => { clipboard = Clipboard.GetText(); }));
                httpRequest.Respond(clipboard, "text/html");
                return true;
            }

            if (httpRequest.Path == "/SETCUSTOMROM")
            {
                CustomRomHandler.SetPanelCustomRom(httpRequest.Body);
                httpRequest.Respond(JSONResponse(200, "OK"), "application/json");
                return true;
            }

            if (httpRequest.Path == "/SETREGEX")
            {
                bool setRegexResult = Regex_Script.ParseScript(httpRequest.Body);
                string resp = setRegexResult ? "OK" : "NO";
                int regexStatus = setRegexResult ? 200 : 400;

                httpRequest.Respond(JSONResponse(regexStatus, "OK"), "application/json");
                return true;
            }

            if (httpRequest.Path == "/EXIT")
            {
                httpRequest.Respond(JSONResponse(200, "OK"), "application/json");
                Program.parentInstance?.Invoke(new Action(() =>
                {
                    Program.parentInstance?.Close();
                }));
                return true;
            }

            if (httpRequest.Path == "/SETUP")
            {
                HiSuitePatcher hiSuitePatcher = new HiSuitePatcher();
                var patch = hiSuitePatcher.StartPatch();
                httpRequest.Respond(JSONResponse(200, patch.ToString()), "application/json");
                return true;
            }

            if (httpRequest.Path == "/SETUPHONOR")
            {
                HiSuitePatcher hiSuitePatcher = new HiSuitePatcher();
                var patch = hiSuitePatcher.StartPatch(true);
                httpRequest.Respond(JSONResponse(200, patch.ToString()), "application/json");
                return true;
            }

            return false;
        }

        private class ResponsesDefiner
        {
            public static string Index()
            {
                if (!File.Exists("html/index.html"))
                    return "ERROR!";

                return File.ReadAllText("html/index.html");
            }

            public static string JS()
            {
                if (!File.Exists("html/script.js"))
                    return "ERROR!";

                return File.ReadAllText("html/script.js");
            }

            public static string CSS()
            {
                if (!File.Exists("html/style.css"))
                    return "ERROR!";

                return File.ReadAllText("html/style.css");
            }

            public static byte[] AUDIO()
            {
                if (!File.Exists("html/alert.mp3"))
                    return Encoding.UTF8.GetBytes("ERROR!");

                return File.ReadAllBytes("html/alert.mp3");
            }

            public static byte[] FAVICO()
            {
                if (!File.Exists("html/favicon.ico"))
                    return Encoding.UTF8.GetBytes("ERROR!");

                return File.ReadAllBytes("html/favicon.ico");
            }
        }

        private static string JSONResponse(int status, string message)
        {
            JObject obj = new JObject();
            obj["stats"] = status;
            obj["message"] = message;

            return obj.ToString(Newtonsoft.Json.Formatting.None);
        }
    }
}
