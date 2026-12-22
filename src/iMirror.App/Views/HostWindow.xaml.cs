using System.Windows;
using iMirror.App.ViewModels;

namespace iMirror.App.Views;

public partial class HostWindow : Window
{
    public HostWindow(MainViewModel viewModel)
    {
        InitializeComponent();
        DataContext = viewModel;
    }
}
