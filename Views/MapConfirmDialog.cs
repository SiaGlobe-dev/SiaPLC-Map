/* MIT License · Copyright (c) 2026 Elena Me · SiaPLC-Map (SiaGlobe, SiaPLC) · Source: https://siaplc.ru · MANIFEST-CODE-MIT */
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using SiaGlobe.UI.Kit;
using SiaGlobe.UI.Kit.Theming;
using SiaGlobe.UI.Kit.Windows;
using SiaPLC.Map.Services;

namespace SiaPLC.Map.Views;

/// <summary>Тематическое предупреждение SiaPLC-Map на штатной рамке Kit: сохранить, не сохранять или отмена.</summary>
public sealed class MapConfirmDialog : SiaFrameWindow
{
    public enum Choice { Cancel = 0, Save = 1, Discard = 2 }

    private readonly SiaThemeSpec _theme;

    private MapConfirmDialog(SiaUiRuntime runtime, string title, string message, string detail, bool offerSave,
        string discardCaption, string? confirmId) : base(runtime, false)
    {
        _theme = SiaThemeRuntime.Resolve(runtime.State.ThemeId);
        Title = title;
        AutomationProperties.SetAutomationId(this, confirmId ?? "MapConfirmDialog");
        Width = 680; Height = 310; MinWidth = 600; MinHeight = 270;
        CanResize = false; ShowInTaskbar = false; WindowStartupLocation = WindowStartupLocation.CenterOwner;
        SetHeaderLiteral(title, "");
        var stack = new StackPanel { Spacing = 12 };
        stack.Children.Add(new TextBlock { Text = message, FontSize = 19, FontWeight = FontWeight.Bold, Foreground = B(_theme.Text), TextWrapping = TextWrapping.Wrap });
        stack.Children.Add(new TextBlock { Text = detail, FontSize = 14, Foreground = B(_theme.Muted), TextWrapping = TextWrapping.Wrap, LineHeight = 21 });
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Spacing = 10, Margin = new Thickness(0, 16, 0, 0) };
        if (offerSave)
        {
            var save = MakeButton(MapStrings.Instance.Get("dialog.unsaved.save"), "primary", 1);
            save.IsDefault = true;
            buttons.Children.Add(save);
        }
        buttons.Children.Add(MakeButton(discardCaption, "danger", 2));
        var cancel = MakeButton(MapStrings.Instance.Get("dialog.cancel"), "normal", 0);
        if (!offerSave) cancel.IsDefault = true;
        buttons.Children.Add(cancel);
        stack.Children.Add(buttons);
        Body = new Border { Background = B(_theme.Panel), Padding = new Thickness(24, 18, 24, 22), Child = stack };
    }

    private IBrush B(string hex) => new SolidColorBrush(Color.Parse(hex));

    private Button MakeButton(string caption, string style, int result)
    {
        var button = new Button { Content = caption, MinWidth = 120, Padding = new Thickness(14, 8), FontSize = 14, FontWeight = FontWeight.SemiBold };
        if (style == "primary") button.Classes.Add("primary");
        if (style == "danger")
        {
            button.Background = B(_theme.PanelAlt); button.Foreground = B(_theme.Alarm);
            button.BorderBrush = B(_theme.Alarm); button.BorderThickness = new Thickness(1.5); button.FontWeight = FontWeight.Bold;
        }
        AutomationProperties.SetName(button, caption);
        button.Click += (_, _) => Close((Choice)result);
        return button;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape) { e.Handled = true; Close(Choice.Cancel); return; }
        base.OnKeyDown(e);
    }

    /// <summary>Предупреждение перед заменой изменённого холста; detail уточняет действие.</summary>
    public static Task<Choice> AskUnsavedAsync(Window owner, SiaUiRuntime runtime, string? documentTitle, string? detail = null)
    {
        var s = MapStrings.Instance;
        string name = string.IsNullOrWhiteSpace(documentTitle) ? s.Get("dialog.unsaved.untitled") : documentTitle!;
        var dialog = new MapConfirmDialog(runtime, s.Get("dialog.unsaved.title"), s.Format("dialog.unsaved.message", name),
            detail ?? s.Get("dialog.unsaved.detail"), true, s.Get("dialog.unsaved.discard"), "UnsavedChangesDialog");
        return dialog.ShowDialog<Choice>(owner);
    }

    /// <summary>Предупреждение перед удалением всех карточек и стрелок.</summary>
    public static Task<Choice> ConfirmClearAsync(Window owner, SiaUiRuntime runtime, int nodes, int links)
    {
        var s = MapStrings.Instance;
        var dialog = new MapConfirmDialog(runtime, s.Get("dialog.clear.title"), s.Format("dialog.clear.message", nodes, links),
            s.Get("dialog.clear.detail"), false, s.Get("dialog.clear.confirm"), "ClearCanvasDialog");
        return dialog.ShowDialog<Choice>(owner);
    }
}
