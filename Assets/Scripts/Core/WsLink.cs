using System;
using System.Collections.Concurrent;
using System.IO;
using System.Net.WebSockets;
using System.Threading;
using System.Threading.Tasks;

namespace RuneTrap.Core
{
    // The encrypted connection to the ranked server. Every message is one WebSocket frame: type byte, then data.
    public class WsLink : IChannel
    {
        const int MaxMessage = 64000;
        readonly ConcurrentQueue<byte[]> inbox = new ConcurrentQueue<byte[]>();
        readonly BlockingCollection<byte[]> outbox = new BlockingCollection<byte[]>();
        readonly CancellationTokenSource stop = new CancellationTokenSource();
        readonly ClientWebSocket socket = new ClientWebSocket();
        volatile bool closed, open;

        public bool Closed { get { return closed; } }
        public bool Open { get { return open && !closed; } }

        public WsLink(string url, string token)
        {
            socket.Options.SetRequestHeader("Authorization", "Bearer " + token);
            socket.Options.KeepAliveInterval = TimeSpan.FromSeconds(10);
            Task.Run(() => Run(new Uri(url)));
        }

        async Task Run(Uri url)
        {
            try
            {
                using (var limit = CancellationTokenSource.CreateLinkedTokenSource(stop.Token))
                {
                    limit.CancelAfter(10000);
                    await socket.ConnectAsync(url, limit.Token).ConfigureAwait(false);
                }
                open = true;
                Task send = Task.Run(() => SendLoop());
                var buffer = new byte[8192];
                var whole = new MemoryStream();
                while (socket.State == WebSocketState.Open)
                {
                    WebSocketReceiveResult r = await socket.ReceiveAsync(new ArraySegment<byte>(buffer), stop.Token).ConfigureAwait(false);
                    if (r.MessageType == WebSocketMessageType.Close) break;
                    whole.Write(buffer, 0, r.Count);
                    if (whole.Length > MaxMessage) break;
                    if (!r.EndOfMessage) continue;
                    if (whole.Length > 0 && inbox.Count < 600) inbox.Enqueue(whole.ToArray());
                    whole.SetLength(0);
                }
            }
            catch (Exception) { }           // any network problem simply closes the link; the game then reconnects
            closed = true;
            stop.Cancel();
            socket.Dispose();
        }

        async Task SendLoop()
        {
            try
            {
                foreach (byte[] m in outbox.GetConsumingEnumerable(stop.Token))
                    await socket.SendAsync(new ArraySegment<byte>(m), WebSocketMessageType.Binary, true, stop.Token).ConfigureAwait(false);
                await socket.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, "", stop.Token).ConfigureAwait(false);
            }
            catch (Exception) { stop.Cancel(); }
        }

        public void Send(Msg type, byte[] data, bool droppable = false)
        {
            if (closed || outbox.IsAddingCompleted || (droppable && outbox.Count > 4)) return;
            var m = new byte[data.Length + 1];
            m[0] = (byte)type;
            Buffer.BlockCopy(data, 0, m, 1, data.Length);
            try { outbox.Add(m); } catch (InvalidOperationException) { }
        }

        public bool Read(out byte[] message) { return inbox.TryDequeue(out message); }

        public void Close()
        {
            if (!open) { stop.Cancel(); closed = true; return; }
            try { outbox.CompleteAdding(); } catch (ObjectDisposedException) { }
        }
    }
}
