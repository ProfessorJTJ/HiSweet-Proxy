using System;
using System.Collections.Generic;
using System.Net.Sockets;
using System.Text;

namespace HiSweet_Proxy
{
    internal class HttpRequest
    {
        public string Method { get; private set; }
        public string Path { get; private set; }
        public string Version { get; private set; }
        public Dictionary<string, string> Headers { get; private set; }
        public string Body { get; private set; }
        public byte[] BodyBytes { get; private set; }

        private readonly NetworkStream _stream;
        public HttpRequest(NetworkStream stream)
        {
            _stream = stream;

            Headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            Body = string.Empty;
            BodyBytes = Array.Empty<byte>();

            // Read the request line and headers (until \r\n\r\n)
            var headerBuilder = new StringBuilder();
            var buffer = new byte[1];
            int matched = 0;

            while (true)
            {
                int bytesRead = stream.Read(buffer, 0, 1);
                if (bytesRead == 0)
                    throw new IOException("Connection closed before headers were fully received.");

                char c = (char)buffer[0];
                headerBuilder.Append(c);

                // Detect the end of headers: \r\n\r\n
                if (c == '\r' && (matched == 0 || matched == 2)) matched++;
                else if (c == '\n' && (matched == 1 || matched == 3)) matched++;
                else matched = 0;

                if (matched == 4) break;
            }

            string headerSection = headerBuilder.ToString();
            string[] lines = headerSection.Split(new[] { "\r\n" }, StringSplitOptions.None);

            // Parse request line: METHOD PATH VERSION
            if (lines.Length == 0 || string.IsNullOrWhiteSpace(lines[0]))
                throw new InvalidDataException("Invalid HTTP request: missing request line.");

            string[] requestLine = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (requestLine.Length < 3)
                throw new InvalidDataException("Invalid HTTP request line: " + lines[0]);

            Method = requestLine[0];
            Path = requestLine[1];
            Version = requestLine[2];

            // Parse headers
            for (int i = 1; i < lines.Length; i++)
            {
                string line = lines[i];
                if (string.IsNullOrEmpty(line)) continue;

                int colonIndex = line.IndexOf(':');
                if (colonIndex <= 0) continue;

                string name = line.Substring(0, colonIndex).Trim();
                string value = line.Substring(colonIndex + 1).Trim();
                Headers[name] = value;
            }

            // Read body if Content-Length is present
            if (Headers.TryGetValue("Content-Length", out string? contentLengthStr) &&
                int.TryParse(contentLengthStr, out int contentLength) &&
                contentLength > 0)
            {
                byte[] bodyBuffer = new byte[contentLength];
                int totalRead = 0;

                while (totalRead < contentLength)
                {
                    int bytesRead = stream.Read(bodyBuffer, totalRead, contentLength - totalRead);
                    if (bytesRead == 0)
                        throw new IOException("Connection closed before the request body was fully received.");
                    totalRead += bytesRead;
                }

                BodyBytes = bodyBuffer;
                Body = Encoding.UTF8.GetString(bodyBuffer);
            }
        }

        public void Respond(
        string text,
        string content_type = "text/html",
        string[]? headers = null,
        int statusCode = 200,
        string? statusText = null)
        {
            Respond(Encoding.UTF8.GetBytes(text), content_type, headers, statusCode, statusText);
        }

        public void Respond(
        byte[] text,
        string content_type = "text/html",
        string[]? headers = null,
        int statusCode = 200,
        string? statusText = null)
        {
            if (statusText == null)
                statusText = GetStatusText(statusCode);

            byte[] bodyBytes = text != null ? text : Array.Empty<byte>();

            var sb = new StringBuilder();
            sb.Append($"HTTP/1.1 {statusCode} {statusText}\r\n");
            sb.Append($"Content-Type: {content_type}\r\n");
            sb.Append($"Content-Length: {bodyBytes.Length}\r\n");
            sb.Append("Connection: close\r\n");

            if (headers != null)
            {
                foreach (string header in headers)
                {
                    if (string.IsNullOrWhiteSpace(header)) continue;
                    sb.Append(header.TrimEnd('\r', '\n'));
                    sb.Append("\r\n");
                }
            }

            sb.Append("\r\n");

            byte[] headerBytes = Encoding.ASCII.GetBytes(sb.ToString());

            try
            {
                _stream.Write(headerBytes, 0, headerBytes.Length);
                if (bodyBytes.Length > 0)
                    _stream.Write(bodyBytes, 0, bodyBytes.Length);
                _stream.Flush();
            }
            catch (IOException)
            {
                // Client disconnected before we could respond — nothing useful to do.
            }
        }

        private static string GetStatusText(int statusCode)
        {
            switch (statusCode)
            {
                case 200: return "OK";
                case 201: return "Created";
                case 204: return "No Content";
                case 301: return "Moved Permanently";
                case 302: return "Found";
                case 304: return "Not Modified";
                case 400: return "Bad Request";
                case 401: return "Unauthorized";
                case 403: return "Forbidden";
                case 404: return "Not Found";
                case 405: return "Method Not Allowed";
                case 500: return "Internal Server Error";
                case 502: return "Bad Gateway";
                case 503: return "Service Unavailable";
                default: return "OK";
            }
        }

        public override string ToString()
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{Method} {Path} {Version}");
            foreach (var h in Headers)
                sb.AppendLine($"{h.Key}: {h.Value}");
            sb.AppendLine();
            sb.AppendLine(Body);
            return sb.ToString();
        }
    }
}
