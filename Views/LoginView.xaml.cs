using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TctFinance.Services;

namespace TctFinance.Views;

public partial class LoginView : UserControl
{
    private AppState? _state;
    private bool _showPassword;

    public LoginView()
    {
        InitializeComponent();
        UpdateThemeUi();
        ThemeService.ThemeChanged += UpdateThemeUi;
        Unloaded += (_, _) => ThemeService.ThemeChanged -= UpdateThemeUi;
    }

    public void Bind(AppState state)
    {
        _state = state;
        _state.StateChanged += UpdateFirebaseStatus;
        UpdateFirebaseStatus();
    }

    private void UpdateFirebaseStatus()
    {
        if (_state == null) return;
        FbStatusText.Text = _state.Firebase.StatusText;
        FbDot.Fill = _state.Firebase.IsConnected
            ? new SolidColorBrush((Color)ColorConverter.ConvertFromString("#10b981"))
            : new SolidColorBrush((Color)ColorConverter.ConvertFromString("#f59e0b"));
    }

    private void UpdateThemeUi()
    {
        ThemeIcon.Text = ThemeService.IsDark ? "🌙" : "☀";
        ThemeLabel.Text = ThemeService.IsDark ? "Dark" : "Light";
    }

    private void ThemeToggle_Click(object sender, RoutedEventArgs e) => ThemeService.ToggleTheme();

    private void TogglePassword_Click(object sender, RoutedEventArgs e)
    {
        _showPassword = !_showPassword;
        if (_showPassword)
        {
            PasswordVisibleInput.Text = PasswordInput.Password;
            PasswordInput.Visibility = Visibility.Collapsed;
            PasswordVisibleInput.Visibility = Visibility.Visible;
        }
        else
        {
            PasswordInput.Password = PasswordVisibleInput.Text;
            PasswordVisibleInput.Visibility = Visibility.Collapsed;
            PasswordInput.Visibility = Visibility.Visible;
        }
    }

    private void Input_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
            SignIn_Click(sender, e);
    }

    private void SignIn_Click(object sender, RoutedEventArgs e)
    {
        if (_state == null) return;
        ErrorBanner.Visibility = Visibility.Collapsed;
        var pass = _showPassword ? PasswordVisibleInput.Text : PasswordInput.Password;
        var res = _state.Login(EmailInput.Text, pass);
        if (!res.Success)
        {
            ErrorText.Text = res.Message;
            ErrorBanner.Visibility = Visibility.Visible;
        }
    }
}
