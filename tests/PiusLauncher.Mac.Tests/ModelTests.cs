using System.Collections.ObjectModel;
using System.Text.Json;
using PiusLauncher;

namespace PiusLauncher.Tests;

public sealed class LauncherItemTests
{
    [Fact]
    public void AddTarget_keeps_first_ten_targets_and_marks_group_when_slot_has_multiple_objects()
    {
        // Given: a fresh launcher slot and eleven candidate shortcuts.
        LauncherItem item = new LauncherItem(widgetIndex: 0, slotIndex: 0);

        // When: more than ten objects are added to the same slot.
        for (int index = 1; index <= 11; index++)
        {
            item.AddTarget($@"C:\Tools\App{index}.exe", $"App {index}");
        }

        // Then: only ten are retained, the slot is visibly grouped, and the first target remains the compatibility target.
        Assert.Equal(10, item.TargetCount);
        Assert.True(item.IsGroup);
        Assert.Equal(@"C:\Tools\App1.exe", item.TargetPath);
        Assert.Equal("App 1 +9", item.DisplayName);
        Assert.Equal("10개 일괄 실행", item.Subtitle);
        Assert.Contains(@"C:\Tools\App10.exe", item.ToolTip);
        Assert.DoesNotContain(@"C:\Tools\App11.exe", item.ToolTip);
    }

    [Fact]
    public void RemoveTargetAt_removes_the_selected_target_and_keeps_remaining_order()
    {
        // Given: a grouped launcher slot with three objects.
        LauncherItem item = new LauncherItem(widgetIndex: 0, slotIndex: 0);
        item.AddTarget(@"C:\Tools\App1.exe", "App 1");
        item.AddTarget(@"C:\Tools\App2.exe", "App 2");
        item.AddTarget(@"https://example.com", "Site");

        // When: the middle object is removed by its context-menu X button.
        bool removed = item.RemoveTargetAt(1);

        // Then: only that object is removed, ordering stays stable, and the slot still reports a grouped state.
        Assert.True(removed);
        Assert.Equal(2, item.TargetCount);
        Assert.Equal(new[] { @"C:\Tools\App1.exe", "https://example.com" }, item.Targets.Select(target => target.TargetPath));
        Assert.Equal(@"C:\Tools\App1.exe", item.TargetPath);
        Assert.True(item.IsGroup);
        Assert.Equal("App 1 +1", item.DisplayName);
        Assert.DoesNotContain(@"C:\Tools\App2.exe", item.ToolTip);
    }

    [Fact]
    public void SetSlotName_overrides_slot_display_without_renaming_targets()
    {
        // Given: a grouped launcher slot with its own target names.
        LauncherItem item = new LauncherItem(widgetIndex: 0, slotIndex: 0);
        item.AddTarget(@"C:\Tools\App1.exe", "App 1");
        item.AddTarget(@"https://example.com", "Site");

        // When: the slot itself is renamed from the edit-mode context menu.
        item.SetSlotName("Morning Study");

        // Then: the slot display uses that name, while the underlying target names stay intact.
        Assert.Equal("Morning Study", item.SlotName);
        Assert.Equal("Morning Study", item.DisplayName);
        Assert.Equal(new[] { "App 1", "Site" }, item.Targets.Select(target => target.DisplayName));
        Assert.Equal("2개 일괄 실행", item.Subtitle);
    }

    [Fact]
    public void Clear_removes_targets_tooltip_and_group_state_immediately()
    {
        // Given: a grouped launcher slot.
        LauncherItem item = new LauncherItem(widgetIndex: 0, slotIndex: 0);
        item.AddTarget(@"C:\Tools\App1.exe", "App 1");
        item.AddTarget(@"https://example.com", "Site");

        // When: the slot is cleared from edit mode.
        item.Clear();

        // Then: the model reports an empty slot immediately, with no stale grouped state or tooltip entries.
        Assert.Empty(item.Targets);
        Assert.Equal(0, item.TargetCount);
        Assert.False(item.HasTarget);
        Assert.False(item.IsGroup);
        Assert.Equal("슬롯 01", item.DisplayName);
        Assert.Equal("+ 눌러 추가", item.Subtitle);
        Assert.DoesNotContain("App 1", item.ToolTip);
        Assert.DoesNotContain("example.com", item.ToolTip);
    }

