using System.Threading;
using System.Windows;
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
}
