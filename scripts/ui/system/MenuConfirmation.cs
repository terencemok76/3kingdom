using System;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

internal partial class MenuConfirmation : ColorRect
{
    public override void _Input(InputEvent input)
    {
        if (!IsVisibleInTree() || input is not InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }) return;
        GetViewport().SetInputAsHandled();
        Dismiss();
    }

    private void Dismiss()
    {
        Hide();
        QueueFree();
    }

    internal static void Open(Control parent, LocalizationService text, string key, Action<Button> styleButton, Action confirm)
    {
        if (parent.GetNodeOrNull<MenuConfirmation>("MenuConfirmation") != null) return;
        var dialog = new MenuConfirmation
        {
            Name = "MenuConfirmation", Color = new Color("09090eaa"),
            MouseFilter = MouseFilterEnum.Stop, MouseForcePassScrollEvents = false
        };
        parent.AddChild(dialog);
        dialog.SetAnchorsAndOffsetsPreset(LayoutPreset.FullRect);
        var overlay = GD.Load<PackedScene>("res://scenes/ui/system/SaveLoadConfirmDialog.tscn").Instantiate<Control>();
        dialog.AddChild(overlay);
        var panel = overlay.GetNode<PanelContainer>("CenterContainer/AdvisorDialogPanel");
        panel.Size = new Vector2(500, 240);
        panel.SetAnchorsAndOffsetsPreset(LayoutPreset.Center, LayoutPresetMode.KeepSize);
        StrategyPanelChrome.Apply(panel);
        panel.ItemRectChanged += () => StrategyPanelChrome.Sync(panel);
        var root = panel.GetNode<VBoxContainer>("AdvisorDialogRoot");
        var title = root.GetNode<HBoxContainer>("TitleBarPanel/TitleBar");
        title.GetNode<Label>("TitleLabel").Text = text.T(key);
        var message = root.GetNode<Label>("ConfirmLabel");
        message.Text = text.T(key + "_confirm");
        message.HorizontalAlignment = HorizontalAlignment.Center;
        message.VerticalAlignment = VerticalAlignment.Center;
        message.SizeFlagsVertical = Control.SizeFlags.ExpandFill;
        var yes = root.GetNode<Button>("ButtonRow/ConfirmYesButton");
        var no = root.GetNode<Button>("ButtonRow/ConfirmNoButton");
        yes.Text = text.T("ui.confirm");
        no.Text = text.T("ui.cancel");
        foreach (var button in new[] { yes, no })
        {
            styleButton(button);
            button.FocusMode = Control.FocusModeEnum.All;
        }

        title.GetNode<Button>("CloseButton").Pressed += dialog.Dismiss;
        no.Pressed += dialog.Dismiss;
        yes.Pressed += () =>
        {
            dialog.Dismiss();
            confirm();
        };
        no.GrabFocus();
    }
}
