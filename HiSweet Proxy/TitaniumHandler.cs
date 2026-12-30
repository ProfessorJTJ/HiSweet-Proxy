using Newtonsoft.Json.Linq;
using Org.BouncyCastle.Asn1.Ocsp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using Titanium.Web.Proxy;
using Titanium.Web.Proxy.EventArguments;
using Titanium.Web.Proxy.Http;
using Titanium.Web.Proxy.Models;
using Titanium.Web.Proxy.Network;

namespace HiSweet_Proxy
{
    internal class TitaniumHandler
    {
        private ProxyServer proxyServer;

        public class CustomUserData
        {
            public bool is_V1_Applied = false;
        }

        public TitaniumHandler(int port)
        {
            proxyServer = new ProxyServer();

            proxyServer.CertificateManager.CreateRootCertificate();
            proxyServer.CertificateManager.TrustRootCertificate();

            var endpoint = new TransparentProxyEndPoint(
                IPAddress.Any,
                port,
                decryptSsl: true
            );

            //endpoint.GenericCertificateName = "query.hicloud.com";
            endpoint.BeforeSslAuthenticate += Endpoint_BeforeSslAuthenticate;

            var explicitendpoint = new ExplicitProxyEndPoint(IPAddress.Any, 7776, true);

            proxyServer.ConnectionTimeOutSeconds = 20;
            proxyServer.EnableConnectionPool = true;
            proxyServer.EnableTcpKeepAlive = true;

            proxyServer.Logging.Enabled = true;
            proxyServer.Logging.MinimumLevel = Microsoft.Extensions.Logging.LogLevel.Debug;

            proxyServer.Logging.EnableConsole = true;
            proxyServer.Logging.EnableFile = true;

            proxyServer.Logging.FilePath = "proxy-errors.log";
            proxyServer.Logging.MaxFileSizeBytes = 10 * 1024 * 1024;
            proxyServer.Logging.MaxRolledFiles = 5;


            proxyServer.BeforeRequest += ProxyServer_BeforeRequest;
            proxyServer.BeforeResponse += ProxyServer_BeforeResponse;

            proxyServer.ServerCertificateValidationCallback += ProxyServer_ServerCertificateValidationCallback;
            proxyServer.AddEndPoint(endpoint);
            proxyServer.AddEndPoint(explicitendpoint);
            proxyServer.Start();
            // Trust the generated root certificate
   
        }

        private bool IsValidIpPort(string? input)
        {
            if (string.IsNullOrEmpty(input))
                return false;

            string[] parts = input.Split(':');

            return parts.Length == 2 &&
                   IPAddress.TryParse(parts[0], out _) &&
                   int.TryParse(parts[1], out int port) &&
                   port >= 1 && port <= 65535;
        }

        public void SetHttpProxy(string? proxy)
        {
            bool isValid = IsValidIpPort(proxy);

            if (string.IsNullOrEmpty(proxy) || !isValid)
            {
                proxyServer.UpStreamHttpProxy = null;
                proxyServer.UpStreamHttpsProxy = null;
                return;
            }

            int semicolon = proxy.IndexOf(':');
            int port = int.Parse(proxy.Substring(semicolon + 1));
            proxy = proxy.Substring(0, semicolon);

            proxyServer.UpStreamHttpProxy = new ExternalProxy()
            {
                HostName = proxy,
                Port = port
            };

            proxyServer.UpStreamHttpsProxy = new ExternalProxy()
            {
                HostName = proxy,
                Port = port
            };
        }

        private Task Endpoint_BeforeSslAuthenticate(object sender, BeforeSslAuthenticateEventArgs e)
        {
            //e.DecryptSsl = false;

            return Task.CompletedTask;
        }

        private Task ProxyServer_ServerCertificateValidationCallback(object sender, CertificateValidationEventArgs e)
        {
            e.IsValid = true;
            return Task.CompletedTask;
        }

        public void Stop()
        {
            proxyServer.Stop();
        }

        private async Task ProxyServer_BeforeResponse(object sender, SessionEventArgs e)
        {
            string requestURI = e.HttpClient.Request.Url;

            if (e.UserData is TitaniumHandler.CustomUserData data)
            {
                if (data.is_V1_Applied)
                    await CustomRomHandler.Fix_V1_Response(e);
            }

            await Regex_Script.Apply_Regex(e, true);
            await HTTP_Requests_Logger.AppendLog(HTTP_Requests_Logger.LogType.Incoming, e);
        }

        private async Task ProxyServer_BeforeRequest(object sender, SessionEventArgs e)
        {
            string requestURI = e.HttpClient.Request.Url;

            if (requestURI.EndsWith("/addROMV2.txt"))
            {
                await CustomRomHandler.SetRomv2(e);

                return;
            }

           
            await CustomRomHandler.Apply_Custom_Rom(e);
            await Regex_Script.Apply_Regex(e, false);
            await HTTP_Requests_Logger.AppendLog(HTTP_Requests_Logger.LogType.OutGoing, e);

            var req = e.HttpClient.Request;
            if (req.Url.StartsWith("HTTPS://", StringComparison.Ordinal)) // bug in titanium proxy
            {
                await ForwardOverHttps(e);
                return;
            }
        }

        private readonly HttpClient Upstream = new(new HttpClientHandler
        {
            UseProxy = false,
            AllowAutoRedirect = false,
            AutomaticDecompression = DecompressionMethods.None // pass bytes through untouched
        });

        private readonly HashSet<string> Skip = new(StringComparer.OrdinalIgnoreCase)
        {
            "Host", "Connection", "Proxy-Connection", "Proxy-Authorization",
            "Content-Length", "Transfer-Encoding", "Keep-Alive"
        };

        private async Task ForwardOverHttps(SessionEventArgs e)
        {
            var req = e.HttpClient.Request;
            var uri = new UriBuilder(req.Url) { Scheme = Uri.UriSchemeHttps }.Uri;

            var msg = new HttpRequestMessage(new HttpMethod(req.Method), uri);

            if (req.HasBody)
                msg.Content = new ByteArrayContent(await e.GetRequestBody());

            foreach (var h in req.Headers)
            {
                if (Skip.Contains(h.Name)) continue;
                if (!msg.Headers.TryAddWithoutValidation(h.Name, h.Value))
                    msg.Content?.Headers.TryAddWithoutValidation(h.Name, h.Value);
            }

            try
            {
                using var resp = await Upstream.SendAsync(msg);
                byte[] body = await resp.Content.ReadAsByteArrayAsync();

                var headers = new List<HttpHeader>();
                foreach (var h in resp.Headers.Concat(resp.Content.Headers))
                {
                    if (Skip.Contains(h.Key)) continue;
                    headers.Add(new HttpHeader(h.Key, string.Join(", ", h.Value)));
                }

                e.GenericResponse(body, resp.StatusCode, headers);

                await ProxyServer_BeforeResponse(this, e);
            }
            catch (Exception ex)
            {
                e.GenericResponse(ex.Message, HttpStatusCode.BadGateway);
            }
        }
    }
}