    [Fact]
    public void MoveContentsWithinWidget_pushes_intermediate_slots_while_preserving_slot_positions()
    {
        List<LauncherItem> widget = Enumerable.Range(0, 4)
            .Select(slotIndex => new LauncherItem(widgetIndex: 0, slotIndex))
            .ToList();
        widget[0].AddTarget(@"C:\Study\Alpha.exe", "Alpha");
        widget[0].SetSlotName("Alpha Slot");
        widget[1].AddTarget(@"C:\Study\Beta.exe", "Beta");
        widget[2].AddTarget("https://course.example", "Course");

        bool movedForward = LauncherItem.MoveContentsWithinWidget(widget, sourceSlotIndex: 0, targetSlotIndex: 2);

        Assert.True(movedForward);
        Assert.Equal(new[] { @"C:\Study\Beta.exe", "https://course.example", @"C:\Study\Alpha.exe" }, widget.Take(3).Select(item => item.TargetPath));
        Assert.Equal(new[] { 0, 1, 2, 3 }, widget.Select(item => item.SlotIndex));
        Assert.Equal("Alpha Slot", widget[2].SlotName);
        Assert.Equal("03", widget[2].SlotLabel);

        bool movedBackward = LauncherItem.MoveContentsWithinWidget(widget, sourceSlotIndex: 2, targetSlotIndex: 0);

        Assert.True(movedBackward);
        Assert.Equal(new[] { @"C:\Study\Alpha.exe", @"C:\Study\Beta.exe", "https://course.example" }, widget.Take(3).Select(item => item.TargetPath));
        Assert.Equal("Alpha Slot", widget[0].SlotName);
        Assert.False(LauncherItem.MoveContentsWithinWidget(widget, sourceSlotIndex: 0, targetSlotIndex: 0));
    }
}

public sealed class UiPreferencesStoreTests
{
    [Fact]
    public void SaveLanguage_and_LoadLanguage_roundtrip_english_in_a_separate_preferences_file()
    {
        string preferencesFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "ui-preferences.json");
        UiPreferencesStore store = new UiPreferencesStore(preferencesFile);

        store.SaveLanguage(UiLanguage.English);

        Assert.Equal(UiLanguage.English, new UiPreferencesStore(preferencesFile).LoadLanguage());
        Assert.Contains("English", File.ReadAllText(preferencesFile));
        Assert.DoesNotContain("LauncherTitle", File.ReadAllText(preferencesFile));
    }

    [Fact]
    public void LoadLanguage_defaults_to_korean_for_missing_malformed_or_unknown_preferences()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string missingFile = Path.Combine(tempDirectory, "missing.json");
        string malformedFile = Path.Combine(tempDirectory, "malformed.json");
        string unknownFile = Path.Combine(tempDirectory, "unknown.json");
        Directory.CreateDirectory(tempDirectory);
        File.WriteAllText(malformedFile, "{ not json");
        File.WriteAllText(unknownFile, "{ \"Language\": \"Spanish\" }");

        Assert.Equal(UiLanguage.Korean, new UiPreferencesStore(missingFile).LoadLanguage());
        Assert.Equal(UiLanguage.Korean, new UiPreferencesStore(malformedFile).LoadLanguage());
        Assert.Equal(UiLanguage.Korean, new UiPreferencesStore(unknownFile).LoadLanguage());
    }
}

public sealed class LauncherStoreTests
{
    [Fact]
    public void LoadInto_uses_p_edu_launcher_as_the_default_title()
    {
        // Given: a fresh store with no saved launcher title.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);

        // When: the app loads its display settings.
        LauncherDisplaySettings settings = store.LoadInto(new[] { CreateWidget(), CreateWidget(), CreateWidget() });

        // Then: the default app title matches the executable/folder name.
        Assert.Equal("P-Edu-Launcher", settings.LauncherTitle);
    }

