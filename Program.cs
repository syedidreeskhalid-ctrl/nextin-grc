namespace NextinGrc;

public static class Program
{
    public static void Main(string[] args)
    {
        Console.OutputEncoding = System.Text.Encoding.UTF8;
        var service = GrcService.Bootstrap(Database.DefaultPath, reset: args.Contains("--reset"),
                                          sender: EmailSenderFactory.Create());

        if (args.Contains("--server"))
            WebApp.Create(service).Run("http://localhost:5000");
        else
            Demo.Run(service);
    }
}
