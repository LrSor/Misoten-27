using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;

namespace Sawada.Cordex.ScreenShare
{
    // Short HTTP requests only; Unity API calls stay on the main thread.
    // TcpListener avoids HttpListener's Windows URL reservation requirement.
    public sealed class SCREEN_SHARE_SERVER : IDisposable
    {
        private readonly object m_gate = new object();
        private readonly HashSet<TcpClient> m_clients = new HashSet<TcpClient>();
        private readonly string m_key = Guid.NewGuid().ToString("N");
        private readonly byte[] m_page;
        private readonly TcpListener m_listener;
        private readonly Thread m_thread;
        private byte[] m_frame;
        private long m_frameNumber;
        private long m_requests;
        private bool m_stopFlag;
        public int Port { get; }
        public long FrameRequests => Interlocked.Read(ref m_requests);

        public SCREEN_SHARE_SERVER(int port)
        {
            m_page = Encoding.UTF8.GetBytes(PAGE);
            m_listener = new TcpListener(IPAddress.Any, port);
            try
            {
                m_listener.Start(8);
                Port = ((IPEndPoint)m_listener.LocalEndpoint).Port;
                m_thread = new Thread(AcceptClients) { IsBackground = true, Name = "Sawada screen viewer" };
                m_thread.Start();
            }
            catch { m_listener.Stop(); throw; }
        }

        public string GetUrl(string address) => "http://" + address + ":" + Port + "/?key=" + m_key;

        public void Publish(byte[] frame)
        {
            lock (m_gate)
            {
                if (m_stopFlag) return;
                m_frame = frame;
                m_frameNumber++;
            }
        }

        private void AcceptClients()
        {
            while (true)
            {
                TcpClient client;
                try { client = m_listener.AcceptTcpClient(); }
                catch (SocketException) { return; }
                catch (ObjectDisposedException) { return; }
                catch (InvalidOperationException) { return; } // Stopped before the thread entered Accept.
                lock (m_gate)
                {
                    if (m_stopFlag) { client.Close(); return; }
                    if (m_clients.Count >= 8) { client.Close(); continue; }
                    m_clients.Add(client);
                }
                ThreadPool.QueueUserWorkItem(_ => ServeClient(client));
            }
        }

        private void ServeClient(TcpClient client)
        {
            try
            {
                client.ReceiveTimeout = 2000;
                client.SendTimeout = 2000;
                client.NoDelay = true;
                using (var stream = client.GetStream())
                {
                    // Bounded headers and a total read deadline also cover incomplete requests.
                    var header = new List<byte>();
                    var deadline = DateTime.UtcNow.AddSeconds(2);
                    while (header.Count < 8192 && DateTime.UtcNow < deadline)
                    {
                        int value = stream.ReadByte();
                        if (value < 0) return;
                        header.Add((byte)value);
                        int count = header.Count;
                        if (count >= 4 && header[count - 4] == 13 && header[count - 3] == 10 &&
                            header[count - 2] == 13 && header[count - 1] == 10) break;
                    }
                    string request = Encoding.ASCII.GetString(header.ToArray());
                    if (!request.EndsWith("\r\n\r\n", StringComparison.Ordinal)) return;
                    string[] parts = request.Split(new[] { '\r', '\n' }, 2)[0].Split(' ');
                    if (parts.Length != 3 || parts[0] != "GET")
                    { Respond(stream, "405 Method Not Allowed", "text/plain", Encoding.UTF8.GetBytes("GET only")); return; }
                    if (!Uri.TryCreate("http://localhost" + parts[1], UriKind.Absolute, out var uri)) return;
                    bool accessFlag = false;
                    foreach (string pair in uri.Query.TrimStart('?').Split('&'))
                        if (pair == "key=" + m_key) accessFlag = true;
                    if (!accessFlag)
                    { Respond(stream, "403 Forbidden", "text/plain", Encoding.UTF8.GetBytes("Scan the current QR code on the PC.")); return; }
                    if (uri.AbsolutePath == "/")
                        Respond(stream, "200 OK", "text/html; charset=utf-8", m_page);
                    else if (uri.AbsolutePath == "/frame.jpg")
                    {
                        byte[] frame;
                        long frameNumber;
                        lock (m_gate) { frame = m_frame; frameNumber = m_frameNumber; }
                        Interlocked.Increment(ref m_requests);
                        if (frame == null)
                            Respond(stream, "503 Service Unavailable", "text/plain", Encoding.UTF8.GetBytes("Waiting for the Game view."));
                        else Respond(stream, "200 OK", "image/jpeg", frame, frameNumber);
                    }
                    else Respond(stream, "404 Not Found", "text/plain", Array.Empty<byte>());
                }
            }
            catch (IOException) { }
            catch (SocketException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                lock (m_gate) m_clients.Remove(client);
                client.Close();
            }
        }

