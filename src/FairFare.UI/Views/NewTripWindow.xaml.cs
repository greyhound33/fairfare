using System.Windows;

namespace FairFare.UI.Views;

public partial class NewTripWindow : Window
{
    public NewTripWindow()
    {
        InitializeComponent();
        Loaded += (_, _) => TitleTextBox.Focus();
    }

    public string TripTitle => TitleTextBox.Text.Trim();

    private void Create_Click(object sender, RoutedEventArgs e)
    {
        if (string.IsNullOrWhiteSpace(TripTitle))
        {
            MessageBox.Show(this, "Введіть назву подорожі.", "Нова подорож",
                MessageBoxButton.OK, MessageBoxImage.Warning);
            TitleTextBox.Focus();
            return;
        }

        DialogResult = true;
    }
}
