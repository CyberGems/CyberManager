// Static keyboard inventory guard (suite Keyboard Everywhere, layer 1).
// Pins the documented local shortcuts to their dispatch sites, scans for
// same-line two-positive-modifier chords (reserved for system-wide hotkeys),
// and enumerates the global hotkey registration wiring. Runtime behaviour
// is covered by tests/CyberManager.Tests/KeyboardChecksTests.cs.
import { test } from 'node:test';
import assert from 'node:assert/strict';
import fs from 'node:fs';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const read = (rel) => fs.readFileSync(path.join(root, rel), 'utf8');

const shortcuts = read('src/CyberManager.UI/MainWindow.KeyboardShortcuts.cs');
const about = read('src/CyberManager.UI/Dialogs/AboutWindow.xaml.cs');
const closeDialog = read('src/CyberManager.UI/Dialogs/CloseWindowDialog.xaml.cs');
const newTask = read('src/CyberManager.UI/Dialogs/NewTaskDialog.xaml.cs');
const settingsView = read('src/CyberManager.UI/Views/SettingsView.xaml.cs');
const globalHotkey = read('src/CyberManager.UI/Services/GlobalHotkeyService.cs');
const sheetWindow = read('src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml.cs');
const sheetXaml = read('src/CyberManager.UI/Dialogs/KeyboardShortcutsWindow.xaml');
const sheetModel = read('src/CyberManager.UI/Controls/KeyboardShortcutsSheet.cs');
const mainWindowXaml = read('src/CyberManager.UI/MainWindow.xaml');
const mainShortcuts = read('src/CyberManager.UI/MainWindow.Shortcuts.cs');
const traySource = read('src/CyberManager.UI/Services/TrayIconService.cs');
const appSource = read('src/CyberManager.UI/App.xaml.cs');

const INVENTORY = [
  { chord: 'Ctrl+N', scope: 'new task', source: shortcuts, anchors: ['modifiers == ModifierKeys.Control && key == Key.N'] },
  { chord: 'Alt+M', scope: 'more menu', source: shortcuts, anchors: ['modifiers == ModifierKeys.Alt && key == Key.M'] },
  { chord: 'Ctrl+/', scope: 'keyboard shortcuts sheet', source: shortcuts, anchors: ['modifiers == ModifierKeys.Control && (key == Key.OemQuestion || key == Key.Divide)', 'ShowKeyboardShortcutsDialog();'] },
  { chord: 'F1', scope: 'about dialog', source: shortcuts, anchors: ['modifiers == ModifierKeys.None && key == Key.F1'] },
  { chord: 'Alt+F4', scope: 'explicit quit (Windows-owned chord)', source: shortcuts, anchors: ['modifiers == ModifierKeys.Alt && key == Key.F4'] },
  { chord: 'Alt+C', scope: 'toggle compact mode', source: shortcuts, anchors: ['modifiers == ModifierKeys.Alt && key == Key.C'] },
  { chord: 'Ctrl+F / Ctrl+E', scope: 'focus search', source: shortcuts, anchors: ['Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.F', 'FocusSearchBox()'] },
  { chord: 'Ctrl+G', scope: 'group by application', source: shortcuts, anchors: ['Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.G', 'SetGroupByApp(!App.Settings.GroupProcesses);'] },
  { chord: 'Ctrl+H', scope: 'hide system processes', source: shortcuts, anchors: ['Keyboard.Modifiers == ModifierKeys.Control && e.Key == Key.H', 'SetSystemFilterControls(!App.Settings.HideSystemProcesses);'] },
  { chord: 'Ctrl+,', scope: 'settings tab', source: shortcuts, anchors: ['e.Key == Key.OemComma || e.Key == Key.OemPeriod'] },
  { chord: 'F5', scope: 'refresh (Ctrl+R stays with the grid)', source: shortcuts, anchors: ['if (e.Key == Key.F5)'] },
  { chord: 'Arrows', scope: 'process grid selection movement', source: shortcuts, anchors: ['private bool MoveSelectionByArrow', 'grid.SelectedItems.Add(target)'] },
  { chord: 'Shift+F10 / Apps', scope: 'process context menu', source: shortcuts, anchors: ['e.Key == Key.Apps || (e.Key == Key.F10 && Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))'] },
  { chord: 'Escape/F1', scope: 'about window close', source: about, anchors: ['if (e.Key is not (Key.Escape or Key.F1)) return;'] },
  { chord: 'Escape/Space', scope: 'close-confirmation cancel/quit', source: closeDialog, anchors: ['if (e.Key == Key.Escape)', 'Accept(CloseWindowAction.Quit)'] },
  { chord: 'Escape', scope: 'new-task dialog cancel', source: newTask, anchors: ['if (e.Key != Key.Escape) return;'] },
  { chord: 'Down', scope: 'new-task history walk', source: newTask, anchors: ['HistoryList.SelectedIndex = 0;'] },
  { chord: 'Recorder', scope: 'hotkey recorder requires a modifier', source: settingsView, anchors: ['private void HotkeyBox_PreviewKeyDown'] },
  { chord: 'Escape (shortcuts sheet)', scope: 'clear search then close', source: sheetWindow, anchors: ['if (!string.IsNullOrEmpty(SearchBox.Text))', 'ClearSearch(focusField: true);', 'Close();'] },
];

