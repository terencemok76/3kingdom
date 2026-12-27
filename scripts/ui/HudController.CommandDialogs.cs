using System;
using System.Collections.Generic;
using System.Linq;
using Godot;
using ThreeKingdom.Core;

namespace ThreeKingdom.UI;

public partial class HudController : CanvasLayer
{
    private readonly Dictionary<Control, FloatingOverlayController> _floatingDialogs = new();
    private readonly Dictionary<Action, List<Control>> _commandDrafts = new();
    private Action? _activeCommand;

    internal void RegisterFloatingDialog(Control root, FloatingOverlayController controller) =>
        _floatingDialogs.Add(root, controller);

    // Root children are reordered by MoveToFront, including when dragging a panel.
    private IEnumerable<Control> VisibleDialogs()
    {
        return _floatingDialogs.Keys.Append(_selectOfficerDialog).Append(_monthlyEconomyReportDialog)
            .OfType<Control>().Where(control => control.IsVisibleInTree())
            .OrderBy(control => control.GetIndex());
    }

    private static bool IsSystemDialog(FloatingOverlayController dialog) =>
        dialog is OptionDialogController or SaveLoadDialogController or SaveLoadConfirmDialogController or TestToolsDialogController;

    // Closing a proposal with X can reject it. Never turn Esc or navigation into a decision.
    private static bool RequiresDecision(FloatingOverlayController dialog) =>
        dialog is DiplomacyProposalDialogController or CapturedOfficerDialogController
            or CapturedOfficerSpeechDialogController or PrisonerRecruitAcceptedDialogController;

    private bool CloseFrontDialog()
    {
        var front = VisibleDialogs().LastOrDefault();
        if (front == null) return false;
        if (front == _monthlyEconomyReportDialog) CloseMonthlyEconomyReport();
        else if (front == _selectOfficerDialog) _selectOfficerDialog.OnCloseRequested();
        else if (!RequiresDecision(_floatingDialogs[front])) _floatingDialogs[front].RequestClose();
        return true;
    }

    private void SwitchCommand(Action open, Action? firstOpen = null)
    {
        var visible = VisibleDialogs().ToList();
        if (visible.Any(root => _floatingDialogs.TryGetValue(root, out var dialog) &&
            (RequiresDecision(dialog) || IsSystemDialog(dialog)))) return;

        if (_activeCommand == open && visible.Any(root => root != _monthlyEconomyReportDialog))
            return; // Do not reinitialize the current form on a second click.

        if (_monthlyEconomyReportDialog != null) CloseMonthlyEconomyReport();
        // Pickers and advice are shared by several commands. Release their callbacks
        // before parking the actual forms, so they cannot target another draft.
        if (_selectOfficerDialog?.Visible == true) _selectOfficerDialog.OnCloseRequested();
        foreach (var root in visible.AsEnumerable().Reverse())
        {
            if (!_floatingDialogs.TryGetValue(root, out var dialog)) continue;
            if (dialog is StrategicMapDialogController or AdvisorDialogController or OfficerDetailDialogController or OfficerListDialogController)
                dialog.RequestClose();
        }

        var forms = VisibleDialogs().Where(root => _floatingDialogs.ContainsKey(root)).ToList();
        if (_activeCommand != null && forms.Count > 0)
        {
            foreach (var form in forms) form.Hide();
            _commandDrafts[_activeCommand] = forms;
        }
        _activeCommand = open;
        if (_commandDrafts.Remove(open, out var draft))
        {
            foreach (var form in draft) ShowOverlay(form);
        }
        else (firstOpen ?? open)();
    }

    private void ResetCommandNavigation()
    {
        _activeCommand = null;
        _commandDrafts.Clear();
    }

    private void OnCommandCityChanged()
    {
        _commandDrafts.Clear();
        // Browsing cities is the purpose of these two commands. Other forms
        // contain source-city officer IDs and resource limits that cannot travel.
        if (_activeCommand == null || _activeCommand == OnStrategicMapPressed || _activeCommand == OnViewPressed)
            return;
        if (_selectOfficerDialog?.Visible == true) _selectOfficerDialog.OnCloseRequested();
        foreach (var root in VisibleDialogs().Reverse())
        {
            if (_floatingDialogs.TryGetValue(root, out var dialog) && !IsSystemDialog(dialog) && !RequiresDecision(dialog))
                dialog.RequestClose();
        }
        _activeCommand = null;
    }

    // Handle Esc before Godot consumes it for a hover tooltip. Give actual
    // popup menus and editable fields their normal keyboard handling first.
    public override void _Input(InputEvent @event)
    {
        if (_storyDialog != null && _storyDialog.Name == "AnnualCouncil" && @event is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false } &&
            !GetViewport().GetEmbeddedSubwindows().Any(w => w.Visible))
        {
            var back = _storyDialog.FindChild("CouncilBack", true, false) ??
                (_storyDialog.FindChild("CouncilRulerDraft", true, false) is Button { ButtonPressed: false } draft && draft.IsVisibleInTree()
                    ? draft : _storyDialog.FindChild("CouncilLater", true, false));
            back?.EmitSignal(Button.SignalName.Pressed);
            GetViewport().SetInputAsHandled();
            return;
        }
        if (_questDialog != null)
        {
            if (@event is InputEventKey { Pressed: true, Echo: false, Keycode: Key.Escape or Key.Q })
            {
                CloseQuests();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        if (_battleArchive != null)
        {
            if (@event is InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false })
            {
                if (GetViewport().GuiGetFocusOwner() is LineEdit or TextEdit)
                    GetViewport().GuiReleaseFocus();
                else BackFromBattleHistory();
                GetViewport().SetInputAsHandled();
            }
            return;
        }
        // A new report requires explicit acknowledgement. Never dismiss the underlying form.
        if (_battleReportDialog != null || _storyDialog != null)
        {
            if (@event.IsActionPressed("ui_cancel")) GetViewport().SetInputAsHandled();
            return;
        }
        if (_endTurnReview != null && @event is InputEventKey key)
        {
            if (key is { Keycode: Key.Escape, Pressed: true, Echo: false }) CloseTurnReview();
            else if (key.Keycode is Key.Tab or Key.Enter or Key.KpEnter or Key.Space or Key.Up or Key.Down or Key.Left or Key.Right) return;
            GetViewport().SetInputAsHandled();
            return;
        }
        if (@event is not InputEventKey { Keycode: Key.Escape, Pressed: true, Echo: false }) return;
        var viewport = GetViewport();
        if (viewport.GuiGetFocusOwner() is LineEdit or TextEdit || viewport.GuiIsDragging() ||
            viewport.GetEmbeddedSubwindows().Any(window => window is PopupMenu && window.Visible)) return;
        if (HandleMapNavigation(Key.Escape)) viewport.SetInputAsHandled();
    }

    private bool HandleMapNavigation(Key key)
    {
        if (!Visible || _isEndTurnTransitionUiActive || _eventPresentationUiSuppressed ||
            _gameEnded || _storyDialog != null || _authorityBlockDialog != null || _factionOutcomeDialog?.Visible == true) return false;
        if (key == Key.Escape) return CloseFrontDialog();
        if (_mapMenu?.Visible == true) return false;
        if (key == Key.F2 && MapReady())
        {
            ShowMapMenu(_selectedCity, GetViewport().GetMousePosition());
            return true;
        }
        return RunMapShortcut(key, key is Key.Home or Key.Pageup or Key.Pagedown ? null : _selectedCity);
    }
}