    [Fact]
    public void LoadInto_migrates_the_legacy_default_titles_to_p_edu_launcher()
    {
        // Given: existing settings files that still contain old default titles.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        Directory.CreateDirectory(Path.GetDirectoryName(storageFile)!);
        File.WriteAllText(storageFile, """
            {
              "LauncherTitle": "PIUS 런처",
              "WidgetNames": ["One", "Two", "Three"],
              "SelectedWidgetIndex": 0,
              "Items": []
            }
            """);
        string englishStorageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        Directory.CreateDirectory(Path.GetDirectoryName(englishStorageFile)!);
        File.WriteAllText(englishStorageFile, """
            {
              "LauncherTitle": "PIUS Launcher",
              "WidgetNames": ["One", "Two", "Three"],
              "SelectedWidgetIndex": 0,
              "Items": []
            }
            """);

        // When: those legacy files are loaded.
        LauncherDisplaySettings koreanSettings = new LauncherStore(storageFile).LoadInto(new[] { CreateWidget(), CreateWidget(), CreateWidget() });
        LauncherDisplaySettings englishSettings = new LauncherStore(englishStorageFile).LoadInto(new[] { CreateWidget(), CreateWidget(), CreateWidget() });

        // Then: both old defaults are treated as the new default instead of staying stale.
        Assert.Equal("P-Edu-Launcher", koreanSettings.LauncherTitle);
        Assert.Equal("P-Edu-Launcher", englishSettings.LauncherTitle);
    }