test('every documented local shortcut still exists at its dispatch site', () => {
  const missing = [];
  for (const entry of INVENTORY) {
    for (const anchor of entry.anchors) {
      if (!entry.source.includes(anchor)) {
        missing.push(`${entry.chord} (${entry.scope}): missing anchor "${anchor}"`);
      }
    }
  }
  assert.deepEqual(missing, []);
});

test('no local handler requires two positive modifiers on one line', () => {
  const violations = [];
  const walk = (dir) => {
    for (const entry of fs.readdirSync(dir, { withFileTypes: true })) {
      const full = path.join(dir, entry.name);
      if (entry.isDirectory()) walk(full);
      else if (entry.name.endsWith('.cs') || entry.name.endsWith('.xaml')) {
        fs.readFileSync(full, 'utf8')
          .split(/\r?\n/)
          .forEach((line, index) => {
            const positives = line
              .replace(/!=\s*ModifierKeys\.\w+/g, '')
              .replace(/ModifierKeys\.None/g, '');
            if (/ModifierKeys\.(Control|Alt|Shift|Windows)\b[^;]*&&[^;]*ModifierKeys\.(Control|Alt|Shift|Windows)\b/.test(positives)) {
              violations.push(`${path.relative(root, full)}:${index + 1}: ${line.trim()}`);
            }
          });
      }
    }
  };
  walk(path.join(root, 'src/CyberManager.UI'));
  assert.deepEqual(violations, []);
});

test('global hotkey registration wiring stays enumerated', () => {
  for (const anchor of [
    'RegisterHotKey(_hwnd, id, modifiers | MOD_NOREPEAT, vk)',
    'UnregisterHotKey(_hwnd, id)',
    'public static ModifierKeys GetModifier(Key key)',
  ]) {
    assert.ok(globalHotkey.includes(anchor), `GlobalHotkeyService.cs missing anchor "${anchor}"`);
  }
});

test('keyboard shortcuts sheet follows the modal, theme and entry-point contract', () => {
  assert.ok(sheetXaml.includes('x:Name="SearchBox"'), 'sheet search field');
  assert.ok(sheetXaml.includes('x:Name="GroupsPanel"'), 'sheet groups container');
  assert.ok(sheetXaml.includes('x:Name="EmptyText"'), 'sheet empty state');
  assert.ok(sheetXaml.includes('KeyboardNavigation.TabNavigation="Cycle"'), 'focus trap');
  assert.ok(sheetXaml.includes('AutomationProperties.AcceleratorKey="Esc"'), 'Esc badge');
  assert.ok(sheetXaml.includes('ShortcutsSheetTitle') && sheetXaml.includes('ShortcutsSheetSearch'), 'localized bindings');
  assert.ok(!/#[0-9A-Fa-f]{6}/.test(sheetXaml), 'sheet XAML must use theme resources, not literal colors');
  assert.ok(sheetModel.includes('settings.GlobalHotkey') && sheetModel.includes('settings.WidgetHotkey'), 'dynamic hotkeys');
  assert.ok(sheetModel.includes('Normalize') && sheetModel.includes('Filter'), 'search filtering');
  assert.ok(appSource.includes('TextFieldContextMenu.InstallGlobalHandler()'), 'shared text-field context menu');
  assert.ok(mainWindowXaml.includes('x:Name="MoreShortcutsItem"') && mainWindowXaml.includes('InputGestureText="Ctrl+/"'), 'More > Help entry');
  assert.ok(mainShortcuts.includes('ModalBackdrop.ShowModal(dialog, dismissOnOutsideClick: true)'), 'dismissable modal backdrop');
  assert.ok(traySource.includes('_subShortcutsItem') && traySource.includes('Strings.T("ShortcutsSheetTitle")'), 'tray Help entry');
});
