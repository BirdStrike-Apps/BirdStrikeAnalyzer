namespace BirdStrikeAnalyzer;

public partial class App : Application
{
    private readonly AppShell _shell;
    private readonly LoginPage _loginPage;

    public App(AppShell shell, LoginPage loginPage)
    {
        InitializeComponent();
        _shell = shell;
        _loginPage = loginPage;
    }

    protected override Window CreateWindow(IActivationState? activationState) => new(_loginPage);

    internal void OpenAuthorizedShell()
    {
        var window = Windows.FirstOrDefault();
        if (window is not null)
            window.Page = _shell;
    }
}