    [Fact]
    public void Save_and_load_roundtrips_multiple_targets_per_slot()
    {
        // Given: a store with an isolated file and one slot containing a folder, app, file, and site shortcut.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();
        widget[0].AddTarget(@"C:\Learning", "Learning");
        widget[0].AddTarget(@"C:\Tools\Paint.exe", "Paint");
        widget[0].AddTarget(@"C:\Notes\plan.txt", "Plan");
        widget[0].AddTarget(@"https://example.com", "Site");

        // When: the state is saved and loaded into a fresh model.
        store.Save(widget, "PIUS 런처", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        Collection<LauncherItem> loadedWidget = CreateWidget();
        store.LoadInto(new[] { loadedWidget, CreateWidget(), CreateWidget() });

        // Then: all objects in the slot survive the round trip in order.
        Assert.Equal(4, loadedWidget[0].TargetCount);
        Assert.Equal(new[] { @"C:\Learning", @"C:\Tools\Paint.exe", @"C:\Notes\plan.txt", @"https://example.com" }, loadedWidget[0].Targets.Select(target => target.TargetPath));
        Assert.Equal("Learning +3", loadedWidget[0].DisplayName);
    }

    [Fact]
    public void Save_and_load_roundtrips_ten_targets_per_slot()
    {
        // Given: a store with an isolated file and one slot containing ten shortcuts.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();
        for (int index = 1; index <= 10; index++)
        {
            widget[0].AddTarget($@"C:\Learning\App{index}.exe", $"App {index}");
        }
        widget[0].AddTarget(@"C:\Learning\App11.exe", "App 11");

        // When: the state is saved and loaded into a fresh model.
        store.Save(widget, "P-Edu-Launcher", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        Collection<LauncherItem> loadedWidget = CreateWidget();
        store.LoadInto(new[] { loadedWidget, CreateWidget(), CreateWidget() });

        // Then: ten objects survive the round trip and the overflow object stays absent.
        Assert.Equal(10, loadedWidget[0].TargetCount);
        Assert.Equal("App 1 +9", loadedWidget[0].DisplayName);
        Assert.Equal("10개 일괄 실행", loadedWidget[0].Subtitle);
        Assert.Equal(@"C:\Learning\App10.exe", loadedWidget[0].Targets[9].TargetPath);
        Assert.DoesNotContain(loadedWidget[0].Targets, target => string.Equals(target.TargetPath, @"C:\Learning\App11.exe", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public void Save_and_load_preserves_slot_contents_after_drag_reorder()
    {
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();
        widget[0].AddTarget(@"C:\Study\Alpha.exe", "Alpha");
        widget[0].SetSlotName("Alpha Slot");
        widget[1].AddTarget(@"C:\Study\Beta.exe", "Beta");
        widget[2].AddTarget("https://course.example", "Course");

        LauncherItem.MoveContentsWithinWidget(widget, sourceSlotIndex: 0, targetSlotIndex: 2);
        store.Save(widget, "P-Edu-Launcher", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        Collection<LauncherItem> loadedWidget = CreateWidget();
        store.LoadInto(new[] { loadedWidget, CreateWidget(), CreateWidget() });

        Assert.Equal(new[] { @"C:\Study\Beta.exe", "https://course.example", @"C:\Study\Alpha.exe" }, loadedWidget.Take(3).Select(item => item.TargetPath));
        Assert.Equal("Alpha Slot", loadedWidget[2].SlotName);
    }

    [Fact]
    public void SaveCurrentSettingsSnapshot_and_load_roundtrip_through_saved_settings_folder()
    {
        // Given: a current store and a separate top-level app folder for saved settings.
        string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string storageFile = Path.Combine(tempRoot, "current", "launcher-items.json");
        string appTopLevelFolder = Path.Combine(tempRoot, "P-Edu-Launcher");
        Directory.CreateDirectory(appTopLevelFolder);
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget1 = CreateWidget(widgetIndex: 0);
        Collection<LauncherItem> widget2 = CreateWidget(widgetIndex: 1);
        Collection<LauncherItem> widget3 = CreateWidget(widgetIndex: 2);
        widget3[2].AddTarget(@"C:\Study\Math.exe", "Math");
        widget3[2].AddTarget("https://example.edu", "Course");
        widget3[2].SetSlotName("Widget Three Study");
        WidgetTab[] tabs = { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) };
        tabs[2].Name = "위젯3";

        // When: the user saves a snapshot and loads it back into a fresh launcher model.
        string snapshotFile = store.SaveCurrentSettingsSnapshot(appTopLevelFolder, new[] { widget1, widget2, widget3 }.SelectMany(widget => widget), "P-Edu-Launcher", tabs, selectedWidgetIndex: 2);
        Collection<LauncherItem> loadedWidget3 = CreateWidget(widgetIndex: 2);
        LauncherDisplaySettings loadedSettings = store.LoadSavedSettingsSnapshot(appTopLevelFolder, new[] { CreateWidget(widgetIndex: 0), CreateWidget(widgetIndex: 1), loadedWidget3 });

        // Then: the snapshot lives under the app top-level [저장된 설정] folder and fully restores the current state.
        Assert.Equal(Path.Combine(appTopLevelFolder, "저장된 설정", "launcher-items.json"), snapshotFile);
        Assert.True(File.Exists(snapshotFile));
        Assert.Equal("위젯3", loadedSettings.WidgetNames[2]);
        Assert.Equal(2, loadedSettings.SelectedWidgetIndex);
        Assert.Equal("Widget Three Study", loadedWidget3[2].SlotName);
        Assert.Equal(new[] { @"C:\Study\Math.exe", "https://example.edu" }, loadedWidget3[2].Targets.Select(target => target.TargetPath));
    }

    [Fact]
    public void SaveCurrentSettingsSnapshotFile_writes_to_the_user_chosen_json_file()
    {
        // Given: a current launcher state and a JSON path chosen from the Save dialog.
        string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string storageFile = Path.Combine(tempRoot, "current", "launcher-items.json");
        string chosenSnapshotFile = Path.Combine(tempRoot, "custom folder", "renamed-study-settings.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget(widgetIndex: 1);
        widget[4].AddTarget(@"C:\Study\Physics.exe", "Physics");
        WidgetTab[] tabs = { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) };
        tabs[1].Name = "과학";

        // When: the settings dialog asks the store to save to that chosen file.
        string savedFile = store.SaveCurrentSettingsSnapshotFile(chosenSnapshotFile, widget, "P-Edu-Launcher", tabs, selectedWidgetIndex: 1);

        // Then: the snapshot is written exactly where the user chose, not to the fixed default filename.
        Assert.Equal(chosenSnapshotFile, savedFile);
        Assert.True(File.Exists(chosenSnapshotFile));
        string snapshotJson = File.ReadAllText(chosenSnapshotFile);
        Assert.Contains("renamed-study-settings.json", chosenSnapshotFile);
        Assert.Contains("Physics", snapshotJson);
    }

    [Fact]
    public void LoadSavedSettingsSnapshotFile_loads_the_user_chosen_json_file()
    {
        // Given: a user-chosen saved settings JSON and a different live store.
        string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string storageFile = Path.Combine(tempRoot, "current", "launcher-items.json");
        string chosenSnapshotFile = Path.Combine(tempRoot, "saved", "math-session.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> savedWidget = CreateWidget(widgetIndex: 2);
        savedWidget[2].AddTarget(@"C:\Study\Math.exe", "Math");
        savedWidget[2].SetSlotName("Math Session");
        WidgetTab[] tabs = { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) };
        tabs[2].Name = "수학";
        store.SaveCurrentSettingsSnapshotFile(chosenSnapshotFile, savedWidget, "P-Edu-Launcher", tabs, selectedWidgetIndex: 2);
        File.WriteAllText(storageFile, """
            {
              "LauncherTitle": "Different",
              "WidgetNames": ["A", "B", "C"],
              "SelectedWidgetIndex": 0,
              "Items": []
            }
            """);
        Collection<LauncherItem> loadedWidget = CreateWidget(widgetIndex: 2);

        // When: the settings dialog loads that chosen file.
        LauncherDisplaySettings loadedSettings = store.LoadSavedSettingsSnapshotFile(chosenSnapshotFile, new[] { CreateWidget(widgetIndex: 0), CreateWidget(widgetIndex: 1), loadedWidget });

        // Then: the chosen JSON is copied into the live store and applied to the visible launcher model.
        Assert.Equal("수학", loadedSettings.WidgetNames[2]);
        Assert.Equal(2, loadedSettings.SelectedWidgetIndex);
        Assert.Equal("Math Session", loadedWidget[2].SlotName);
        Assert.Equal(@"C:\Study\Math.exe", loadedWidget[2].TargetPath);
        Assert.Contains("Math Session", File.ReadAllText(storageFile));
    }

    [Fact]
    public void LoadSavedSettingsSnapshotFile_rejects_malformed_json_without_overwriting_live_store()
    {
        // Given: a live store and visible launcher model that should survive a bad selected file.
        string tempRoot = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
        string storageFile = Path.Combine(tempRoot, "current", "launcher-items.json");
        string malformedSnapshotFile = Path.Combine(tempRoot, "saved", "broken.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> liveWidget = CreateWidget();
        liveWidget[0].AddTarget(@"C:\Study\Current.exe", "Current");
        store.Save(liveWidget, "P-Edu-Launcher", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        string liveStoreBeforeLoad = File.ReadAllText(storageFile);
        Directory.CreateDirectory(Path.GetDirectoryName(malformedSnapshotFile)!);
        File.WriteAllText(malformedSnapshotFile, "{ this is not json");

        // When: the user chooses the malformed JSON in the Open dialog.
        Assert.Throws<JsonException>(() => store.LoadSavedSettingsSnapshotFile(malformedSnapshotFile, new[] { liveWidget, CreateWidget(widgetIndex: 1), CreateWidget(widgetIndex: 2) }));

        // Then: the live store and visible launcher item remain unchanged.
        Assert.Equal(liveStoreBeforeLoad, File.ReadAllText(storageFile));
        Assert.Equal(@"C:\Study\Current.exe", liveWidget[0].TargetPath);
        Assert.Equal("Current", liveWidget[0].DisplayName);
    }

    [Fact]
    public void LoadInto_migrates_legacy_single_target_records()
    {
        // Given: the existing deployed JSON shape with one TargetPath per slot.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        Directory.CreateDirectory(Path.GetDirectoryName(storageFile)!);
        File.WriteAllText(storageFile, """
            {
              "LauncherTitle": "Legacy",
              "WidgetNames": ["One", "Two", "Three"],
              "SelectedWidgetIndex": 0,
              "Items": [
                {
                  "WidgetIndex": 0,
                  "SlotIndex": 1,
                  "TargetPath": "C:\\Legacy\\Only.exe",
                  "DisplayName": "Only",
                  "Kind": 1
                }
              ]
            }
            """);
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();

        // When: that legacy file is loaded.
        LauncherDisplaySettings settings = store.LoadInto(new[] { widget, CreateWidget(), CreateWidget() });

        // Then: the old record becomes the first object in the slot.
        Assert.Equal("Legacy", settings.LauncherTitle);
        Assert.Single(widget[1].Targets);
        Assert.Equal(@"C:\Legacy\Only.exe", widget[1].TargetPath);
        Assert.Equal("Only", widget[1].DisplayName);
    }

    [Fact]
    public void Save_and_load_roundtrips_after_removing_one_group_target()
    {
        // Given: a grouped slot that has one object removed before persistence.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();
        widget[0].AddTarget(@"C:\Learning", "Learning");
        widget[0].AddTarget(@"C:\Tools\Paint.exe", "Paint");
        widget[0].AddTarget(@"https://example.com", "Site");
        widget[0].RemoveTargetAt(1);

        // When: the changed slot is saved and reloaded.
        store.Save(widget, "PIUS 런처", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        Collection<LauncherItem> loadedWidget = CreateWidget();
        store.LoadInto(new[] { loadedWidget, CreateWidget(), CreateWidget() });

        // Then: the deleted object remains absent and the remaining objects keep their order.
        Assert.Equal(2, loadedWidget[0].TargetCount);
        Assert.Equal(new[] { @"C:\Learning", "https://example.com" }, loadedWidget[0].Targets.Select(target => target.TargetPath));
        Assert.Equal("Learning +1", loadedWidget[0].DisplayName);
    }

    [Fact]
    public void Save_and_load_roundtrips_slot_name_separately_from_targets()
    {
        // Given: a grouped slot with a custom slot name and target-level display names.
        string storageFile = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "launcher-items.json");
        LauncherStore store = new LauncherStore(storageFile);
        Collection<LauncherItem> widget = CreateWidget();
        widget[0].AddTarget(@"C:\Learning", "Learning");
        widget[0].AddTarget(@"https://example.com", "Site");
        widget[0].SetSlotName("Morning Study");

        // When: the slot is saved and loaded into a fresh model.
        store.Save(widget, "PIUS 런처", new[] { new WidgetTab(0), new WidgetTab(1), new WidgetTab(2) }, selectedWidgetIndex: 0);
        Collection<LauncherItem> loadedWidget = CreateWidget();
        store.LoadInto(new[] { loadedWidget, CreateWidget(), CreateWidget() });

        // Then: the slot name and the target names are both preserved.
        Assert.Equal("Morning Study", loadedWidget[0].SlotName);
        Assert.Equal("Morning Study", loadedWidget[0].DisplayName);
        Assert.Equal(new[] { "Learning", "Site" }, loadedWidget[0].Targets.Select(target => target.DisplayName));
    }

    private static Collection<LauncherItem> CreateWidget(int widgetIndex = 0)
    {
        Collection<LauncherItem> widget = new Collection<LauncherItem>();
        for (int slotIndex = 0; slotIndex < 10; slotIndex++)
        {
            widget.Add(new LauncherItem(widgetIndex, slotIndex));
        }

        return widget;
    }
}

public sealed class MacLauncherTests
{
    [Theory]
    [InlineData("arm64")]
    [InlineData("x64")]
    public void ResolveRegisteredExecutablePath_registers_the_universal_selector_instead_of_the_arch_payload(string archFolder)
    {
        // Given: a universal-bundle layout where the fat selector sits above the arch payloads.
        string macosDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "P-Edu-Launcher-universal.app", "Contents", "MacOS");
        Directory.CreateDirectory(Path.Combine(macosDirectory, archFolder));
        string selectorPath = Path.Combine(macosDirectory, "P-Edu-Launcher");
        File.WriteAllText(selectorPath, "selector");
        string payloadPath = Path.Combine(macosDirectory, archFolder, "P-Edu-Launcher");
        File.WriteAllText(payloadPath, "payload");

        // When: the login agent resolves which executable to register for the running payload.
        string registeredPath = MacLauncher.ResolveRegisteredExecutablePath(payloadPath);

        // Then: it registers the selector so login starts pick the machine's native architecture.
        Assert.Equal(selectorPath, registeredPath);
    }

    [Fact]
    public void ResolveRegisteredExecutablePath_keeps_single_arch_bundle_paths_unchanged()
    {
        // Given: a plain single-architecture bundle layout with no selector above the binary.
        string macosDirectory = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"), "P-Edu-Launcher-arm64.app", "Contents", "MacOS");
        Directory.CreateDirectory(macosDirectory);
        string executablePath = Path.Combine(macosDirectory, "P-Edu-Launcher");
        File.WriteAllText(executablePath, "app");

        // When: the login agent resolves which executable to register.
        string registeredPath = MacLauncher.ResolveRegisteredExecutablePath(executablePath);

        // Then: the path is used as-is.
        Assert.Equal(executablePath, registeredPath);
    }
}
