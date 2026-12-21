//ip - 48.102.49.100
//port - 7443
using Microsoft.Extensions.Hosting;
using Renci.SshNet;
using Renci.SshNet.Messages;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using static System.Net.Mime.MediaTypeNames;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ReflectionIPAddress;

namespace ClientStudent
{
    public class Program
    {
        
        public static IPAddress ip_address = IPAddress.Parse("48.102.49.100");//ИЗМЕНИТЬ
        static int port = 7443;  //ИЗМЕНИТЬ
        public static string user = "user";
        static async Task Main(string[] args)
        {
            //var services = new PublicAddressReflectionServices()
            //    .AddService<IpifyService>()
            //    .AddService<SeeIPService>()
            //    .AddService<IP6MeService>();
            //var user = await services.ReflectIPv4Async();

        //    var host = Host.CreateDefaultBuilder(args)
        //.UseWindowsService()
        //.ConfigureServices(s => s.AddHostedService<AgentWorker>())
        //.Build();

        //    await host.RunAsync();                        // ← строка 6: запускаем
            while (true)
            {
                await ListenAsync();
            }
        }

        //Соединение и получение от сервера сервером
        public static async Task ListenAsync(/*CancellationToken ct*/ )
        {
            while (/*!ct.IsCancellationRequested*/ true)
            {
                try
                {
                    using var client = new TcpClient();
                    await client.ConnectAsync(ip_address, port);
                    using var stream = client.GetStream();
                    var buffer = new byte[8192];

                    while (true)
                    {
                        int read;
                        try { read = await stream.ReadAsync(buffer/*, ct*/); }
                        catch { break; }
                        if (read == 0) break;

                        var text = Encoding.UTF8.GetString(buffer, 0, read);

                        using var doc = JsonDocument.Parse(text); // принимает любой JSON
                        await (Task.Run(() => JsonUnPack(doc, stream)));
                    }
                }
                catch(JsonException)
                {
                    //var ex = new JsonExceptions
                    //{
                    //    id = user.ToString(),
                    //    message = "JsonException",
                    //    time = DateTime.Now.ToString()
                    //};
                    //string json = JsonSerializer.Serialize(ex);
                    //await WriterAsync(json, stream);
                }
                catch
                {
                    await Task.Delay(5000); // сервер недоступен / обрыв — ждём и переподключаемся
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
                        time = DateTime.Now.ToString()
                    };
                    string json = JsonSerializer.Serialize(ex);
                    await WriterAsync(json, stream);
                }
                else { await Distribution(cmd);
                    var ex = new JsonExceptions                     //ПРОВЕРКА
                    {
                        id = user.ToString(),
                        message = "JsonGet",
                        time = DateTime.Now.ToString()
                    };
                    string json = JsonSerializer.Serialize(ex);
                    await WriterAsync(json, stream);
                }

            }
            catch (JsonException)
            {
                var ex = new JsonExceptions
                {
                    id = user.ToString(),
                    message = "JsonException",
                    time = DateTime.Now.ToString()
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