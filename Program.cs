//ssh @root00.00.00
using Renci.SshNet;
using Renci.SshNet.Messages;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using static System.Net.Mime.MediaTypeNames;


namespace ClientStudent
{
    internal class Program
    {
        static int port = 67;  //ИЗМЕНИТЬ
        static void Main(string[] args)
        {
            
        }

        //Соединение с сервером
        static async Task ListenAsync(string user)
        {
            var listener = new TcpListener(IPAddress.Any, port);
            listener.Start();

            while (true)
            {
                using var client = await listener.AcceptTcpClientAsync();
                using var stream = client.GetStream();
                var buffer = new byte[8192];

                while (true)
                {
                    int read;
                    try { read = await stream.ReadAsync(buffer); }
                    catch { break; }
                    if (read == 0) break;

                    var text = Encoding.UTF8.GetString(buffer, 0, read);

                    using var doc = JsonDocument.Parse(text); // принимает любой JSON
                    await JsonUnPack(doc);
                    // ответ тоже JSON
                    var reply = JsonSerializer.SerializeToUtf8Bytes(new
                    {
                        status = "ok",
                        received = doc.RootElement
                    });

                    await stream.WriteAsync(reply);
                }
            }
        }
        public static async Task JsonUnPack(JsonDocument _json)
        {

        }

    }
}
