using System;
using System.Deployment.Application;
using System.Reflection;
using System.Windows;

namespace VersionInfoLibrary
{
    public partial class VersionInfoWindow : Window
    {
        public VersionInfoWindow()
        {
            InitializeComponent();
            LoadVersionInformation();
        }

        private void LoadVersionInformation()
        {
            try
            {
                Assembly assembly = Assembly.GetEntryAssembly() ?? Assembly.GetExecutingAssembly();

                AssemblyName assemblyName = assembly.GetName();
                ApplicationNameText.Text = assemblyName.Name;

                Version version = assemblyName.Version;
                VersionText.Text = version.ToString();

                AssemblyFileVersionAttribute fileVersionAttr =
                    assembly.GetCustomAttribute<AssemblyFileVersionAttribute>();
                FileVersionText.Text = fileVersionAttr?.Version ?? version.ToString();

                if (ApplicationDeployment.IsNetworkDeployed)
                {
                    ApplicationDeployment deployment = ApplicationDeployment.CurrentDeployment;
                    DeploymentStatusText.Text = $"Network Deployed - Version: {deployment.CurrentVersion}";
                    VersionText.Text = deployment.CurrentVersion.ToString();
                }
                else
                {
                    DeploymentStatusText.Text = "Running in Debug/Local Mode";
                }

                AssemblyCopyrightAttribute copyrightAttr =
                    assembly.GetCustomAttribute<AssemblyCopyrightAttribute>();
                CopyrightText.Text = copyrightAttr?.Copyright ?? "Not specified";
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error loading version information: {ex.Message}",
                    "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }

        private void CloseButton_Click(object sender, RoutedEventArgs e)
        {
            this.Close();
        }
    }
}
