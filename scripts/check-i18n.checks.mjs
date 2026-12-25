// Guards the localization guard. Each case builds a minimal repository, breaks one
// rule and expects the guard to name it, so a regression in a check cannot pass as
// a clean scan.

import test from 'node:test';
import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const scriptPath = fileURLToPath(new URL('./check-i18n.ps1', import.meta.url));

const REGISTRY = `namespace CyberManager.Common.I18n;

public sealed class Lang
{
    public static Lang English { get; } = new(code: "en", englishName: "English", nativeName: "English", innoName: "english", innoMessagesFile: "compiler:Default.isl");
    public static Lang Spanish { get; } = new(code: "es", englishName: "Spanish", nativeName: "Español", innoName: "spanish", innoMessagesFile: "compiler:Languages/Spanish.isl");
    public static IReadOnlyList<Lang> All { get; } = [English, Spanish];
    public static Lang Default => English;
}
`;

const ENGLISH = {
  Hello: 'Hello',
  Bye: 'Bye {0}',
  SomeFailure: 'Something failed',
};

const SPANISH = {
  Hello: 'Hola',
  Bye: 'Adiós {0}',
  SomeFailure: 'Algo falló',
};

const INSTALLER = `[Setup]
AppName=CyberManager
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages/Spanish.isl"

[CustomMessages]
english.CreateShortcutGroup=Create shortcuts
english.CyberManagerShortcut=CyberManager
english.OptionsGroup=Options
english.RunAtStartup=Run at startup
english.CloseBeforeUninstall=Close CyberManager
spanish.CreateShortcutGroup=Crear accesos
spanish.CyberManagerShortcut=CyberManager
spanish.OptionsGroup=Opciones
spanish.RunAtStartup=Ejecutar al inicio
spanish.CloseBeforeUninstall=Cerrar CyberManager

[Tasks]
Name: "startup"; Description: "{cm:RunAtStartup}"
Name: "group"; Description: "{cm:OptionsGroup}"

[Icons]
Name: "{group}\\{cm:CyberManagerShortcut}"; Filename: "{app}\\CyberManager.exe"
Name: "{group}\\{cm:CreateShortcutGroup}"; Filename: "{app}\\CyberManager.exe"

[Code]
procedure CurStepChanged(CurStep: TSetupStep);
begin
  CustomMessage('CloseBeforeUninstall');
end;
`;

const XAML = `<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">
  <TextBlock Text="{Binding [Bye]}" />
</UserControl>
`;

const CODE_BEHIND = `namespace CyberManager.UI.Views;

internal static class Sample
{
    internal static string Greeting() => Strings.T("Hello");
}
`;

const ENGINE_CODES = `namespace CyberManager.Core.Engine;

internal static class EngineErrorCodes
{
    public const string SomeFailure = "SomeFailure";
}
`;

function baseFiles() {
  return {
    'src/CyberManager.Common/I18n/Languages.cs': REGISTRY,
    'src/CyberManager.Common/I18n/Locales/en.json': JSON.stringify(ENGLISH, null, 2),
    'src/CyberManager.Common/I18n/Locales/es.json': JSON.stringify(SPANISH, null, 2),
    'src/CyberManager.Core/Engine/EngineErrorCodes.cs': ENGINE_CODES,
    'src/CyberManager.UI/Views/Sample.xaml': XAML,
    'src/CyberManager.UI/Views/Sample.xaml.cs': CODE_BEHIND,
    'CyberManager.iss': INSTALLER,
  };
}

function write(root, relative, contents) {
  const path = join(root, relative);
  mkdirSync(dirname(path), { recursive: true });
  writeFileSync(path, contents);
}

function makeFixture(t, mutate = () => {}) {
  const root = mkdtempSync(join(tmpdir(), 'cm-i18n-'));
  t.after(() => rmSync(root, { recursive: true, force: true }));
  for (const [relative, contents] of Object.entries(baseFiles())) write(root, relative, contents);
  mutate({
    root,
    write: (relative, contents) => write(root, relative, contents),
    remove: (relative) => rmSync(join(root, relative), { force: true }),
    catalog: (code, value) =>
      write(root, `src/CyberManager.Common/I18n/Locales/${code}.json`, JSON.stringify(value, null, 2)),
  });
  return root;
}

function runGuard(root) {
  const result = spawnSync('pwsh', ['-NoProfile', '-File', scriptPath, '-Root', root], {
    encoding: 'utf8',
  });
  assert.equal(result.error, undefined, `could not start pwsh: ${result.error?.message}`);
  return { status: result.status, output: `${result.stdout}\n${result.stderr}` };
}

test('accepts a consistent fixture', (t) => {
  const root = makeFixture(t);

  const result = runGuard(root);

  assert.equal(result.status, 0, result.output);
  assert.match(
    result.output,
    /Localization: 2 languages, 2 catalogs, 3 keys, 2 installer languages, 10 installer messages; no problems found\./,
  );
});

