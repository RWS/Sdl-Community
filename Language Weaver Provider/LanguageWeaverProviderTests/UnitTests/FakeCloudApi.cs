using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using LanguageWeaverProvider.Model;

namespace LanguageWeaverProviderTests.UnitTests
{
    /// <summary>Local stand-in for the Cloud API: records each request's path and group, and answers by path.</summary>
    internal sealed class FakeCloudApi : IDisposable
    {
        private readonly HttpListener _listener = new();
        private readonly Func<string, (int Status, string Body)> _respond;

        public FakeCloudApi(Func<string, (int Status, string Body)> respond)
        {
            _respond = respond;
            BaseUri = new Uri($"http://localhost:{GetFreePort()}/");
            _listener.Prefixes.Add(BaseUri.AbsoluteUri);
            _listener.Start();
            _ = ServeAsync();
        }

        public Uri BaseUri { get; }

        public List<(string Path, string Group)> Requests { get; } = [];

        public AccessToken CreateToken(string groupId = null) => new()
        {
            Token = "token",
            TokenType = "Bearer",
            AccountId = "account",
            BaseUri = BaseUri,
            GroupId = groupId
        };

        public void Dispose() => _listener.Close();

        private async Task ServeAsync()
        {
            try
            {
                while (true)
                {
                    var context = await _listener.GetContextAsync();
                    Requests.Add((context.Request.Url.PathAndQuery, context.Request.Headers["X-Group-Id"]));
                    var (status, body) = _respond(context.Request.Url.PathAndQuery);
                    var bytes = Encoding.UTF8.GetBytes(body);
                    context.Response.StatusCode = status;
                    context.Response.OutputStream.Write(bytes, 0, bytes.Length);
                    context.Response.Close();
                }
            }
            catch (Exception ex) when (ex is HttpListenerException or ObjectDisposedException)
            {
            }
        }

        private static int GetFreePort()
        {
            var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            var port = ((IPEndPoint)listener.LocalEndpoint).Port;
            listener.Stop();
            return port;
        }
    }
}