using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Platform;
using Avalonia.Threading;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using zennplay_launcher.Models;
using zennplay_launcher.Services;
using zennplay_launcher.Services.Messages;
using zennplay_launcher.Services.Repositories;
using zennplay_launcher.Themes;

namespace zennplay_launcher.Views;

public partial class MainWindow : Window
{
    public static KeyModifiers CurrentModifiers { get; private set; }

    public MainWindow()
    {
        InitializeComponent();
        WindowExtensions.ApplyPlatformDecorations(this);

        AddHandler(PointerPressedEvent, (_, e) => CurrentModifiers = e.KeyModifiers,
               RoutingStrategies.Tunnel, handledEventsToo: true);

        WeakReferenceMessenger.Default.Register<AppExitedMessage>(this, (_, m) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                if (!IsVisible) return;
                RestoreAndFocus();
            });
        });

        WeakReferenceMessenger.Default.Register<PostLaunchActionMessage>(this, (_, m) =>
        {
            Dispatcher.UIThread.Post(() =>
            {
                switch (m.PostLaunchAction)
                {
                    case PostLaunchActions.MinimizeLauncher:
                        WindowState = WindowState.Minimized;
                        break;
                    case PostLaunchActions.CloseLauncher:
                        Close();
                        break;
                    case PostLaunchActions.DoNothing:
                        break;
                }
            });
        });
    }

    protected override void OnClosing(WindowClosingEventArgs e)
    {
        if (!App.IsExiting &&
            e.CloseReason != WindowCloseReason.OSShutdown &&
            e.CloseReason != WindowCloseReason.ApplicationShutdown &&
            App.ActiveConfig.General.CloseToTray)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);

        if (!App.IsExiting)
        {
            App.RequestExit();
        }
    }

    public void RestoreAndFocus()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;

        Activate();
        Topmost = true;
        Topmost = false;
    }

    private void OnTitleBarPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            // Memulai fungsi Drag bawaan OS
            BeginMoveDrag(e);
        }
    }

    public static bool IsBypassModifierPressed()
    {
        var wanted = App.ActiveConfig.General.BypassLaunchActionModifier switch
        {
            Modifiers.Shift => KeyModifiers.Shift,
            Modifiers.Ctrl => KeyModifiers.Control,
            Modifiers.Alt => KeyModifiers.Alt,
            _ => KeyModifiers.None
        };

        return wanted != KeyModifiers.None && CurrentModifiers.HasFlag(wanted);
    }

}