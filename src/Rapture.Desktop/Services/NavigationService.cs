using System;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Services;

public sealed class NavigationService : INavigationService
{
    public event EventHandler<AppPage>? NavigationRequested;

    public void NavigateTo(AppPage page)
    {
        NavigationRequested?.Invoke(this, page);
    }
}
