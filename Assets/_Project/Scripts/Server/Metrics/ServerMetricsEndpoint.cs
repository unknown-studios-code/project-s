// cspell:words Prometheus
using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace ProjectS.Server.Metrics
{
    /// <summary>
    /// Serves GET /metrics in the Prometheus text format on 127.0.0.1, from a background thread, for the agent on the
    /// same host that scrapes it. Each request copies the snapshot the last tick published and formats that copy; the
    /// thread never reads game state or calls a Unity API. Any other path answers 404, any other method 405. Disposing
    /// closes the listener, so a scrape in flight gets a closed connection and the thread ends.
    /// </summary>
    internal sealed class ServerMetricsEndpoint : IDisposable
    {
        private const string MetricsPath = "/metrics";
        private const string ContentType = "text/plain; version=0.0.4; charset=utf-8";
        private const int NotFound = 404;
        private const int MethodNotAllowed = 405;

        private readonly ServerMetricsCollector _collector;
        private readonly HttpListener _listener = new();
        private readonly PrometheusTextWriter _writer = new();
        private readonly List<RejectionSeries> _rejections = new();
        private char[] _characters = Array.Empty<char>();
        private byte[] _body = Array.Empty<byte>();

        public ServerMetricsEndpoint(ServerMetricsCollector collector)
        {
            _collector = collector;
        }

        /// <summary>Starts listening on 127.0.0.1 at <paramref name="port"/> and serving from a background thread.</summary>
        /// <param name="error">Why the endpoint could not start, such as the port being in use; null on success.</param>
        /// <returns>False when the listener could not bind; the server then runs on without metrics.</returns>
        public bool TryStart(int port, out string error)
        {
            _listener.Prefixes.Add(FormattableString.Invariant($"http://127.0.0.1:{port}/"));

            try
            {
                _listener.Start();
            }
            catch (HttpListenerException exception)
            {
                error = CannotListen(port, exception);
                return false;
            }
            catch (SocketException exception)
            {
                error = CannotListen(port, exception);
                return false;
            }

            var thread = new Thread(Serve) { IsBackground = true, Name = "ProjectS metrics endpoint" };
            thread.Start();
            error = null;
            return true;
        }

        public void Dispose()
        {
            _listener.Close();
        }

        private static string CannotListen(int port, Exception exception)
        {
            return FormattableString.Invariant(
                $"The metrics endpoint could not listen on 127.0.0.1:{port} ({exception.Message.Trim()}); the server runs on without metrics."
            );
        }

        private void Serve()
        {
            while (TryGetContext(out HttpListenerContext context))
            {
                try
                {
                    Respond(context);
                }
                catch (HttpListenerException)
                {
                    // The scraper hung up before the answer was written; the next scrape starts over.
                }
                catch (IOException)
                {
                    // The same, reported by the response stream.
                }
            }
        }

        // Closing the listener makes GetContext throw, which is how the thread learns the endpoint stopped.
        private bool TryGetContext(out HttpListenerContext context)
        {
            context = null;

            try
            {
                context = _listener.GetContext();
                return true;
            }
            catch (HttpListenerException)
            {
                return false;
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
            catch (InvalidOperationException)
            {
                return false;
            }
        }

        private void Respond(HttpListenerContext context)
        {
            HttpListenerResponse response = context.Response;
            string path = context.Request.Url.AbsolutePath.TrimEnd('/');

            if (path != MetricsPath)
            {
                response.StatusCode = NotFound;
            }
            else if (context.Request.HttpMethod != "GET")
            {
                response.StatusCode = MethodNotAllowed;
            }
            else
            {
                WriteMetrics(response);
            }

            response.Close();
        }

        private void WriteMetrics(HttpListenerResponse response)
        {
            ServerMetricsSnapshot snapshot = _collector.CopyLatest(_rejections);
            StringBuilder text = _writer.Write(snapshot, _rejections);
            int length = EncodeBody(text);

            response.ContentType = ContentType;
            response.ContentLength64 = length;
            response.OutputStream.Write(_body, 0, length);
        }

        // The buffers grow to the longest text so far and are reused, so a scrape allocates no text or bytes.
        private int EncodeBody(StringBuilder text)
        {
            if (_characters.Length < text.Length)
            {
                _characters = new char[text.Length];
                _body = new byte[Encoding.UTF8.GetMaxByteCount(text.Length)];
            }

            text.CopyTo(0, _characters, 0, text.Length);
            return Encoding.UTF8.GetBytes(_characters, 0, text.Length, _body, 0);
        }
    }
}
