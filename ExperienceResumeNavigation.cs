using System.Windows;

namespace TheSingularityWorkshop.AnyApp;

public partial class MainWindow
{
    /// <summary>
    /// Re-enters the last successfully used non-Forge Experience from the local cache.
    /// This provides a reversible path when a user browses away from an Experience.
    /// </summary>
    private async void OnResumeExperienceClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var manifest = await LastManifestStore.TryLoadAsync();
            if (manifest is null)
            {
                _status.Text = "There is no cached Experience to resume yet.";
                return;
            }

            var publication = await LastManifestStore.TryLoadPublicationAsync();
            await LaunchManifestAsync(manifest, persistLastManifest: false, publishedExperience: publication);
        }
        catch (Exception ex)
        {
            _status.Text = $"The previous Experience could not be resumed: {ex.Message}";
        }
    }
}
