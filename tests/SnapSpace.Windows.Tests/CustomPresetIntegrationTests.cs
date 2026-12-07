using System.IO;
using SnapSpace.App.ViewModels;
using SnapSpace.Core.Layouts;
using SnapSpace.Core.Windows;
using SnapSpace.Windows.Storage;
using SnapSpace.Windows.Tests.Fakes;
using Xunit;

namespace SnapSpace.Windows.Tests;

public class CustomPresetIntegrationTests
{
    [Fact]
    public async Task PersistsCustomPresetsAppliesWithUndoAndHandlesDeletionSafely()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), $"SnapSpacePresetTests_{Guid.NewGuid():N}");
        Directory.CreateDirectory(tempDir);
        try
        {
            var platform = new FakeWindowPlatform();
            var id1 = new WindowIdentity(801, 2001, 1, 100);
            var id2 = new WindowIdentity(802, 2002, 1, 100);
            platform.AddOrUpdateWindow(new FakeWindowState { Identity = id1, Title = "App 1", ZOrder = 0 });
            platform.AddOrUpdateWindow(new FakeWindowState { Identity = id2, Title = "App 2", ZOrder = 1 });

            var store = new SettingsStore(tempDir);
            var vm = new MainViewModel(platform, store);

            (bool ok60, LayoutDefinition? d60, _) = LayoutPresetManager.BuildFromTemplate(
                "custom-6040",
                "60:40",
                CustomPresetTemplateKind.TwoColumns,
                primaryPercent: 60);
            Assert.True(ok60);

            vm.AddOrUpdateCustomLayout(d60!);
            Assert.True(vm.CanEditSelectedLayout);
            Assert.True(vm.CanDeleteSelectedLayout);

            vm.AutoAssignWindows();
            await vm.ApplyAsync();
            Assert.Equal(StatusSeverity.Success, vm.StatusSeverity);
            Assert.True(vm.CanUndo);

            await vm.SaveSettingsNowAsync();

            // Reload in a brand new ViewModel instance to verify persistence.
            var reloadStore = new SettingsStore(tempDir);
            SettingsLoadResult loaded = await reloadStore.LoadAsync(TestContext.Current.CancellationToken);
            var vm2 = new MainViewModel(platform, reloadStore);
            vm2.ApplyLoadedSettings(loaded);

            Assert.Contains(vm2.Layouts, l => l.Id == "custom-6040");
            Assert.Equal("custom-6040", vm2.SelectedLayout?.Id);

            // Deleting selected custom preset falls back safely to default split-67 without touching built-ins.
            Assert.True(vm2.DeleteSelectedCustomLayout());
            Assert.Equal(BuiltInLayouts.Default.Id, vm2.SelectedLayout?.Id);
            Assert.Equal(9, vm2.Layouts.Count(l => l.Definition.IsBuiltIn));

            // Built-in layouts cannot be deleted directly.
            Assert.False(vm2.DeleteSelectedCustomLayout());
        }
        finally
        {
            Directory.Delete(tempDir, recursive: true);
        }
    }
}
