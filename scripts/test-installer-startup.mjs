// Isolated Inno Setup integration test for CyberManager startup ownership.
//
// Compiles the real CyberManager.iss with preprocessor overrides for the AppId,
// display name, scheduled task, legacy Run value and single-instance mutex, then
// runs silent install, update and uninstall flows against that throwaway identity.
// Production shortcuts, task names, registry values and paths are never touched.
//
// Requires an elevated Windows shell for the full run. Pass --compile-only to
// verify the isolated script compiles on a non-elevated developer machine.

import { spawnSync } from 'node:child_process';
import crypto from 'node:crypto';
import fs from 'node:fs';
import os from 'node:os';
import path from 'node:path';
import { fileURLToPath } from 'node:url';

const root = path.resolve(path.dirname(fileURLToPath(import.meta.url)), '..');
const compileOnly = process.argv.includes('--compile-only');
const runKey = 'HKCU\\Software\\Microsoft\\Windows\\CurrentVersion\\Run';
const systemRoot = process.env.SystemRoot ?? 'C:\\Windows';
const schtasks = path.join(systemRoot, 'System32', 'schtasks.exe');
const reg = path.join(systemRoot, 'System32', 'reg.exe');
const powershell = path.join(systemRoot, 'System32', 'WindowsPowerShell', 'v1.0', 'powershell.exe');

function findIscc() {
  const candidates = [
    process.env.ISCC,
    process.env['ProgramFiles(x86)'] && path.join(process.env['ProgramFiles(x86)'], 'Inno Setup 6', 'ISCC.exe'),
    process.env.ProgramFiles && path.join(process.env.ProgramFiles, 'Inno Setup 6', 'ISCC.exe')
  ].filter(Boolean);
  for (const candidate of candidates) {
    if (fs.existsSync(candidate)) return candidate;
  }
  throw new Error('Inno Setup 6 ISCC.exe was not found.');
}

function isElevated() {
  const result = spawnSync(powershell, [
    '-NoProfile',
    '-NonInteractive',
    '-Command',
    "([Security.Principal.WindowsPrincipal][Security.Principal.WindowsIdentity]::GetCurrent()).IsInRole([Security.Principal.WindowsBuiltInRole]::Administrator)"
  ], { encoding: 'utf8', windowsHide: true });
  return result.status === 0 && result.stdout.trim().toLowerCase() === 'true';
}

function decodeProcessOutput(buffer) {
  if (!buffer || buffer.length === 0) return '';
  if (buffer[0] === 0xff && buffer[1] === 0xfe) return buffer.subarray(2).toString('utf16le');
  const text = buffer.toString('utf8');
  return text.includes('\u0000') ? buffer.toString('utf16le') : text;
}

function decodeXml(text) {
  return text
    .replace(/&lt;/g, '<')
    .replace(/&gt;/g, '>')
    .replace(/&quot;/g, '"')
    .replace(/&apos;/g, "'")
    .replace(/&amp;/g, '&');
}

function sleepSync(milliseconds) {
  Atomics.wait(new Int32Array(new SharedArrayBuffer(4)), 0, 0, milliseconds);
}

function runProcess(file, args, options = {}) {
  const result = spawnSync(file, args, {
    encoding: 'utf8',
    windowsHide: true,
    timeout: options.timeout ?? 120000,
    ...options
  });
  if (result.error) throw result.error;
  if (result.status !== 0) {
    const log = options.logPath && fs.existsSync(options.logPath)
      ? `\n--- installer log ---\n${fs.readFileSync(options.logPath, 'utf8')}`
      : '';
    throw new Error(
      `${options.label ?? path.basename(file)} exited with code ${result.status}.\n` +
      `stdout:\n${result.stdout ?? ''}\nstderr:\n${result.stderr ?? ''}${log}`
    );
  }
  return result;
}

function scheduledTaskXml(taskName) {
  const result = spawnSync(schtasks, ['/Query', '/TN', `\\${taskName}`, '/XML'], {
    windowsHide: true,
    timeout: 30000
  });
  if (result.error) throw result.error;
  return result.status === 0 ? decodeProcessOutput(result.stdout) : null;
}

function assertTaskAbsent(taskName, context) {
  if (scheduledTaskXml(taskName) !== null) {
    throw new Error(`${context}: scheduled task \\${taskName} should not exist.`);
  }
}

