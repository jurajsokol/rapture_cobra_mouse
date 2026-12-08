using System;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Services;

// Lets a page ask for another page without depending on the main window view model.
public interface INavigationService
{
    event EventHandler<AppPage>? NavigationRequested;

    // Switching pages only changes the UI; it sends nothing to the mouse.
    void NavigateTo(AppPage page);
}
