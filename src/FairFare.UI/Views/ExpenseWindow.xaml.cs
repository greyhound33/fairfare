using System.Windows;
using FairFare.UI.ViewModels;

namespace FairFare.UI.Views;

public partial class ExpenseWindow : Window
{
    public ExpenseWindow(ExpenseWindowViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
        viewModel.CloseRequested += created => DialogResult = created;
    }
}
