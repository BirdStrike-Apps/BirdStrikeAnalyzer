
using BirdStrikeAnalyzer.Model;
using Microsoft.Maui.Controls.Shapes;

namespace BirdStrikeAnalyzer;

/// <summary>
/// Entry point for the analyzer app.
/// The Shell is shown only after the trusted role check succeeds.
/// </summary>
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

        // Email input.
        _emailEntry = new Entry
        {
            Placeholder = "Email address",
            Keyboard = Keyboard.Email,
            ReturnType = ReturnType.Next,
            ClearButtonVisibility = ClearButtonVisibility.WhileEditing
        };

        // Password input.
        _passwordEntry = new Entry
        {
            Placeholder = "Password",
            IsPassword = true,
            ReturnType = ReturnType.Go,
            BackgroundColor = Colors.Transparent,
            TextColor = Color.FromArgb("#101820"),
            FontSize = 14,
            HeightRequest = 44
        };

        // Remove the native Windows password entry border.
#if WINDOWS
        _passwordEntry.HandlerChanged += (sender, e) =>
        {
            if (_passwordEntry.Handler?.PlatformView
                is Microsoft.UI.Xaml.Controls.TextBox textBox)
            {
                textBox.BorderThickness =
                    new Microsoft.UI.Xaml.Thickness(0);
            }
            else if (_passwordEntry.Handler?.PlatformView
                is Microsoft.UI.Xaml.Controls.PasswordBox passwordBox)
            {
                passwordBox.BorderThickness =
                    new Microsoft.UI.Xaml.Thickness(0);
            }
        };
#endif

        // Password visibility button.
        var togglePasswordButton = new ImageButton
        {
            Source = "eye.png",
            BackgroundColor = Colors.Transparent,
            WidthRequest = 44,
            HeightRequest = 44,
            Padding = new Thickness(10),
            VerticalOptions = LayoutOptions.Center,
            HorizontalOptions = LayoutOptions.Center,
            Opacity = 1
        };

        SemanticProperties.SetDescription(
            togglePasswordButton,
            "Show password");

        // Toggle password visibility.
        togglePasswordButton.Clicked += (sender, e) =>
        {
            _passwordEntry.IsPassword =
                !_passwordEntry.IsPassword;

            togglePasswordButton.Source =
                _passwordEntry.IsPassword
                    ? "eye.png"
                    : "eye_off.png";

            SemanticProperties.SetDescription(
                togglePasswordButton,
                _passwordEntry.IsPassword
                    ? "Show password"
                    : "Hide password");
        };

        // Combine the password entry and eye button.
        var passwordGrid = new Grid
        {
            ColumnSpacing = 0,

            ColumnDefinitions =
            {
                new ColumnDefinition
                {
                    Width = GridLength.Star
                },
                new ColumnDefinition
                {
                    Width = GridLength.Auto
                }
            }
        };

        passwordGrid.Add(_passwordEntry, 0, 0);
        passwordGrid.Add(togglePasswordButton, 1, 0);

        // Shared border around the password and eye icon.
        var passwordBorder = new Border
        {
            Stroke = Color.FromArgb("#CBD5E1"),
            StrokeThickness = 1,

            StrokeShape = new RoundRectangle
            {
                CornerRadius = new CornerRadius(6)
            },

            BackgroundColor = Colors.White,
            Padding = new Thickness(4, 0),
            Content = passwordGrid
        };

        // Error message.
        _statusLabel = new Label
        {
            TextColor = Color.FromArgb("#9B1C1C"),
            IsVisible = false
        };

        // Sign-in button.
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

        // Application logo.
        var logo = new Image
        {
            Source = "birdstrike.png",
            HeightRequest = 104,
            WidthRequest = 220,
            Aspect = Aspect.AspectFit,
            HorizontalOptions = LayoutOptions.Center
        };

        var title = UiStyle.Heading(
            "BirdStrike Analyzer", 30);

        var subtitle = new Label
        {
            Text = "Sign in with an authorized analyzer account.",
            TextColor = Color.FromArgb("#536078"),
            FontSize = 15
        };

        // Login form.
        var form = new VerticalStackLayout
        {
            Spacing = 14,

            Children =
            {
                logo,
                title,
                subtitle,

                new Label
                {
                    Text = "Email",
                    FontAttributes = FontAttributes.Bold
                },

                _emailEntry,

                new Label
                {
                    Text = "Password",
                    FontAttributes = FontAttributes.Bold
                },

                passwordBorder,

                _statusLabel,
                _signInButton
            }
        };

        // Login card.
        var card = UiStyle.Card(form);

        card.Padding = new Thickness(30);
        card.MaximumWidthRequest = 480;
        card.HorizontalOptions = LayoutOptions.Center;
        card.VerticalOptions = LayoutOptions.Center;

        // Page layout.
        Content = new ScrollView
        {
            Content = new Grid
            {
                Padding = new Thickness(24),
                Children = { card }
            }
        };
    }

    private async void OnPasswordCompleted(
        object? sender, EventArgs e)
        => await SignInAsync();

    private async void OnSignInClicked(
        object? sender, EventArgs e)
        => await SignInAsync();

    private async Task SignInAsync()
    {
        var email = _emailEntry.Text?.Trim();
        var password = _passwordEntry.Text;

        if (string.IsNullOrWhiteSpace(email) ||
            string.IsNullOrEmpty(password))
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
            ShowStatus(
                "Sign in failed. Check your credentials and try again.");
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
