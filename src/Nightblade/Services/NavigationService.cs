using System;
using Nightblade.ViewModels;

namespace Nightblade.Services;

public sealed class NavigationService : INavigationService
{
    public event EventHandler<AppPage>? NavigationRequested;

    public void NavigateTo(AppPage page)
    {
        NavigationRequested?.Invoke(this, page);
    }
}
