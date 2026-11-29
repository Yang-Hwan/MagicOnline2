using System.Text;

namespace MagicOnline.GameApi.Admin;

// Invoked only from a server terminal. No public bootstrap endpoint or password arguments.
public static class AdminBootstrap
{
    public static async Task<int> Run(AdminAccounts accounts)
    {
        if (Console.IsInputRedirected)
        {
            Console.Error.WriteLine("Use an interactive terminal to create the first administrator.");
            return 1;
        }
        if (await accounts.HasOwner())
        {
            Console.Error.WriteLine("Administrator setup is already complete. Existing accounts were not changed.");
            return 1;
        }
        Console.Write("Admin ID (3-32 letters, digits or underscores): ");
        var login = Console.ReadLine();
        Console.Write("Password (12-128 characters, hidden): ");
        var password = ReadPassword();
        Console.Write("Confirm password (hidden): ");
        var confirmation = ReadPassword();
        if (password != confirmation)
        {
            Console.Error.WriteLine("Passwords do not match. No account was created.");
            return 1;
        }
        try
        {
            await accounts.CreateFirst(login!, password, "console-bootstrap-" + Guid.NewGuid().ToString("N"));
            Console.WriteLine("First administrator created. Sign in at /admin/login.");
            return 0;
        }
        catch (ApiFault error)
        {
            Console.Error.WriteLine(error.Message);
            return 1;
        }
    }

    static string ReadPassword()
    {
        var value = new StringBuilder();
        while (true)
        {
            var key = Console.ReadKey(intercept: true);
            if (key.Key == ConsoleKey.Enter) { Console.WriteLine(); return value.ToString(); }
            if (key.Key == ConsoleKey.Backspace)
            {
                if (value.Length > 0) value.Length--;
            }
            else if (!char.IsControl(key.KeyChar)) value.Append(key.KeyChar);
        }
    }
}
