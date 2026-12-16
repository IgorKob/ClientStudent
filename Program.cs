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
        public static IPAddress ip_address = IPAddress.Parse("192.168.88.199");//ИЗМЕНИТЬ
        static int port = 67;  //ИЗМЕНИТЬ
        static async Task Main(string[] args)
        {
            await Task.Run(() => ListenAsync("IpAddress"));
        }

        //Соединение и получение от сервера сервером
        static async Task ListenAsync(string user)
        {
            var listener = new TcpListener(ip_address, port);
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
                    await (Task.Run(() => JsonUnPack(doc)));
                }
            }
        }
        //Соединение и отправка на сервер
        static async Task WriterAsync(JsonDocument json)
        {
            using var client = new TcpClient();
            await client.ConnectAsync(ip_address, port);
            using NetworkStream stream = client.GetStream();
            using var writer = new StreamWriter(stream, leaveOpen: false);
            //await writer.WriteAsync   //ИЗМЕНИТЬ(разобраться как отправить json и отправить)


        }
        public static async Task JsonUnPack(JsonDocument _json) //распаковка json в обьект класса JsonGet
        {
            try
            {
                var cmd = JsonSerializer.Deserialize<JsonGet>(_json);
                if (cmd is null || string.IsNullOrWhiteSpace(cmd.Module))
                {
                    //var reply = JsonSerializer.SerializeToUtf8Bytes(new
                    //{
                    //    status = "ok",
                    //    received = doc.RootElement
                    //});
                    //ИЗМЕНИТЬ(создать json с сообщением об ошибке и передать его в WriterAsync())

                }
                else {Task.Run(() => Distribution(cmd));}
                
            }
            catch (JsonException)
            {
                //ИЗМЕНИТЬ(отправлять серверу ошибку)
            }
        }
        public static async Task Distribution(JsonGet command)
        {
            
        }

    }
}
