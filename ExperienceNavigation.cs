using System.Windows;

namespace TheSingularityWorkshop.AnyApp;

public partial class MainWindow
{
    /// <summary>
    /// Opens the Experience catalog from any active Experience. Navigation belongs
    /// to the AnyApp host, not to an individual MicroBundle or Experience.
    /// </summary>
    private async void OnBrowseExperiencesClick(object sender, RoutedEventArgs e)
    {
        await BrowseExperiencesAsync(GetRepositoryEndpoint());
    }

    /// <summary>Returns to the Workshop entry Experience from anywhere in the host.</summary>
    private async void OnWorkshopHomeClick(object sender, RoutedEventArgs e)
    {
        await LaunchForgeAsync();
    }
}
