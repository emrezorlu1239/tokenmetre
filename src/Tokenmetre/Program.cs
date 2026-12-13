using System.Text.Json;

namespace Tokenmetre;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        Application.SetHighDpiMode(HighDpiMode.DpiUnawareGdiScaled);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        var settingsPath = Path.Combine(AppContext.BaseDirectory, "ayarlar.json");
        try
        {
            using var doc = JsonDocument.Parse(File.ReadAllText(settingsPath));
            Db.Init(doc.RootElement.GetProperty("BaglantiCumlesi").GetString());
            if (doc.RootElement.TryGetProperty("LmStudioUrl", out var lm))
                Session.LmStudioUrl = lm.GetString();
        }
        catch (Exception ex)
        {
            MessageBox.Show("ayarlar.json okunamadı: " + ex.Message, "Tokenmetre",
                MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }

        // Unexpected errors are written to hata.log next to the exe and shown in the app's own dialog.
        Application.ThreadException += (_, e) =>
        {
            try { File.AppendAllText(Path.Combine(AppContext.BaseDirectory, "hata.log"), $"{DateTime.Now:s} {e.Exception}\n"); } catch { }
            Theme.ShowError(null, e.Exception.Message);
        };

        using (var splash = new SplashForm())
        {
            if (splash.ShowDialog() != DialogResult.OK) return;
        }
        Application.Run(new MainForm());
    }
}

/// <summary>Who is using the app right now (chosen on the start screen).</summary>
public static class Session
{
    public static int UserId { get; set; }
    public static string UserName { get; set; } = "";
    public static string TeamName { get; set; } = "";
    public static string LmStudioUrl { get; set; } = "http://localhost:1234";
}
