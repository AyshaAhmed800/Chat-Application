using Newtonsoft.Json;
using System;
using System.Net.WebSockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using ChatApplication.Models;
namespace ChatApplication.Common;

public sealed class WebSocketMessagingService
{
    private ClientWebSocket? _client;
    private bool isRunning = false;
    private string serverUrl;

    public event Action<string>? Debug;
    public event Action<SilentOps>? SilentOpsReceived;
    public event Action<SilentOps>? PilotReceiptReceived;

    public WebSocketMessagingService(string serverUrl = "ws://127.0.0.1:9006")
    {
        this.serverUrl = serverUrl;
    }

    public async Task StartServer()
    {
        try
        {
            if (isRunning) return;

            _client = new ClientWebSocket();
            await _client.ConnectAsync(new Uri(serverUrl), CancellationToken.None);
            isRunning = true;

            _ = Task.Run(ListenAsync);
            Debug?.Invoke($"WebSocket connected to {serverUrl}");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Failed to connect WebSocket: {ex.Message}");
        }
    }

    public async Task StopServer()
    {
        try
        {
            if (_client != null)
            {
                await _client.CloseAsync(WebSocketCloseStatus.NormalClosure, "Closing", CancellationToken.None);
                _client.Dispose();
            }
            isRunning = false;
            Debug?.Invoke("WebSocket disconnected");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Error stopping WebSocket: {ex.Message}");
        }
    }

    public async Task Send(string json)
    {
        try
        {
            if (_client == null || _client.State != WebSocketState.Open)
            {
                Debug?.Invoke("WebSocket not connected");
                return;
            }

            var bytes = Encoding.UTF8.GetBytes(json);
            var segment = new ArraySegment<byte>(bytes);
            await _client.SendAsync(segment, WebSocketMessageType.Text, true, CancellationToken.None);
            Debug?.Invoke($"Sent via WebSocket: {json.Length} bytes");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Send error: {ex.Message}");
        }
    }

    private async Task ListenAsync()
    {
        var buffer = new byte[4096];

        while (isRunning && _client?.State == WebSocketState.Open)
        {
            try
            {
                var result = await _client.ReceiveAsync(new ArraySegment<byte>(buffer), CancellationToken.None);
                if (result.MessageType == WebSocketMessageType.Close)
                {
                    await _client.CloseAsync(WebSocketCloseStatus.NormalClosure, "", CancellationToken.None);
                    break;
                }

                var message = Encoding.UTF8.GetString(buffer, 0, result.Count);
                await Task.Run(() => ProcessMessage(message));
            }
            catch (Exception ex)
            {
                if (isRunning)
                    Debug?.Invoke($"Listen error: {ex.Message}");
            }
        }
    }

    private void ProcessMessage(string text)
    {
        try
        {
            SilentOps? ops = JsonConvert.DeserializeObject<SilentOps>(text);
            if (ops != null && !string.IsNullOrWhiteSpace(ops.ID))
            {
                SilentOpsReceived?.Invoke(ops);

                if (ops.PilotReceiptResponse.HasValue)
                {
                    PilotReceiptReceived?.Invoke(ops);
                }

                // Send machine receipt back
                var ack = new SilentOps
                {
                    ID = ops.ID,
                    Name = ops.Name,
                    IsSent = true,
                    IsReceivedByMachine = true
                };
                var ackJson = JsonConvert.SerializeObject(ack);
                _ = Send(ackJson);
            }
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Error processing message: {ex.Message}");
        }
    }
}