function assertTaskConfigured(taskName, executablePath, context) {
  const xml = scheduledTaskXml(taskName);
  if (xml === null) {
    throw new Error(`${context}: scheduled task \\${taskName} was not created.`);
  }
  const rawCommand = decodeXml(xml.match(/<Command>([\s\S]*?)<\/Command>/i)?.[1]?.trim() ?? '');
  const rawArgs = decodeXml(xml.match(/<Arguments>([\s\S]*?)<\/Arguments>/i)?.[1]?.trim() ?? '');
  const combined = `${rawCommand} ${rawArgs}`.trim();
  let command = combined;
  let remainder = '';
  if (combined.startsWith('"')) {
    const closing = combined.indexOf('"', 1);
    command = closing > 0 ? combined.slice(1, closing) : combined;
    remainder = closing > 0 ? combined.slice(closing + 1) : '';
  } else {
    const separator = combined.search(/\s/);
    if (separator > 0) {
      command = combined.slice(0, separator);
      remainder = combined.slice(separator);
    }
  }
  const expected = path.resolve(executablePath).toLowerCase();
  if (command.toLowerCase() !== expected) {
    throw new Error(`${context}: scheduled task command is "${command}", expected "${expected}".`);
  }
  if (!remainder.toLowerCase().includes('--minimized')) {
    throw new Error(`${context}: scheduled task arguments are "${combined}", expected --minimized.`);
  }
  if (!/<LogonTrigger>/i.test(xml)) {
    throw new Error(`${context}: scheduled task is missing the logon trigger.`);
  }
  if (!/<RunLevel>HighestAvailable<\/RunLevel>/i.test(xml)) {
    throw new Error(`${context}: scheduled task is missing the highest run level.`);
  }
}

function runValueExists(name) {
  const result = spawnSync(reg, ['query', runKey, '/v', name], {
    windowsHide: true,
    timeout: 30000
  });
  if (result.error) throw result.error;
  return result.status === 0;
}

function assertRunValueAbsent(name, context) {
  if (runValueExists(name)) {
    throw new Error(`${context}: Run value "${name}" should not exist.`);
  }
}

function removeRunValue(name) {
  spawnSync(reg, ['delete', runKey, '/v', name, '/f'], { windowsHide: true });
}

function waitFor(condition, timeoutMs, context) {
  const deadline = Date.now() + timeoutMs;
  while (Date.now() < deadline) {
    if (condition()) return;
    sleepSync(250);
  }
  if (!condition()) throw new Error(`Timed out waiting for ${context}.`);
}

const suffix = crypto.randomUUID().replace(/-/g, '').slice(0, 10);
const appName = `CyberManagerInstallerTest${suffix}`;
const guid = crypto.randomUUID().toUpperCase();
const appId = `{${guid}}`;
const taskName = `CMInstallerTest_${suffix}`;
const runValueName = `CMInstallerTest_${suffix}`;
const mutexName = `CMInstallerTest_${suffix}`;
const version = '0.0.0';
const outputBase = `CyberManager-Setup-${version}`;

const resultsDir = path.join(root, 'test-results');
fs.mkdirSync(resultsDir, { recursive: true });
const workDir = fs.mkdtempSync(path.join(resultsDir, 'installer-startup-'));
const installDir = path.join(workDir, 'install');
const installedExe = path.join(installDir, 'CyberManager.exe');
const setupExe = path.join(workDir, `${outputBase}.exe`);
const uninstallerExe = path.join(installDir, 'unins000.exe');
const startMenuPaths = [
  qaStartMenu(process.env.ProgramData, `${appName}.lnk`),
  qaStartMenu(process.env.APPDATA, `${appName}.lnk`),
  path.join(os.homedir(), 'Desktop', `${appName}.lnk`),
  path.join(process.env.PUBLIC ?? 'C:\\Users\\Public', 'Desktop', `${appName}.lnk`)
].filter(Boolean);

function qaStartMenu(base, file) {
  return base ? path.join(base, 'Microsoft', 'Windows', 'Start Menu', 'Programs', file) : null;
}

function removePath(target) {
  try { fs.rmSync(target, { recursive: true, force: true }); } catch { }
}

