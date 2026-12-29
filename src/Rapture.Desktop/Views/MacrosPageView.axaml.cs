using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using Rapture.Core;
using Rapture.Desktop.ViewModels;

namespace Rapture.Desktop.Views;

public partial class MacrosPageView : UserControl
{
    private static readonly FilePickerFileType macroType = new("Cobra") { Patterns = ["*.macro"] };
    private readonly MacrosPageViewModel model;

    public MacrosPageView(MacrosPageViewModel model)
    {
        InitializeComponent();
        this.model = model;
        DataContext = model;
        model.PropertyChanged += OnModelChanged;
        CaptureArea.PointerPressed += CapturePointer;
        // Avalonia routes additional button transitions as moves during a drag.
        CaptureArea.PointerMoved += CapturePointer;
        CaptureArea.PointerReleased += CapturePointer;
        CaptureArea.AddHandler(KeyDownEvent, CaptureKey, RoutingStrategies.Tunnel);
        CaptureArea.AddHandler(KeyUpEvent, CaptureKey, RoutingStrategies.Tunnel);
    }

    public void StopRecording()
    {
        model.StopRecording();
    }

    private void OnModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(model.IsRecording) && model.IsRecording)
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (model.IsRecording && !CaptureArea.Focus())
                {
                    model.StopRecording();
                }
            });
        }
    }

    private void EndCapture(object? sender, RoutedEventArgs e) => model.StopRecording();

    private void CaptureKey(object? sender, KeyEventArgs e)
    {
        e.Handled = true;
        if (MacroKey.Find(e.PhysicalKey) is { } key)
        {
            model.Capture(key.Code, e.RoutedEvent == KeyDownEvent);
        }
    }

    private void CapturePointer(object? sender, PointerEventArgs e)
    {
        PointerUpdateKind kind = e.GetCurrentPoint(CaptureArea).Properties.PointerUpdateKind;
        byte code = kind switch
        {
            PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.LeftButtonReleased => 0xf1,
            PointerUpdateKind.RightButtonPressed or PointerUpdateKind.RightButtonReleased => 0xf2,
            PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.MiddleButtonReleased => 0xf3,
            PointerUpdateKind.XButton2Pressed or PointerUpdateKind.XButton2Released => 0xf4,
            PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton1Released => 0xf5,
            _ => 0
        };
        if (code != 0)
        {
            bool pressed = kind is PointerUpdateKind.LeftButtonPressed or PointerUpdateKind.RightButtonPressed
                or PointerUpdateKind.MiddleButtonPressed or PointerUpdateKind.XButton1Pressed or PointerUpdateKind.XButton2Pressed;
            model.Capture(code, pressed);
            e.Handled = true;
        }
    }

    private void CloseDelete(object? sender, RoutedEventArgs e) => DeleteButton.Flyout?.Hide();

    private async void ImportFile(object? sender, RoutedEventArgs e)
    {
        try
        {
            IStorageProvider provider = TopLevel.GetTopLevel(this)!.StorageProvider;
            using IStorageFile? file = (await provider.OpenFilePickerAsync(new() { FileTypeFilter = [macroType] })).FirstOrDefault();
            if (file is null)
            {
                return;
            }
            await using Stream input = await file.OpenReadAsync();
            byte[] data = new byte[CobraMacro.FileSize];
            await input.ReadExactlyAsync(data);
            if (input.ReadByte() != -1)
            {
                throw new InvalidDataException("Expected a 240-byte Cobra macro.");
            }
            model.Import(data);
        }
        catch (Exception exception)
        {
            model.Error = exception.Message;
        }
    }

    private async void ExportFile(object? sender, RoutedEventArgs e)
    {
        if (model.Selected is not { } macro)
        {
            return;
        }
        try
        {
            IStorageProvider provider = TopLevel.GetTopLevel(this)!.StorageProvider;
            using IStorageFile? file = await provider.SaveFilePickerAsync(new()
            {
                SuggestedFileName = "Cobra.macro", DefaultExtension = "macro", FileTypeChoices = [macroType]
            });
            if (file is not null)
            {
                await using Stream output = await file.OpenWriteAsync();
                output.SetLength(0);
                await output.WriteAsync(macro.Encode());
                model.Error = null;
            }
        }
        catch (Exception exception)
        {
            model.Error = exception.Message;
        }
    }
}
