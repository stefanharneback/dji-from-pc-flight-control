using System.Windows;
using PcControl.Core.Services;
using PcControl.Core.ViewModels;

namespace PcControl.Wpf;

public partial class MainWindow : Window
{
    private readonly MainWindowViewModel _viewModel;

    public MainWindow()
    {
        InitializeComponent();

        _viewModel = new MainWindowViewModel(
            new BridgeServer(),
            confirmation =>
                MessageBox.Show(
                    this,
                    confirmation,
                    "Confirm DJI Command",
                    MessageBoxButton.YesNo,
                    MessageBoxImage.Warning) == MessageBoxResult.Yes);

        DataContext = _viewModel;
        Loaded += OnLoaded;
        Closed += OnClosed;
    }

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        try
        {
            await _viewModel.InitializeAsync();
        }
        catch (Exception exception)
        {
            MessageBox.Show(
                this,
                $"Unable to start the bridge server.{Environment.NewLine}{Environment.NewLine}{exception.Message}",
                "Startup Failure",
                MessageBoxButton.OK,
                MessageBoxImage.Error);

            Close();
        }
    }

    private async void OnClosed(object? sender, EventArgs e)
    {
        await _viewModel.DisposeAsync();
    }
}