function cleanup() {
  try {
    if (fs.existsSync(uninstallerExe)) {
      spawnSync(uninstallerExe, ['/VERYSILENT', '/SUPPRESSMSGBOXES', '/NORESTART', '/SP-'], {
        windowsHide: true,
        timeout: 60000
      });
    }
  } catch { }
  spawnSync(schtasks, ['/Delete', '/TN', `\\${taskName}`, '/F'], { windowsHide: true, timeout: 30000 });
  removeRunValue(runValueName);
  for (const shortcut of startMenuPaths) removePath(shortcut);
  spawnSync(reg, ['delete', 'HKLM\\Software\\Microsoft\\Windows NT\\CurrentVersion\\AppCompatFlags\\Layers', '/v', installedExe, '/f'], { windowsHide: true });
  for (const view of ['/reg:64', '/reg:32']) {
    spawnSync(reg, ['delete', `HKLM\\Software\\Microsoft\\Windows\\CurrentVersion\\Uninstall\\${appId}_is1`, '/f', view], { windowsHide: true });
  }
  removePath(workDir);
}

function install(extraArgs, label) {
  const logPath = path.join(workDir, `${label.replace(/[^a-z0-9]+/gi, '-').toLowerCase()}.log`);
  runProcess(setupExe, [
    '/VERYSILENT',
    '/SUPPRESSMSGBOXES',
    '/NORESTART',
    '/SP-',
    '/NOICONS',
    '/LANG=english',
    `/DIR=${installDir}`,
    `/LOG=${logPath}`,
    ...extraArgs
  ], { label, logPath, timeout: 180000 });
  if (!fs.existsSync(installedExe)) throw new Error(`${label}: installed executable was not created.`);
  if (!fs.existsSync(uninstallerExe)) throw new Error(`${label}: uninstaller was not created.`);
}

function uninstall(label) {
  const logPath = path.join(workDir, `${label.replace(/[^a-z0-9]+/gi, '-').toLowerCase()}.log`);
  runProcess(uninstallerExe, [
    '/VERYSILENT',
    '/SUPPRESSMSGBOXES',
    '/NORESTART',
    '/SP-',
    `/LOG=${logPath}`
  ], { label, logPath, timeout: 180000 });
}

function setupWorkspace() {
  fs.mkdirSync(path.join(workDir, 'installer'), { recursive: true });
  fs.mkdirSync(path.join(workDir, 'src', 'CyberManager.UI', 'Assets'), { recursive: true });
  fs.mkdirSync(path.join(workDir, 'publish-win64'), { recursive: true });

  fs.copyFileSync(path.join(root, 'CyberManager.iss'), path.join(workDir, 'CyberManager.iss'));
  fs.copyFileSync(
    path.join(root, 'installer', 'installerWizard.bmp'),
    path.join(workDir, 'installer', 'installerWizard.bmp'));
  fs.copyFileSync(
    path.join(root, 'installer', 'installerWizardSmall.bmp'),
    path.join(workDir, 'installer', 'installerWizardSmall.bmp'));
  fs.copyFileSync(
    path.join(root, 'src', 'CyberManager.UI', 'Assets', 'CyberManager.ico'),
    path.join(workDir, 'src', 'CyberManager.UI', 'Assets', 'CyberManager.ico'));
  fs.writeFileSync(
    path.join(workDir, 'publish-win64', 'CyberManager.exe'),
    'isolated installer test payload');

  const wrapper = [
    `#define AppVersion "${version}"`,
    `#define AppName "${appName}"`,
    `#define AppId "{{${guid}}"`,
    `#define TaskName "${taskName}"`,
    `#define RunValueName "${runValueName}"`,
    `#define MutexName "${mutexName}"`,
    '#define IsolatedInstallerTest 1',
    '#include "CyberManager.iss"',
    ''
  ].join('\r\n');
  fs.writeFileSync(path.join(workDir, 'isolated-test.iss'), wrapper, 'utf8');
}

