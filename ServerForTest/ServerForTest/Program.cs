using System.Net;
using System.Net.Sockets;
using System.Text;

namespace ServerForTest
{
    internal class Program
    {
        // ==== настройки ====
        static IPAddress targetIp = IPAddress.Parse("192.168.50.61");
        static int targetPort = 67;

        static async Task Main()
        {
            Console.OutputEncoding = Encoding.UTF8;
            Console.WriteLine("╔══════════════════════════════════════╗");
            Console.WriteLine("║   Тестер клиента Student (TCP)       ║");
            Console.WriteLine("╚══════════════════════════════════════╝");
            Console.WriteLine($"Цель: {targetIp}:{targetPort}\n");
            Console.WriteLine("Команды:");
            Console.WriteLine("  v  — валидный JSON (с Module)");
            Console.WriteLine("  i  — невалидный JSON (текст)");
            Console.WriteLine("  e  — пустой JSON {}");
            Console.WriteLine("  n  — JSON без Module");
            Console.WriteLine("  r  — свой JSON");
            Console.WriteLine("  c  — цикл (5 валидных подряд)");
            Console.WriteLine("  t  — сменить цель");
            Console.WriteLine("  q  — выход\n");

            while (true)
            {
                Console.Write("> ");
                var cmd = Console.ReadLine()?.Trim().ToLower();
                if (cmd is null or "q") break;

                switch (cmd)
                {
                    case "v": await SendJson(ValidJson()); break;
                    case "i": await SendJson("not a json at all"); break;
                    case "e": await SendJson("{}"); break;
                    case "n": await SendJson("{\"Command\":\"ping\"}"); break;
                    case "r":
                        Console.Write("JSON: ");
                        var raw = Console.ReadLine();
                        if (!string.IsNullOrWhiteSpace(raw)) await SendJson(raw);
                        break;
                    case "c":
                        for (int k = 0; k < 5; k++)
                        {
                            await SendJson(ValidJson(k));
                            await Task.Delay(200);
                        }
                        break;
                    case "t": await ChangeTarget(); break;
                    default: Console.WriteLine("Неизвестная команда"); break;
                }
            }
        }

        static string ValidJson(int seq = 0) =>
            $"{{\"module\":\"test\",\"action\":\"ping\",\"time\":\"{DateTime.Now.ToString()}\"}}";

        static async Task ChangeTarget()
        {
            Console.Write("IP: "); var ip = Console.ReadLine();
            Console.Write("Порт: "); var p = Console.ReadLine();
            if (IPAddress.TryParse(ip, out var nip) && int.TryParse(p, out var nport))
            {
                targetIp = nip; targetPort = nport;
                Console.WriteLine($"Цель: {targetIp}:{targetPort}");
            }
            else Console.WriteLine("Неверный IP/порт");
        }

        static async Task SendJson(string payload)
        {
            var preview = payload.Length > 120 ? payload[..120] + "..." : payload;
            Console.WriteLine($"→ [{payload.Length} байт] {preview}");

            try
            {
                // новое соединение на каждое сообщение — обходим проблему фрейминга
                using var client = new TcpClient();
                await client.ConnectAsync(targetIp, targetPort);
                using var stream = client.GetStream();

                var bytes = Encoding.UTF8.GetBytes(payload);
                await stream.WriteAsync(bytes);
                await stream.FlushAsync();

                // пробуем прочитать ответ (может не прийти — клиент отвечает на свой же IP)
                stream.ReadTimeout = 500;
                var buffer = new byte[8192];
                try
                {
                    var read = await stream.ReadAsync(buffer);
                    if (read > 0)
                        Console.WriteLine($"← {Encoding.UTF8.GetString(buffer, 0, read)}");
                    else
                        Console.WriteLine("← соединение закрыто");
                }
                catch (IOException) { Console.WriteLine("← ответа нет (таймаут)"); }
            }
            catch (SocketException ex) { Console.WriteLine($"✗ Сокет: {ex.Message}"); }
            catch (Exception ex) { Console.WriteLine($"✗ {ex.Message}"); }

            Console.WriteLine();
        }
    }
}
