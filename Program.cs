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
        public static IPAddress user = IPAddress.Loopback;
        public static IPAddress ip_address = IPAddress.Parse("192.168.50.225");//ИЗМЕНИТЬ
        static int port = 67;  //ИЗМЕНИТЬ
        static async Task Main(string[] args)
        {
            await Task.Run(() => ListenAsync());
        }

        //Соединение и получение от сервера сервером
        static async Task ListenAsync()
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
                    await (Task.Run(() => JsonUnPack(doc, stream)));
                }
            }
        }
        //Соединение и отправка на сервер
        static async Task WriterAsync(string _json, NetworkStream stream)
        {
            var bytes = Encoding.UTF8.GetBytes(_json);
            await stream.WriteAsync(bytes);
            await stream.FlushAsync();


        }
        public static async Task JsonUnPack(JsonDocument _json, NetworkStream stream) //распаковка json в обьект класса JsonGet
        {
            try
            {
                var cmd = JsonSerializer.Deserialize<JsonGet>(_json);
                if (cmd is null || string.IsNullOrWhiteSpace(cmd.Module))
                {
                    var ex = new JsonExceptions
                    {
                        id = user.ToString(),
                        message = "JsonException",
                        time = DateTime.Now
                    };
                    string json = JsonSerializer.Serialize(ex);
                    await WriterAsync(json, stream);
                }
                else { await Distribution(cmd);
                    //var ex = new JsonExceptions     //ПРОВЕРКА
                    //{
                    //    id = user.ToString(),
                    //    message = "Yeeeeeee!!!",
                    //    time = DateTime.Now
                    //};
                    //string json = JsonSerializer.Serialize(ex);
                    //await WriterAsync(json, stream);
                }
                
            }
            catch (JsonException)
            {
                var ex = new JsonExceptions
                {
                    id = user.ToString(),
                    message = "JsonException",
                    time = DateTime.Now
                };
                string json = JsonSerializer.Serialize(ex);
                await WriterAsync(json, stream);
            }
        }
        public static async Task Distribution(JsonGet command)
        {
            
        }

    }
}
