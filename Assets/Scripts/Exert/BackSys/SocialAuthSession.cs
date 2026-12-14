using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using UnityEngine;

namespace Assets.Scripts.Exert.BackSys
{
    // A callback belongs to this in-memory request only. Cold/stale links cannot log a player in.
    public sealed class SocialAuthSession : IDisposable
    {
        public readonly string Verifier = SocialAuthProtocol.Secret();
        public readonly string State = SocialAuthProtocol.Secret();
        public string Challenge => SocialAuthProtocol.Challenge(Verifier);
        public string ReturnUrl { get; private set; } = SocialAuthProtocol.AppReturn;
        public Task<string> Completion => completion.Task;
        readonly TaskCompletionSource<string> completion = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
        readonly CancellationTokenSource cancel = new CancellationTokenSource();
        TcpListener listener;
        volatile bool disposed;

        public SocialAuthSession()
        {
#if UNITY_EDITOR || UNITY_STANDALONE
            listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            ReturnUrl = "http://127.0.0.1:" + ((IPEndPoint)listener.LocalEndpoint).Port + SocialAuthProtocol.Path;
            _ = Task.Run(Listen);
#elif !UNITY_ANDROID
            throw new PlatformNotSupportedException("SocialPlatformUnsupported");
#endif
            Application.deepLinkActivated += Receive;
            cancel.Token.Register(() => { completion.TrySetCanceled(); listener?.Stop(); });
            cancel.CancelAfter(TimeSpan.FromSeconds(SocialAuthProtocol.LifetimeSeconds));
        }
        void Receive(string url)
        {
            if (disposed || !SocialAuthProtocol.TryReadReturn(url, ReturnUrl, State, out var code, out var error)) return;
            if (error != null) completion.TrySetException(new InvalidOperationException(error));
            else completion.TrySetResult(code);
        }
        async Task Listen()
        {
            try
            {
                while (!cancel.IsCancellationRequested)
                {
                    using (var client = await listener.AcceptTcpClientAsync())
                    using (var stream = client.GetStream())
                    using (var requestTimeout = CancellationTokenSource.CreateLinkedTokenSource(cancel.Token))
                    {
                        requestTimeout.CancelAfter(TimeSpan.FromSeconds(3));
                        var bytes = new byte[4096]; int count = 0;
                        try
                        {
                            while (count < bytes.Length)
                            {
                                int read = await stream.ReadAsync(bytes, count, bytes.Length-count, requestTimeout.Token);
                                if (read == 0) break;
                                count += read;
                                if (Encoding.ASCII.GetString(bytes, 0, count).Contains("\r\n\r\n")) break;
                            }
                            string request = Encoding.ASCII.GetString(bytes, 0, count).Split('\n')[0].TrimEnd('\r');
                            var parts = request.Split(' ');
                            string url = parts.Length == 3 && parts[0] == "GET" && parts[1].StartsWith(SocialAuthProtocol.Path+"?", StringComparison.Ordinal)
                                ? ReturnUrl.Substring(0, ReturnUrl.Length-SocialAuthProtocol.Path.Length) + parts[1] : "";
                            bool valid = SocialAuthProtocol.TryReadReturn(url, ReturnUrl, State, out _, out _);
                            string nonce = SocialAuthProtocol.Secret();
                            var body = Encoding.UTF8.GetBytes(valid
                                ? "<!doctype html><html lang=ko><meta charset=utf-8><meta name=viewport content=\"width=device-width,initial-scale=1\"><title>매직쿠션 인증</title><h2>인증 결과를 게임에 전달했습니다.</h2><p>게임으로 돌아가 주세요. 자동으로 닫히지 않으면 이 창을 닫아도 됩니다.</p><script nonce=\""+nonce+"\">history.replaceState(null,'',location.pathname);setTimeout(function(){window.close();},300);</script></html>"
                                : "Invalid callback");
                            var header = Encoding.ASCII.GetBytes("HTTP/1.1 " + (valid ? "200 OK" : "400 Bad Request") + "\r\nContent-Type: text/html; charset=utf-8\r\nCache-Control: no-store\r\nReferrer-Policy: no-referrer\r\nContent-Security-Policy: default-src 'none'; script-src 'nonce-"+nonce+"'; frame-ancestors 'none'; base-uri 'none'\r\nConnection: close\r\nContent-Length: " + body.Length + "\r\n\r\n");
                            await stream.WriteAsync(header, 0, header.Length, requestTimeout.Token);
                            await stream.WriteAsync(body, 0, body.Length, requestTimeout.Token);
                            if (valid) { Receive(url); return; }
                        }
                        catch (Exception ex) when (ex is OperationCanceledException || ex is System.IO.IOException) { }
                    }
                }
            }
            catch (Exception ex) when (ex is SocketException || ex is ObjectDisposedException)
            { if (!disposed) completion.TrySetException(new InvalidOperationException("SocialCallbackUnavailable")); }
        }
        public void Dispose()
        {
            if (disposed) return;
            disposed = true;
            Application.deepLinkActivated -= Receive;
            cancel.Cancel(); listener?.Stop(); cancel.Dispose();
        }
    }
}
