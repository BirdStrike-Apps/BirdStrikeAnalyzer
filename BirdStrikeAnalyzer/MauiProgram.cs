using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using BirdStrikeAnalyzer.Model;

namespace BirdStrikeAnalyzer;

public static class MauiProgram
{
    public static MauiApp CreateMauiApp()
    {
        var builder = MauiApp.CreateBuilder();
        builder.UseMauiApp<App>().ConfigureFonts(fonts =>
        {
            fonts.AddFont("OpenSans-Regular.ttf", "OpenSansRegular");
            fonts.AddFont("OpenSans-Semibold.ttf", "OpenSansSemibold");
        });

        // Keep one Supabase client and auth session shared by the login page and every data page.
        builder.Services.AddSingleton<IDatabase, Database>();
        builder.Services.AddSingleton<BusinessLogic>();
        builder.Services.AddSingleton<AppShell>();
        builder.Services.AddTransient<LoginPage>();
        builder.Services.AddTransient<MainPage>();
        builder.Services.AddTransient<MapViewPage>();
        builder.Services.AddTransient<BirdStrikesPage>();

        builder.Services.AddTransient<AnalyzerPage>();

        Preferences.Set(
            GeoapifyMapView.ApiKeyPreference,
            "21c631cae36c460fa5b3095841c87c7e"
        );
        

#if DEBUG
        builder.Logging.AddDebug();
#endif
        return builder.Build();
    }
}
