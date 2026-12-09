using System;
using Nightblade.ViewModels;

namespace Nightblade.Services;

// Lets a page ask for another page without depending on the main window view model.
public interface INavigationService
{
    event EventHandler<AppPage>? NavigationRequested;

    // Switching pages only changes the UI; it sends nothing to the keyboard.
    void NavigateTo(AppPage page);
}
