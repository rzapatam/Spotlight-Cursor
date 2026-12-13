using System.Windows.Input;
using SpotlightCursor.Models;
using SpotlightCursor.Overlay;
using SpotlightCursor.Services;
using SpotlightCursor.UI;
using Xunit;

namespace SpotlightCursor.Tests;

public class MainViewModelTests
{
    private sealed class FakeCoordinator : IOverlayCoordinator
    {
        public int UpdateCalls { get; private set; }
        public int PulseCalls { get; private set; }
        public int RestoreCalls { get; private set; }

        public void UpdateSettings(AppSettings newSettings) => UpdateCalls++;
        public void TriggerAttentionPulse() => PulseCalls++;
        public void RestoreSystemCursorNow() => RestoreCalls++;
    }

    private sealed class FakeTray : ITrayIconManager
    {
        public int UpdateCalls { get; private set; }
        public void UpdateState(AppSettings settings) => UpdateCalls++;
    }

    [Fact]
    public void ToggleSpotlightAndEscape_DoNotOverwriteSavedProfiles()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmTests_");
        var svc = new SettingsService(temp.Path);
        var settings = svc.Load();
        var coordinator = new FakeCoordinator();
        var tray = new FakeTray();
        var vm = new MainViewModel(settings, svc, coordinator, tray, _ => { });

        Assert.Equal(PresetFactory.PresetNames.Presentation, vm.ActivePresetName);
        Assert.Equal(HighlightMode.Halo, vm.Mode);

        vm.HandleHotkeyAction(HotkeyAction.ToggleSpotlight);
        Assert.Equal(HighlightMode.Spotlight, vm.Mode);
        Assert.Equal(HighlightMode.Halo, vm.CurrentSettings.SavedProfiles[PresetFactory.PresetNames.Presentation].Mode);

        vm.HandleEscapeFocusDismiss();
        Assert.Equal(HighlightMode.Halo, vm.Mode);
        Assert.Equal(HighlightMode.Halo, vm.CurrentSettings.SavedProfiles[PresetFactory.PresetNames.Presentation].Mode);

        vm.ApplyPresetCommand.Execute(PresetFactory.PresetNames.DarkSpotlight);
        Assert.True(vm.IsEnabled);
        vm.HandleEscapeFocusDismiss();
        Assert.False(vm.IsEnabled);
        Assert.True(vm.CurrentSettings.SavedProfiles[PresetFactory.PresetNames.DarkSpotlight].IsEnabled);

        vm.FlushSaveSync();
    }

    [Fact]
    public void SettingSamePropertyValue_IsNoOp()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmNoOp_");
        var svc = new SettingsService(temp.Path);
        var settings = svc.Load();
        var coordinator = new FakeCoordinator();
        var tray = new FakeTray();
        var vm = new MainViewModel(settings, svc, coordinator, tray, _ => { });

        double currentRadius = vm.Radius;
        vm.Radius = currentRadius;

        Assert.Equal(0, coordinator.UpdateCalls);
        Assert.Equal(0, tray.UpdateCalls);
        vm.FlushSaveSync();
    }

    [Fact]
    public void HandleMagnifierFailure_RevertsMagnifierEnabled()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmMag_");
        var svc = new SettingsService(temp.Path);
        var settings = svc.Load();
        var vm = new MainViewModel(settings, svc, new FakeCoordinator(), new FakeTray(), _ => { });

        vm.MagnifierEnabled = true;
        Assert.True(vm.MagnifierEnabled);

        vm.HandleMagnifierFailure();
        Assert.False(vm.MagnifierEnabled);
        vm.FlushSaveSync();
    }

    [Fact]
    public void ChangingHotkey_UpdatesDynamicHeaderLabels()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmHotkey_");
        var svc = new SettingsService(temp.Path);
        var settings = svc.Load();
        var vm = new MainViewModel(settings, svc, new FakeCoordinator(), new FakeTray(), _ => { });

        vm.ToggleHighlightHotkey = new HotkeyBinding(ModifierKeys.Control | ModifierKeys.Shift, Key.F8);
        Assert.Contains("Ctrl + Shift + F8", vm.ToggleHighlightSubtitle);
        vm.FlushSaveSync();
    }

    [Fact]
    public void CyclePreset_And_ResetDefaults_PreserveThemeAndPersistInOrder()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmOrder_");
        var svc = new SettingsService(temp.Path);
        var settings = svc.Load();
        bool? lastStartupSet = null;
        var vm = new MainViewModel(settings, svc, new FakeCoordinator(), new FakeTray(), v => lastStartupSet = v);

        vm.Theme = AppThemeMode.Dark;
        vm.HandleHotkeyAction(HotkeyAction.CyclePreset);
        Assert.NotEqual(PresetFactory.PresetNames.Presentation, vm.ActivePresetName);

        vm.ResetDefaultsCommand.Execute(null);
        vm.FlushSaveSync();

        Assert.False(lastStartupSet);
        AppSettings reloaded = svc.Load();
        Assert.Equal(AppThemeMode.Dark, reloaded.Theme);
        Assert.Equal(PresetFactory.PresetNames.Presentation, reloaded.ActivePresetName);
    }

    [Fact]
    public void SetHotkeyConflictWarning_FormatsAndClearsMessage()
    {
        using var temp = new TempDirectoryScope("SpotlightCursorVmWarn_");
        var svc = new SettingsService(temp.Path);
        var vm = new MainViewModel(svc.Load(), svc, new FakeCoordinator(), new FakeTray(), _ => { });

        Assert.False(vm.HasHotkeyConflictWarning);
        vm.SetHotkeyConflictWarning(new[] { HotkeyAction.ToggleHighlight, HotkeyAction.ToggleMagnifier });
        Assert.True(vm.HasHotkeyConflictWarning);
        Assert.Contains("Resaltador", vm.HotkeyConflictWarning);
        Assert.Contains("Lupa", vm.HotkeyConflictWarning);

        vm.SetHotkeyConflictWarning(System.Array.Empty<HotkeyAction>());
        Assert.False(vm.HasHotkeyConflictWarning);
        vm.FlushSaveSync();
    }
}
