using System;
using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Avalonia;
using DuckHavoc.Models;

namespace DuckHavoc.Services;

internal sealed class HipReceiver(GameSettings settings) : IDisposable
{
    private UdpClient? _client;
    private volatile bool _disposed;

    public async Task ListenAsync(Action<Point?, long> onInput)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        if (_client != null)
            throw new InvalidOperationException("Příjem HIP už běží.");

        using var client = new UdpClient(new IPEndPoint(settings.Address, settings.Port));
        _client = client;
        try
        {
            while (!_disposed)
            {
                var packet = await client.ReceiveAsync().ConfigureAwait(false);
                long received = Stopwatch.GetTimestamp();
                if (HipPacket.TryParse(packet.Buffer, out Point? point))
                    onInput(point, received);
            }
        }
        catch (ObjectDisposedException) when (_disposed) { }
        catch (SocketException) when (_disposed) { }
        catch (OperationCanceledException) when (_disposed) { }
    }

    public void Dispose()
    {
        _disposed = true;
        _client?.Dispose();
    }
}
