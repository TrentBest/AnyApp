using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using Xunit;

namespace TheSingularityWorkshop.AnyApp.Tests;

public sealed class WpfFirstPersonInputAdapterTests
{
    [Fact]
    public void ClosingWindowDisposesAdapterAndInvalidatesInputLeases()
    {
        var controller = new FirstPersonHostController("world", "metre");
        var leaseRejectedAfterClose = false;
        Exception? failure = null;

        var thread = new Thread(() =>
        {
            try
            {
                var window = new Window();
                window.Show();
                var adapter = new WpfFirstPersonInputAdapter(window, controller);

                window.Close();
                adapter.Dispose();

                try
                {
                    controller.AcquireSource("anyapp.wpf.keyboard");
                }
                catch (InvalidOperationException)
                {
                    leaseRejectedAfterClose = true;
                }
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The WPF lifecycle test did not finish on its STA thread.");

        Assert.Null(failure);
        Assert.True(leaseRejectedAfterClose,
            "Closing the native window must dispose the adapter and leave the host input controller unfocused.");
    }

    [Fact]
    public void TextEntryFocusSuspendsNavigationAndReturningToHostRestoresIt()
    {
        var controller = new FirstPersonHostController("world", "metre");
        Exception? failure = null;
        var textFocusRejectedNavigation = false;
        var hostFocusRestoredNavigation = false;

        var thread = new Thread(() =>
        {
            try
            {
                var textBox = new TextBox();
                var hostSurface = new Button { Content = "World" };
                var panel = new StackPanel();
                panel.Children.Add(textBox);
                panel.Children.Add(hostSurface);

                var window = new Window { Content = panel };
                window.Show();
                var adapter = new WpfFirstPersonInputAdapter(window, controller);

                Keyboard.Focus(hostSurface);
                Keyboard.Focus(textBox);
                try
                {
                    controller.AcquireSource("anyapp.wpf.keyboard");
                }
                catch (InvalidOperationException)
                {
                    textFocusRejectedNavigation = true;
                }

                Keyboard.Focus(hostSurface);
                var lease = controller.AcquireSource("anyapp.wpf.keyboard");
                hostFocusRestoredNavigation = controller.ReleaseSource("anyapp.wpf.keyboard", lease);

                adapter.Dispose();
                window.Close();
            }
            catch (Exception exception)
            {
                failure = exception;
            }
        });

        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        Assert.True(thread.Join(TimeSpan.FromSeconds(10)), "The WPF focus test did not finish on its STA thread.");

        Assert.Null(failure);
        Assert.True(textFocusRejectedNavigation,
            "Text-entry focus must invalidate navigation leases so WASD remains available to the editor.");
        Assert.True(hostFocusRestoredNavigation,
            "Returning keyboard focus to the host surface must allow a fresh navigation lease.");
    }
}