        private static void Respond(NetworkStream stream, string status, string contentType, byte[] body, long frameNumber = 0)
        {
            byte[] header = Encoding.ASCII.GetBytes("HTTP/1.1 " + status + "\r\nContent-Type: " + contentType +
                "\r\nContent-Length: " + body.Length + "\r\nCache-Control: no-store\r\nConnection: close" +
                "\r\nX-Content-Type-Options: nosniff\r\nX-Frame-Number: " + frameNumber + "\r\n\r\n");
            stream.Write(header, 0, header.Length);
            stream.Write(body, 0, body.Length);
        }

        public void Dispose()
        {
            lock (m_gate)
            {
                if (m_stopFlag) return;
                m_stopFlag = true;
                m_listener.Stop();
                foreach (var client in m_clients) client.Close();
                m_frame = null;
            }
            if (m_thread != null && m_thread != Thread.CurrentThread) m_thread.Join(500);
        }

        private const string PAGE = @"<!doctype html>
<html lang='ja'><meta charset='utf-8'>
<meta name='viewport' content='width=device-width,initial-scale=1,viewport-fit=cover'>
<title>Unity Cube / 画面配信テスト</title>
<style>
body{margin:0;background:#101827;color:#edf3ff;font:16px system-ui,sans-serif;text-align:center}
header{padding:16px}h1{font-size:20px;margin:0 0 8px}p{margin:6px;color:#b9cbe4}
img{display:block;width:100%;height:auto;max-height:80vh;object-fit:contain}
button{padding:10px 18px;margin:12px;border:0;border-radius:8px;font-size:16px}
</style>
<header><h1>Unity Cube / 画面配信テスト</h1>
<p id='status' role='status' aria-live='polite'>PCに接続しています…</p>
<p>PCのCubeと時刻が動いているか見比べてください。</p></header>
<img id='screen' alt='PCで実行中のUnityゲーム画面'>
<button id='full'>全画面表示</button>
<script>
const status=document.getElementById('status'), screen=document.getElementById('screen');
const key=new URLSearchParams(location.search).get('key');
let previousUrl=null, previousFrame=null, lastChange=performance.now();
const sleep=ms=>new Promise(resolve=>setTimeout(resolve,ms));
async function refresh(){
  for(;;){
    if(document.hidden){await sleep(400);continue;}
    const controller=new AbortController(), timeout=setTimeout(()=>controller.abort(),5000);
    try{
      const response=await fetch('/frame.jpg?key='+encodeURIComponent(key)+'&t='+Date.now(),
        {cache:'no-store',signal:controller.signal});
      if(response.status===403){status.textContent='PCの新しいQRコードを読み直してください。';return;}
      if(!response.ok)throw new Error('waiting');
      const blob=await response.blob();
      const frame=response.headers.get('X-Frame-Number');
      if(frame!==previousFrame){previousFrame=frame;lastChange=performance.now();}
      const url=URL.createObjectURL(blob);
      screen.src=url;
      if(previousUrl)URL.revokeObjectURL(previousUrl);
      previousUrl=url;
      status.textContent=performance.now()-lastChange>3000
        ?'映像の更新が止まっています。PCのGameタブと再生状態を確認してください。'
        :'接続中 / フレーム '+frame+' / '+new Date().toLocaleTimeString();
    }catch(error){status.textContent='映像待ち・再接続中：PCの再生状態、Wi-Fi、通信許可を確認してください。';}
    finally{clearTimeout(timeout);}
    await sleep(100);
  }
}
document.getElementById('full').onclick=async()=>{
  if(document.documentElement.requestFullscreen){try{await document.documentElement.requestFullscreen();}catch(error){}}
  else status.textContent='この端末では横向き表示で画面を広く見られます。';
};
refresh();
</script></html>";
    }
}
