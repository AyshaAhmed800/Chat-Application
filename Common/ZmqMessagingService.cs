using System;
using System.Net;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json;
using NetMQ;
using NetMQ.Sockets;
using ChatApplication.Models; 
namespace ChatApplication.Common;

public sealed class ZmqMessagingService
{
    private PublisherSocket? _publisher;
    private SubscriberSocket? _subscriber;
    private bool isRunning = false;
    private string localIp;
    private int localPort;
    private string remoteIp;
    private int remotePort;

    public event Action<string>? Debug;
    public event Action<SilentOps, IPEndPoint>? SilentOpsReceived;
    public event Action<SilentOps>? PilotReceiptReceived;

    public ZmqMessagingService(string localIp, int localPort, string remoteIp, int remotePort)
    {
        this.localIp = localIp;
        this.localPort = localPort;
        this.remoteIp = remoteIp;
        this.remotePort = remotePort;
    }

    public void StartServer()
    {
        try
        {
            if (isRunning) return;

            // Publisher for sending messages
            _publisher = new PublisherSocket();
            _publisher.Bind($"tcp://{localIp}:{localPort}");

            // Subscriber for receiving messages
            _subscriber = new SubscriberSocket();
            _subscriber.Bind($"tcp://{localIp}:{localPort + 100}");
            _subscriber.SubscribeToAnyTopic();

            isRunning = true;
            _ = Task.Run(ListenAsync);

            Debug?.Invoke($"zMQ server started on {localIp}:{localPort}");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Failed to start zMQ server: {ex.Message}");
        }
    }

    public void StopServer()
    {
        try
        {
            _publisher?.Dispose();
            _subscriber?.Dispose();
            isRunning = false;
            Debug?.Invoke("zMQ server stopped");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Error stopping zMQ server: {ex.Message}");
        }
    }

    public void Send(string json)
    {
        try
        {
            if (_publisher == null)
            {
                _publisher = new PublisherSocket();
                _publisher.Connect($"tcp://{remoteIp}:{remotePort}");
            }
            _publisher.SendFrame(json);
            Debug?.Invoke($"Sent via zMQ: {json.Length} bytes");
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Send error: {ex.Message}");
        }
    }

    private async Task ListenAsync()
    {
        while (isRunning)
        {
            try
            {
                var message = _subscriber?.ReceiveFrameString();
                if (!string.IsNullOrEmpty(message))
                {
                    await Task.Run(() => ProcessMessage(message));
                }
                await Task.Delay(10);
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
                var remoteEndpoint = new IPEndPoint(IPAddress.Parse(remoteIp), remotePort);
                SilentOpsReceived?.Invoke(ops, remoteEndpoint);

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
                Send(ackJson);
            }
        }
        catch (Exception ex)
        {
            Debug?.Invoke($"Error processing message: {ex.Message}");
        }
    }
}
