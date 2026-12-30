using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Text;
using Titanium.Web.Proxy.EventArguments;
using Titanium.Web.Proxy.Http;
using static HiSweet_Proxy.HTTP_Requests_Logger;

namespace HiSweet_Proxy
{
    internal class HTTP_Requests_Logger
    {
        private static JArray _pendingRequests = new JArray();

        public enum LogType
        {
            OutGoing = 1,
            Incoming,
            CustomRomLog,
            DeviceLog,
            RegexStatus,
            Exception
        }

        public static async Task AppendLog(LogType Logtype, SessionEventArgs request)
        {
            if (Logtype == LogType.OutGoing)
            {
                await ParseOutgoingRequest(request);
            }
            else
            {
                await ParseIncomingRequest(request);
            }
        }

        private static async Task ParseOutgoingRequest(SessionEventArgs request)
        {
            JArray newRequest = new JArray();
            newRequest.Add(LogType.OutGoing);

            JArray outgoingLog = new JArray();
            string requestURI = request.HttpClient.Request.Url;

            outgoingLog.Add(request.HttpClient.Request.Method);
            outgoingLog.Add(requestURI);
            var headersObj = new JObject();
            foreach (var h in request.HttpClient.Request.Headers)
            {
                if (string.IsNullOrEmpty(h.Name) || h.Name.StartsWith(":"))
                    continue;
                headersObj[h.Name] = h.Value;
            }
            outgoingLog.Add(headersObj);

            if (request.HttpClient.Request.HasBody)
            {
                string reqBody = "{Failed to get}";

                try
                {
                    reqBody = await request.GetRequestBodyAsString();
                    outgoingLog.Add(reqBody);
                    string raw = BuildRawRequest(request.HttpClient.Request, reqBody);
                    outgoingLog.Add(raw);
                    newRequest.Add(outgoingLog);
                    lock (_pendingRequests)
                    {
                        _pendingRequests.Add(newRequest);
                    }
                }
                catch(Exception exc)
                {
                    ExceptionLogger.RegisterException(exc, false);
                }
            }
            else
            {
                try
                {
                    outgoingLog.Add("");
                    string raw = BuildRawRequest(request.HttpClient.Request, "");
                    outgoingLog.Add(raw);
                    newRequest.Add(outgoingLog);
                    lock (_pendingRequests)
                    {
                        _pendingRequests.Add(newRequest);
                    }
                }
                catch (Exception exc)
                {
                    ExceptionLogger.RegisterException(exc, false);
                }
            }
        }

        private static async Task ParseIncomingRequest(SessionEventArgs request)
        {
            JArray newRequest = new JArray();
            newRequest.Add(LogType.Incoming);

            JArray outgoingLog = new JArray();
            string requestURI = request.HttpClient.Request.Url;

            outgoingLog.Add(request.HttpClient.Response.StatusCode);
            outgoingLog.Add(requestURI);
            var headersObj = new JObject();
            foreach (var h in request.HttpClient.Response.Headers)
            {
                if (string.IsNullOrEmpty(h.Name) || h.Name.StartsWith(":"))
                    continue;
                headersObj[h.Name] = h.Value;
            }
            outgoingLog.Add(headersObj);

            var resp = request.HttpClient.Response;
            string ct = resp.ContentType ?? "";
            bool isText = ct.Contains("json") || ct.Contains("text") || ct.Contains("xml");
            if (!resp.HasBody || resp.ContentLength < 0 || resp.ContentLength > 50000 || !isText)
            {
                try
                {
                    outgoingLog.Add("{Skipped}");
                    string raw = BuildResponseRawRequest(request.HttpClient, "");
                    outgoingLog.Add(raw);
                    newRequest.Add(outgoingLog);
                    lock (_pendingRequests)
                    {
                        _pendingRequests.Add(newRequest);
                    }
                }
                catch (Exception exc)
                {
                    ExceptionLogger.RegisterException(exc, false);
                }
            }
            else
            {

                string respBody = "{Failed to get}";
                try
                {
                    respBody = await request.GetResponseBodyAsString();
                    outgoingLog.Add(respBody);
                    string raw = BuildResponseRawRequest(request.HttpClient, "");
                    outgoingLog.Add(raw);
                    newRequest.Add(outgoingLog);
                    lock (_pendingRequests)
                    {
                        _pendingRequests.Add(newRequest);
                    }
                }
                catch (Exception exc)
                {
                    ExceptionLogger.RegisterException(exc, false);
                }

                //string raw = BuildResponseRawRequest(request.HttpClient, "");
                
            }         
        }

        private static string BuildRawRequest(Request request, string reqbody)
        {
            var sb = new StringBuilder();

            // Request line: METHOD /path?query HTTP/1.1
            var uri = new Uri(request.Url);
            var pathAndQuery = uri.PathAndQuery;

            string requestVersion = request.HttpVersion.ToString();

            string version = string.IsNullOrEmpty(requestVersion)
                ? "HTTP/1.1" : (requestVersion.StartsWith("HTTP/") ? requestVersion : "HTTP/" + requestVersion);

            sb.Append($"{request.Method} {pathAndQuery} {version}\r\n");

            // Headers
            foreach (var h in request.Headers)
            {
                if (string.IsNullOrEmpty(h.Name) || h.Name.StartsWith(":"))
                    continue;
                sb.Append($"{h.Name}: {h.Value}\r\n");
            }

            sb.Append("\r\n");

            // Body
            sb.Append(reqbody);
            return sb.ToString();
        }

        private static string BuildResponseRawRequest(HttpWebClient request, string reqbody)
        {
            var sb = new StringBuilder();

            // Request line: METHOD /path?query HTTP/1.1
            var uri = new Uri(request.Request.Url);
            var pathAndQuery = uri.PathAndQuery;

            string responseVersion = request.Response.HttpVersion.ToString();

            string version = string.IsNullOrEmpty(responseVersion)
                ? "HTTP/1.1" : (responseVersion.StartsWith("HTTP/") ? responseVersion : "HTTP/" + responseVersion);

            sb.Append($"{pathAndQuery} {version} {request.Response.StatusCode} {request.Response.StatusDescription}\r\n");

            // Headers
            foreach (var h in request.Response.Headers)
            {
                if (string.IsNullOrEmpty(h.Name) || h.Name.StartsWith(":"))
                    continue;
                sb.Append($"{h.Name}: {h.Value}\r\n");
            }

            sb.Append("\r\n");

            // Body
            sb.Append(reqbody);
            return sb.ToString();
        }

        public static string GetPendingLogs()
        {
            string responseString;
            lock (_pendingRequests)
            {
                _pendingRequests.Add(CustomRomHandler.GetCustomRomDetails());
                _pendingRequests.Add(Regex_Script.GetRegexStatus());
                _pendingRequests.Add(ExceptionLogger.GetPendingExceptions());

                var userDevice = ClientDeviceHandler.GetClientDeviceModel();
                if (userDevice != null)
                {
                    _pendingRequests.Add(userDevice);
                }

                responseString = _pendingRequests.ToString(Newtonsoft.Json.Formatting.None);
                _pendingRequests.Clear();
            }   

            return responseString;
        }
    }
}
