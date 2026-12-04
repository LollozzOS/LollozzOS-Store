using Microsoft.UI.Xaml.Controls;
using LollozzOSStore.Contracts.Views;

namespace LollozzOSStore.Helpers;

public static class FrameExtensions
{
    public static object? GetPageViewModel(this Frame frame) => (frame?.Content as IViewModelPage<object>)?.ViewModel;
}
