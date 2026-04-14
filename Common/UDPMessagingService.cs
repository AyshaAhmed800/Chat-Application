using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using ChatApplication.Common;
using ChatApplication.Models;

namespace ChatApplication.Network;

/// <summary>
/// Provides UDP client/server messaging for JSON telemetry.
/// </summary>
public sealed class UdpMessagingService
{
    private UdpServerWrapper? server;
    private UdpClientWrapper? client;
    private bool isRunning = false;

    private string localIp;
    private int localPort;
    private string remoteIp;
    private int remotePort;

    public event Action<string>? Debug;
    public event Action<string, string>? MessageReceived;
    public event Action<SilentOps, IPEndPoint>? SilentOpsReceived;
    public event Action<SilentOps>? PilotReceiptReceived;

    public UdpMessagingService(string localIp, int localPort, string remoteIp, int remotePort)
    {
        this.localIp = localIp;
        this.localPort = localPort;
        this.remoteIp = remoteIp;
        this.remotePort = remotePort;
    }

    // In UdpMessagingService.cs, change StartServer():
    public void StartServer()
    {
        try
        {
            if (isRunning) return;

            server = new UdpServerWrapper(localIp, localPort, this);
            server.Start();
            isRunning = true;
            Debug?.Invoke($"UDP server started on {localIp}:{localPort}");
        }
        catch (SocketException ex) when (ex.ErrorCode == 10048) // Port in use
        {
            // Try next port automatically
            localPort++;
            Debug?.Invoke($"Port in use, trying port {localPort}");
            StartServer(); // Retry with new port
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Failed to start UDP server: {ex.Message}");
        }
    }

    public void StopServer()
    {
        try
        {
            server?.Stop();
            server?.Dispose();
            client?.Dispose();
            isRunning = false;
            Debug?.Invoke("UDP server stopped");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Error stopping UDP server: {ex.Message}");
        }
    }

    public void Send(string json)
    {
        try
        {
            if (client == null)
            {
                client = new UdpClientWrapper(remoteIp, remotePort, this);
            }
            client.Send(json);
            Debug?.Invoke($"Sent via UDP: {json.Length} bytes");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Send error: {ex.Message}");
        }
    }

    // Server wrapper using raw UdpClient (no NetCoreServer dependency)
    private class UdpServerWrapper : IDisposable
    {
        private readonly UdpClient udpClient;
        private readonly UdpMessagingService parent;
        private readonly IPEndPoint localEndpoint;
        private bool isRunning = false;

        public UdpServerWrapper(string ip, int port, UdpMessagingService parent)
        {
            this.parent = parent;
            localEndpoint = new IPEndPoint(IPAddress.Parse(ip), port);
            udpClient = new UdpClient(localEndpoint);
        }

        public void Start()
        {
            isRunning = true;
            _ = Task.Run(ListenAsync);
        }

        public void Stop()
        {
            isRunning = false;
            try
            {
                udpClient.Close();
            }
            catch { }
        }

        private async Task ListenAsync()
        {
            while (isRunning)
            {
                try
                {
                    var result = await udpClient.ReceiveAsync();
                    var text = Encoding.UTF8.GetString(result.Buffer).TrimEnd('\0');
                    var remoteEndpoint = result.RemoteEndPoint;

                    parent.Debug?.Invoke($"UDP received {text.Length} bytes from {remoteEndpoint}");

                    try
                    {
                        if (string.IsNullOrEmpty(text)) continue;

                        // Try to parse as SilentOps
                        SilentOps? ops = null;
                        try
                        {
                            ops = JsonConvert.DeserializeObject<SilentOps>(text);
                        }
                        catch { ops = null; }

                        if (ops != null && !string.IsNullOrWhiteSpace(ops.ID))
                        {
                            parent.SilentOpsReceived?.Invoke(ops, remoteEndpoint);

                            if (ops.PilotReceiptResponse.HasValue)
                            {
                                parent.PilotReceiptReceived?.Invoke(ops);
                            }

                            // Send machine receipt back
                            try
                            {
                                var ack = new SilentOps
                                {
                                    ID = ops.ID,
                                    Name = ops.Name,
                                    IsSent = true,
                                    IsReceivedByMachine = true
                                };
                                var ackJson = JsonConvert.SerializeObject(ack);
                                var ackBytes = Encoding.UTF8.GetBytes(ackJson);
                                await udpClient.SendAsync(ackBytes, ackBytes.Length, remoteEndpoint);
                                parent.Debug?.Invoke($"Sent machine receipt to {remoteEndpoint}");
                            }
                            catch (Exception ex)
                            {
                                parent.Debug?.Invoke($"Failed to send receipt: {ex.Message}");
                            }
                        }

                        parent.MessageReceived?.Invoke(text, remoteEndpoint.ToString());
                    }
                    catch (Exception ex)
                    {
                        parent.Debug?.Invoke($"Error processing: {ex.Message}");
                    }
                }
                catch (Exception ex)
                {
                    if (isRunning)
                        parent.Debug?.Invoke($"Listen error: {ex.Message}");
                }
            }
        }

        public void Dispose()
        {
            Stop();
            udpClient?.Dispose();
        }
    }

    // Client wrapper
    private class UdpClientWrapper : IDisposable
    {
        private readonly UdpClient udpClient;
        private readonly IPEndPoint remoteEndpoint;
        private readonly UdpMessagingService parent;

        public UdpClientWrapper(string ip, int port, UdpMessagingService parent)
        {
            this.parent = parent;
            remoteEndpoint = new IPEndPoint(IPAddress.Parse(ip), port);
            udpClient = new UdpClient();
        }

        public void Send(string message)
        {
            var bytes = Encoding.UTF8.GetBytes(message);
            udpClient.Send(bytes, bytes.Length, remoteEndpoint);
        }

        public void Dispose()
        {
            udpClient?.Dispose();
        }
    }
}