let exitCode = 0;
try {
  if (process.platform !== 'win32') {
    throw new Error('The isolated installer startup test only runs on Windows.');
  }
  if (!compileOnly && !isElevated()) {
    throw new Error('The isolated installer startup test requires an elevated Windows shell. Run with --compile-only to verify compilation only.');
  }

  setupWorkspace();

  const iscc = findIscc();
  const compile = spawnSync(iscc, [path.join(workDir, 'isolated-test.iss')], {
    cwd: workDir,
    encoding: 'utf8',
    windowsHide: true,
    timeout: 180000
  });
  if (compile.error) throw compile.error;
  if (compile.status !== 0) {
    throw new Error(`ISCC failed with code ${compile.status}.\nstdout:\n${compile.stdout ?? ''}\nstderr:\n${compile.stderr ?? ''}`);
  }
  if (!fs.existsSync(setupExe)) {
    throw new Error(`ISCC succeeded but ${setupExe} is missing.`);
  }
  console.log(`PASS compile isolated installer (${path.basename(setupExe)})`);

  if (compileOnly) {
    console.log('INSTALLER STARTUP COMPILE PASS CyberManager (full install/update/uninstall requires elevation)');
  } else {
    assertTaskAbsent(taskName, 'before fresh default install');
    assertRunValueAbsent(runValueName, 'before fresh default install');

    install(['/MERGETASKS=!desktopicon'], 'fresh default install');
    assertTaskAbsent(taskName, 'fresh default install must keep startup unchecked');
    assertRunValueAbsent(runValueName, 'fresh default install must not write a Run value');
    console.log('PASS fresh install leaves startup off by default');

    install([], 'update preserving unchecked startup');
    assertTaskAbsent(taskName, 'update must preserve unchecked startup');
    assertRunValueAbsent(runValueName, 'update must not write a Run value');
    console.log('PASS update preserves unchecked startup');

    uninstall('uninstall after default install');
    waitFor(() => !fs.existsSync(installDir), 60000, 'default install uninstall cleanup');
    assertTaskAbsent(taskName, 'uninstall after default install');
    assertRunValueAbsent(runValueName, 'uninstall after default install');
    console.log('PASS uninstall removes the default installation');

    install(['/TASKS=startup'], 'fresh install with startup');
    assertTaskConfigured(taskName, installedExe, 'fresh install with startup');
    assertRunValueAbsent(runValueName, 'fresh install with startup must not add a Run value');
    console.log('PASS fresh install with startup creates the scheduled task');

    const seeded = spawnSync(reg, ['add', runKey, '/v', runValueName, '/t', 'REG_SZ', '/d', 'legacy-placeholder', '/f'], {
      encoding: 'utf8',
      windowsHide: true,
      timeout: 30000
    });
    if (seeded.status !== 0) throw new Error(`Could not seed isolated Run value: ${seeded.stderr}`);
    if (!runValueExists(runValueName)) throw new Error('Seeded isolated Run value is not readable.');

    runProcess(schtasks, ['/Delete', '/TN', `\\${taskName}`, '/F'], {
      label: 'delete task before update',
      windowsHide: true
    });
    assertTaskAbsent(taskName, 'after deleting task before update');

    install([], 'update preserving selected startup');
    assertTaskConfigured(taskName, installedExe, 'update must preserve selected startup');
    if (!runValueExists(runValueName)) {
      throw new Error('update must leave an existing legacy Run value untouched until uninstall.');
    }
    console.log('PASS update preserves selected startup and leaves legacy Run cleanup to uninstall');

    uninstall('uninstall after startup install');
    waitFor(
      () => !fs.existsSync(installDir) && scheduledTaskXml(taskName) === null && !runValueExists(runValueName),
      60000,
      'uninstall to remove the task, Run value and files');
    assertTaskAbsent(taskName, 'uninstall after startup install');
    assertRunValueAbsent(runValueName, 'uninstall after startup install');
    console.log('PASS uninstall removes the scheduled task, legacy Run value and files');

    console.log('INSTALLER STARTUP PASS CyberManager (fresh default off, update preservation, uninstall cleanup)');
  }
} catch (error) {
  exitCode = 1;
  console.error(`INSTALLER STARTUP FAIL CyberManager: ${error.message}`);
  try {
    for (const name of fs.readdirSync(workDir).filter(file => file.endsWith('.log'))) {
      const lines = fs.readFileSync(path.join(workDir, name), 'utf8').trimEnd().split(/\r?\n/);
      console.error(`--- ${name} (tail) ---\n${lines.slice(-80).join('\n')}`);
    }
  } catch { }
} finally {
  cleanup();
}
process.exit(exitCode);
