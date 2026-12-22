using System.Text;

namespace ClientStudent;

internal static class Program
{
    private static async Task<int> Main(string[] args)
    {
        Console.OutputEncoding = Encoding.UTF8;
        if (Console.IsInputRedirected) Console.InputEncoding = Encoding.UTF8;
        if (!TryParseArguments(args, out var url, out var pinSha256, out var showHelp)) return 2;
        if (showHelp)
        {
            PrintHelp();
            return 0;
        }

        CoreApiClient api;
        try
        {
            api = new CoreApiClient(url, pinSha256);
        }
        catch (ArgumentException exception)
        {
            Console.WriteLine(exception.Message);
            return 2;
        }

        using (api)
        {
            AppDomain.CurrentDomain.ProcessExit += (_, _) =>
            {
                if (!api.IsAuthenticated) return;
                using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(2));
                try { api.LogoutAsync(timeout.Token).GetAwaiter().GetResult(); }
                catch
                {
                    // Best effort on an abrupt console close; the server expires abandoned sessions itself.
                }
            };
            Console.WriteLine("ClientStudent — вход в профиль студента");
            Console.WriteLine($"Сервер: {api.BaseAddress}");
            while (true)
            {
                if (!api.IsAuthenticated)
                {
                    Console.WriteLine();
                    Console.WriteLine("1. Войти");
                    Console.WriteLine("2. Зарегистрироваться");
                    Console.WriteLine("0. Закрыть");
                    Console.Write("Выберите действие: ");
                    switch (Console.ReadLine()?.Trim())
                    {
                        case "1":
                            await SignInAsync(api);
                            break;
                        case "2":
                            await RegisterAsync(api);
                            break;
                        case "0":
                        case null:
                            return 0;
                        default:
                            Console.WriteLine("Введите 1, 2 или 0.");
                            break;
                    }

                    continue;
                }

                var student = api.CurrentStudent!;
                Console.WriteLine();
                Console.WriteLine($"Вы вошли: {student.DisplayName} ({student.Username})");
                Console.WriteLine("1. Показать мой профиль");
                Console.WriteLine("2. Выйти из профиля");
                Console.WriteLine("0. Закрыть ClientStudent (выйти из профиля)");
                Console.Write("Выберите действие: ");
                switch (Console.ReadLine()?.Trim())
                {
                    case "1":
                        await ShowProfileAsync(api);
                        break;
                    case "2":
                        if (await SignOutAsync(api)) Console.WriteLine("Вы вышли из профиля.");
                        break;
                    case "0":
                    case null:
                        await SignOutAsync(api);
                        return 0;
                    default:
                        Console.WriteLine("Введите 1, 2 или 0.");
                        break;
                }
            }
        }
    }

    private static async Task SignInAsync(CoreApiClient api)
    {
        var username = ReadLine("Логин: ");
        if (string.IsNullOrWhiteSpace(username)) return;
        var password = ReadSecret("Пароль: ");
        if (string.IsNullOrEmpty(password)) return;
        try
        {
            var student = await api.LoginAsync(username.Trim(), password);
            Console.WriteLine($"Вход выполнен: {student.DisplayName}.");
        }
        catch (CoreApiException exception)
        {
            ShowError(exception);
        }
    }

    private static async Task RegisterAsync(CoreApiClient api)
    {
        var username = ReadLine("Логин: ");
        if (string.IsNullOrWhiteSpace(username)) return;
        var displayName = ReadLine("Имя и фамилия (необязательно): ");
        var password = ReadSecret("Пароль (не короче 8 символов): ");
        if (string.IsNullOrEmpty(password)) return;
        var confirmation = ReadSecret("Повторите пароль: ");
        if (confirmation is null) return;
        if (!string.Equals(password, confirmation, StringComparison.Ordinal))
        {
            Console.WriteLine("Пароли не совпадают.");
            return;
        }

        try
        {
            var student = await api.RegisterAsync(username.Trim(), password,
                string.IsNullOrWhiteSpace(displayName) ? null : displayName.Trim());
            Console.WriteLine($"Профиль создан. Вы вошли как {student.DisplayName}.");
        }
        catch (CoreApiException exception)
        {
            ShowError(exception);
        }
    }

    private static async Task ShowProfileAsync(CoreApiClient api)
    {
        try
        {
            PrintProfile(await api.GetMeAsync());
        }
        catch (CoreApiException exception) when (exception.Code == "AUTH_INVALID")
        {
            api.ForgetSession();
            Console.WriteLine("Сеанс истёк. Войдите снова.");
        }
        catch (CoreApiException exception)
        {
            ShowError(exception);
        }
    }

    private static async Task<bool> SignOutAsync(CoreApiClient api)
    {
        try
        {
            await api.LogoutAsync();
            return true;
        }
        catch (CoreApiException exception)
        {
            ShowError(exception);
            Console.WriteLine("Локальный сеанс закрыт. Если сервер не получил выход, сеанс истечёт автоматически.");
            return false;
        }
    }

    private static void PrintProfile(StudentProfile student)
    {
        Console.WriteLine($"Имя: {student.DisplayName}");
        Console.WriteLine($"Логин: {student.Username}");
        Console.WriteLine($"Статус: {(student.Status == "active" ? "активен" : student.Status)}");
        if (student.LastLoginAt is { } login)
            Console.WriteLine($"Последний вход: {login.ToLocalTime():dd.MM.yyyy HH:mm}");
        if (student.ExpiresAt is { } expiry)
            Console.WriteLine($"Сеанс действует до: {expiry.ToLocalTime():dd.MM.yyyy HH:mm}");
    }

    private static void ShowError(CoreApiException exception)
    {
        if (exception.Code == "AUTH_INVALID")
        {
            Console.WriteLine("Неверный логин или пароль.");
            return;
        }

        Console.WriteLine(exception.Message);
    }

    private static string? ReadLine(string prompt)
    {
        Console.Write(prompt);
        return Console.ReadLine();
    }

    private static string? ReadSecret(string prompt)
    {
        Console.Write(prompt);
        if (Console.IsInputRedirected) return Console.ReadLine();
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.C && (key.Modifiers & ConsoleModifiers.Control) != 0)
            {
                Console.WriteLine();
                return null;
            }

            if (key.Key == ConsoleKey.Enter)
            {
                Console.WriteLine();
                return value.ToString();
            }

            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length == 0) continue;
                value.Length--;
                Console.Write("\b \b");
                continue;
            }

            if (char.IsControl(key.KeyChar)) continue;
            value.Append(key.KeyChar);
            Console.Write('*');
        }
    }

    private static bool TryParseArguments(string[] args, out string? url, out string? pin, out bool showHelp)
    {
        url = null;
        pin = null;
        showHelp = false;
        for (var index = 0; index < args.Length; index++)
        {
            switch (args[index])
            {
                case "--url" when index + 1 < args.Length:
                    url = args[++index];
                    break;
                case "--pin" when index + 1 < args.Length:
                    pin = args[++index];
                    break;
                case "--help" or "-h":
                    showHelp = true;
                    break;
                default:
                    Console.WriteLine($"Неизвестный параметр: {args[index]}");
                    PrintHelp();
                    return false;
            }
        }

        return true;
    }

    private static void PrintHelp()
    {
        Console.WriteLine("ClientStudent — вход, профиль и выход студента через Classroom Server.");
        Console.WriteLine("Параметры:");
        Console.WriteLine("  --url <адрес>   адрес Core (по умолчанию https://48.102.49.100:7443/)");
        Console.WriteLine("  --pin <sha256>  SHA-256 сертификата сервера (для тестового стенда)");
        Console.WriteLine("  --help          эта справка");
    }
}
