using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using JSDecryptor.Security;

namespace JSDecryptor.Network
{
    /// <summary>
    /// 创建带 SSRF 连接约束的 HttpClientHandler。
    ///
    /// 只校验 URL 字符串存在 DNS rebinding 的 TOCTOU 窗口：校验时解析到公网 IP，
    /// 请求时 DNS 可能改回内网。这里在真正建立 TCP 连接的回调里重新解析并过滤，
    /// 只允许连接公网地址，HTTP/TLS 仍使用原始 Host，证书校验不受影响。
    /// </summary>
    public static class SafeHttpClientFactory
    {
        public static SocketsHttpHandler CreateHandler()
        {
            return new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                UseCookies = true,
                CookieContainer = new CookieContainer(),
                // 重定向由 SendWithRedirectsAsync 手动跟随，才能逐跳校验。
                AllowAutoRedirect = false,
                // 系统代理可能替我们访问内网地址，直接连接才能保证 ConnectCallback 生效。
                UseProxy = false,
                ConnectCallback = ConnectToPublicAddressAsync
            };
        }

        private static async ValueTask<Stream> ConnectToPublicAddressAsync(
            SocketsHttpConnectionContext context,
            CancellationToken cancellationToken)
        {
            var endpoint = context.DnsEndPoint;
            var host = endpoint.Host.Trim('[', ']');

            IPAddress[] addresses;
            if (IPAddress.TryParse(host, out var literal))
            {
                addresses = [literal];
            }
            else
            {
                addresses = await Dns.GetHostAddressesAsync(host, cancellationToken);
            }

            var publicAddresses = addresses
                .Where(address => !InputValidator.IsPrivateOrReservedAddress(address))
                .ToArray();

            if (publicAddresses.Length == 0)
            {
                throw new HttpRequestException(
                    $"目标 {endpoint.Host} 解析到本地或内部地址，已拒绝连接");
            }

            Exception? lastError = null;
            foreach (var address in publicAddresses)
            {
                var socket = new Socket(address.AddressFamily, SocketType.Stream, ProtocolType.Tcp)
                {
                    NoDelay = true
                };

                try
                {
                    await socket.ConnectAsync(new IPEndPoint(address, endpoint.Port), cancellationToken);
                    return new NetworkStream(socket, ownsSocket: true);
                }
                catch (OperationCanceledException)
                {
                    socket.Dispose();
                    throw;
                }
                catch (SocketException ex)
                {
                    socket.Dispose();
                    lastError = ex;
                }
            }

            throw new HttpRequestException(
                $"无法连接到 {endpoint.Host}: {lastError?.Message}", lastError);
        }
    }
}