test('reports a catalog missing a key', (t) => {
  const root = makeFixture(t, ({ catalog }) => {
    const { Bye, ...rest } = SPANISH;
    catalog('es', rest);
  });

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /es\.json is missing 1 key\(s\): Bye/);
  assert.match(result.output, /Key set mismatch/);
});

test('reports an empty translation', (t) => {
  const root = makeFixture(t, ({ catalog }) => catalog('es', { ...SPANISH, Hello: '   ' }));

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /es\.json has 1 empty value\(s\): Hello/);
  assert.match(result.output, /Empty translations/);
});

test('reports a placeholder that drifted', (t) => {
  const root = makeFixture(t, ({ catalog }) => catalog('es', { ...SPANISH, Bye: 'Adiós' }));

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /placeholder mismatch\(es\): Bye/);
  assert.match(result.output, /Placeholder mismatch/);
});

test('reports a catalog key nothing reads', (t) => {
  const root = makeFixture(t, ({ catalog }) => catalog('en', { ...ENGLISH, Ghost: 'Ghost' }));

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /1 catalog key\(s\) are not referenced by any source: Ghost/);
  assert.match(result.output, /Dead keys/);
});

test('reports a key the code reads but no catalog defines', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.UI/Views/Extra.xaml.cs',
      'internal static class Extra { internal static string Text() => Strings.T("Nope"); }\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /referenced key\(s\) are missing from the reference catalog: Nope/);
  assert.match(result.output, /Missing catalog keys/);
});

test('reports a hardcoded XAML literal', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.UI/Views/Extra.xaml',
      '<UserControl xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation">\n  <TextBlock Text="Hola" />\n</UserControl>\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /1 hardcoded XAML literal\(s\)/);
  assert.match(result.output, /Hardcoded XAML text/);
});

test('reports a hardcoded code-behind literal', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.UI/Views/Extra.xaml.cs',
      'internal class Extra { internal void Set() { label.Text = "Hola"; } }\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /1 hardcoded code-behind literal\(s\)/);
  assert.match(result.output, /Hardcoded code-behind text/);
});

test('reports an installer language the registry declares', (t) => {
  const root = makeFixture(t, ({ write }) => {
    const installer = INSTALLER.replace('Name: "spanish"; MessagesFile: "compiler:Languages/Spanish.isl"\n', '');
    write('CyberManager.iss', installer);
  });

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /no \[Languages\] entry named 'spanish'/);
  assert.match(result.output, /Installer language mismatch/);
});

test('reports a missing installer message', (t) => {
  const root = makeFixture(t, ({ write }) => {
    const installer = INSTALLER.replace('spanish.OptionsGroup=Opciones\n', '');
    write('CyberManager.iss', installer);
  });

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /no spanish\.OptionsGroup message/);
  assert.match(result.output, /Missing installer messages/);
});

test('reports a suppressed language dialog', (t) => {
  const root = makeFixture(t, ({ write }) => {
    write('CyberManager.iss', INSTALLER.replace('ShowLanguageDialog=yes', 'ShowLanguageDialog=no'));
  });

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /ShowLanguageDialog=no hides the language selector/);
  assert.match(result.output, /Language dialog suppressed/);
});

test('reports a catalog that belongs to no registry language', (t) => {
  const root = makeFixture(t, ({ catalog }) => catalog('fr', { Hello: 'Bonjour' }));

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /fr\.json does not belong to any registry language/);
  assert.match(result.output, /Unexpected catalogs/);
});

test('reports a catalog that repeats a key', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.Common/I18n/Locales/en.json',
      '{\n  "Hello": "Hello",\n  "Bye": "Bye {0}",\n  "SomeFailure": "Something failed",\n  "Hello": "Hello again"\n}\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /en\.json is invalid: duplicate key 'Hello'/);
  assert.match(result.output, /Invalid catalogs/);
});

test('refuses to call an empty scan clean', (t) => {
  const root = makeFixture(t, ({ remove }) => remove('src/CyberManager.Common/I18n/Languages.cs'));

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /registry not found/);
  assert.match(result.output, /Guard coverage/);
});

test('reports a hardcoded window or control title', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.UI/Views/Extra.xaml',
      '<Window xmlns="http://schemas.microsoft.com/winfx/2006/xaml/presentation" Title="Close window">\n</Window>\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /1 hardcoded XAML literal\(s\): Extra\.xaml: Title="Close window"/);
  assert.match(result.output, /Hardcoded XAML text/);
});

test('reports a hardcoded title assignment in code-behind', (t) => {
  const root = makeFixture(t, ({ write }) =>
    write(
      'src/CyberManager.UI/Views/Extra.xaml.cs',
      'internal class Extra { internal void Set() { Title = "Close window"; } }\n',
    ),
  );

  const result = runGuard(root);

  assert.equal(result.status, 1);
  assert.match(result.output, /1 hardcoded code-behind literal\(s\): Extra\.xaml\.cs: "Close window"/);
  assert.match(result.output, /Hardcoded code-behind text/);
});
