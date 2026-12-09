using BirdStrikeAnalyzer.Model;

namespace BirdStrikeAnalyzer;

/// <summary>Entry point for the analyzer app. The Shell is shown only after the trusted role check succeeds.</summary>
public sealed class LoginPage : ContentPage
{
    private readonly BusinessLogic _businessLogic;
    private readonly Entry _emailEntry;
    private readonly Entry _passwordEntry;
    private readonly Button _signInButton;
    private readonly Label _statusLabel;

    public LoginPage(BusinessLogic businessLogic)
    {
        _businessLogic = businessLogic;
        Title = "Sign in";
        Background = Color.FromArgb("#85B5DF");

        _emailEntry = new Entry
        {
            Placeholder = "Email address",
            Keyboard = Keyboard.Email,
            ReturnType = ReturnType.Next,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing
        };
        _passwordEntry = new Entry
        {
            Placeholder = "Password",
            IsPassword = true,
            ReturnType = ReturnType.Go
        };
        _statusLabel = new Label
        {
            TextColor = Color.FromArgb("#9B1C1C"),
            IsVisible = false
        };
        _signInButton = new Button
        {
            Text = "Sign in",
            BackgroundColor = Color.FromArgb("#85B5DF"),
            TextColor = Color.FromArgb("#101820"),
            CornerRadius = 0,
            HeightRequest = 50
        };
        _signInButton.Clicked += OnSignInClicked;
        _passwordEntry.Completed += OnPasswordCompleted;

        var logo = new Image
        {
            Source = "birdstrike.png",
            HeightRequest = 104,
            WidthRequest = 220,
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center
        };
        var title = UiStyle.Heading("BirdStrike Analyzer", 30);
        var subtitle = new Label
        {
            Text = "Sign in with an authorized analyzer account.",
            TextColor = Color.FromArgb("#536078"),
            FontSize = 15
        };

        var form = new VerticalStackLayout
        {
            Spacing = 14,
            Children =
            {
                logo,
                title,
                subtitle,
                new Label { Text = "Email", FontAttributes = FontAttributes.Bold },
                _emailEntry,
                new Label { Text = "Password", FontAttributes = FontAttributes.Bold },
                _passwordEntry,
                _statusLabel,
                _signInButton
            }
        };

        var card = UiStyle.Card(form);
        card.Padding = new Thickness(30);
        card.MaximumWidthRequest = 480;
        card.HorizontalOptions = LayoutOptions.Center;
        card.VerticalOptions = LayoutOptions.Center;

        Content = new ScrollView
        {
            Content = new Grid
            {
                Padding = new Thickness(24),
                Children = { card }
            }
        };
    }

    private async void OnPasswordCompleted(object? sender, EventArgs e) => await SignInAsync();

    private async void OnSignInClicked(object? sender, EventArgs e) => await SignInAsync();

    private async Task SignInAsync()
    {
        var email = _emailEntry.Text?.Trim();
        var password = _passwordEntry.Text;
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrEmpty(password))
        {
            ShowStatus("Enter your email and password.");
            return;
        }

        _signInButton.IsEnabled = false;
        _signInButton.Text = "Signing in…";
        _statusLabel.IsVisible = false;

        try
        {
            await _businessLogic.SignInAsync(email, password);
            if (Application.Current is App app)
                app.OpenAuthorizedShell();
        }
        catch (UnauthorizedAccessException ex)
        {
            ShowStatus(ex.Message);
        }
        catch
        {
            ShowStatus("Sign in failed. Check your credentials and try again.");
        }
        finally
        {
            _signInButton.IsEnabled = true;
            _signInButton.Text = "Sign in";
        }
    }

    private void ShowStatus(string message)
    {
        _statusLabel.Text = message;
        _statusLabel.IsVisible = true;
    }
}
