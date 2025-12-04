using System.Deployment.Application;
using System.Windows;
using VersionInfoLibrary;

namespace ClickOnceWpfApp
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        public MainWindow()
        {
            InitializeComponent();
            LoadVersionInfo();
        }

        private void LoadVersionInfo()
        {
            if (ApplicationDeployment.IsNetworkDeployed)
            {
                ApplicationDeployment deployment = ApplicationDeployment.CurrentDeployment;
                VersionText.Text = $"Version: {deployment.CurrentVersion}";
            }
            else
            {
                VersionText.Text = "Running in Debug Mode";
            }
        }

        private void Button_Click(object sender, RoutedEventArgs e)
        {
            MessageBox.Show("Hello from ClickOnce WPF Application!", "Message", MessageBoxButton.OK, MessageBoxImage.Information);
        }

        private void VersionInfoButton_Click(object sender, RoutedEventArgs e)
        {
            var versionWindow = new VersionInfoWindow();
            versionWindow.ShowDialog();
        }
    }
}
