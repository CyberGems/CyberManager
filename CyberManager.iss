; Script generated for CyberManager
; Fast process manager and system monitor for Windows
; Built by CyberGems (https://cybergems.org)

; Isolated installer tests can override these identifiers before including this
; script, so the real setup flow runs without touching production paths or keys.
#ifndef AppName
#define AppName "CyberManager"
#endif
#ifndef AppId
#define AppId "{{D5032E3A-3F5C-4E0E-A0E2-34DD8225ECA3}"
#endif
#ifndef TaskName
#define TaskName "CyberManager"
#endif
#ifndef RunValueName
#define RunValueName "CyberManager"
#endif
#ifndef MutexName
#define MutexName "CyberManager_SingleInstance"
#endif
#define AppPublisher "CyberGems"
#define AppURL "https://cybergems.org"
#define AppDescription "See what is slowing your PC down and take action without losing your place."
#define AppExeName "CyberManager.exe"

[Setup]
AppId={#AppId}
AppName={#AppName}
AppVersion={#AppVersion}
; Without this, Setup builds the display name from the localized NameAndVersion
; message, so the same app reads "CyberManager versión v1.10.0" on a Spanish
; install and "CyberManager version v1.10.0" on an English one. The version has
; its own column in Settings > Apps; the name does not need to repeat it.
AppVerName={#AppName}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
AppComments={#AppDescription}
DefaultDirName={autopf}\{#AppName}
; One shortcut at the root of Programs, with no folder around it, so the app is
; found by name in Windows Search without an extra click. The program group page
; stays disabled: if a future edit reintroduces {group}, the folder comes back
; silently and the entry ends up duplicated.
DisableProgramGroupPage=yes
OutputDir=.
OutputBaseFilename=CyberManager-Setup-{#AppVersion}
SetupIconFile=.\src\CyberManager.UI\Assets\CyberManager.ico
; Without this, Inno leaves DisplayIcon empty and Windows shows a generic icon in Apps.
UninstallDisplayIcon={app}\CyberManager.exe,0
WizardSmallImageFile=.\installer\installerWizardSmall.bmp
WizardImageFile=.\installer\installerWizard.bmp
Compression=lzma
SolidCompression=yes
WizardStyle=modern
PrivilegesRequired=admin
ArchitecturesInstallIn64BitMode=x64compatible
CloseApplications=yes
RestartApplications=no
; The installer ships the same six languages as the app; keep the selector visible
; on every run so the wizard text is never forced into the Windows locale.
ShowLanguageDialog=yes

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"
Name: "german"; MessagesFile: "compiler:Languages\German.isl"
Name: "french"; MessagesFile: "compiler:Languages\French.isl"
Name: "italian"; MessagesFile: "compiler:Languages\Italian.isl"
Name: "brazilianportuguese"; MessagesFile: "compiler:Languages\BrazilianPortuguese.isl"

[CustomMessages]
english.CreateShortcutGroup=Create shortcuts:
english.CyberManagerShortcut=CyberManager (Task Manager)
english.OptionsGroup=Options:
english.RunAtStartup=Run CyberManager when Windows starts
english.CloseBeforeUninstall=CyberManager is still running. Choose Exit from the CyberManager icon menu in the notification area, then click Retry.

spanish.CreateShortcutGroup=Crear accesos directos:
spanish.CyberManagerShortcut=CyberManager (Gestor de Tareas)
spanish.OptionsGroup=Opciones:
spanish.RunAtStartup=Ejecutar CyberManager al iniciar Windows
spanish.CloseBeforeUninstall=CyberManager sigue abierto. Elige Salir en el menú del icono de CyberManager en la bandeja del sistema y haz clic en Reintentar.

german.CreateShortcutGroup=Verknüpfungen erstellen:
german.CyberManagerShortcut=CyberManager (Task-Manager)
german.OptionsGroup=Optionen:
german.RunAtStartup=CyberManager beim Start von Windows ausführen
german.CloseBeforeUninstall=CyberManager läuft noch. Wählen Sie im Menü des CyberManager-Symbols im Infobereich „Beenden“ und klicken Sie dann auf Wiederholen.

french.CreateShortcutGroup=Créer des raccourcis :
french.CyberManagerShortcut=CyberManager (Gestionnaire des tâches)
french.OptionsGroup=Options :
french.RunAtStartup=Exécuter CyberManager au démarrage de Windows
french.CloseBeforeUninstall=CyberManager est toujours en cours d'exécution. Choisissez Quitter dans le menu de l'icône CyberManager de la zone de notification, puis cliquez sur Réessayer.

italian.CreateShortcutGroup=Crea collegamenti:
italian.CyberManagerShortcut=CyberManager (Gestione attività)
italian.OptionsGroup=Opzioni:
italian.RunAtStartup=Avvia CyberManager all'avvio di Windows
italian.CloseBeforeUninstall=CyberManager è ancora in esecuzione. Scegli Esci dal menu dell'icona CyberManager nell'area di notifica, quindi fai clic su Riprova.

brazilianportuguese.CreateShortcutGroup=Criar atalhos:
brazilianportuguese.CyberManagerShortcut=CyberManager (Gerenciador de Tarefas)
brazilianportuguese.OptionsGroup=Opções:
brazilianportuguese.RunAtStartup=Executar o CyberManager ao iniciar o Windows
brazilianportuguese.CloseBeforeUninstall=O CyberManager ainda está em execução. Escolha Sair no menu do ícone do CyberManager na área de notificação e clique em Tentar novamente.

[Tasks]
Name: "desktopicon"; Description: "{cm:CyberManagerShortcut}"; GroupDescription: "{cm:CreateShortcutGroup}"
Name: "startup"; Description: "{cm:RunAtStartup}"; GroupDescription: "{cm:OptionsGroup}"; Flags: unchecked

[Files]
Source: ".\publish-win64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[InstallDelete]
; Builds up to 1.10.0 created a CyberManager folder holding the app link and an
; uninstall link. The folder name is ours, so it goes whole; leaving it behind
; duplicates the entry after the upgrade and keeps a dead uninstall link around.
Type: filesandordirs; Name: "{commonprograms}\{#AppName}"
Type: filesandordirs; Name: "{userprograms}\{#AppName}"

[Icons]
; A single entry at the root of Programs, named exactly the product name. No
; uninstall link: removal lives in Settings > Apps. The icon comes from the
; executable, which already embeds it, so it cannot drift from the build.
Name: "{autoprograms}\{#AppName}"; Filename: "{app}\{#AppExeName}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon

[Registry]
#ifndef IsolatedInstallerTest
; Uninstall key left by 1.9.0, whose AppId ended in "}}" instead of "}". Setup
; writes the corrected key on its own; this removes the stale one so Settings >
; Apps never shows the app twice. A literal brace in a subkey is escaped as {{,
; so the double closing brace below is the old name, not a typo.
Root: HKLM; Subkey: "SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall\{{D5032E3A-3F5C-4E0E-A0E2-34DD8225ECA3}}_is1"; ValueType: none; Flags: deletekey
#endif
Root: HKLM; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: string; ValueName: "{app}\{#AppExeName}"; ValueData: "~ RUNASADMIN HIGHDPIAWARE"; Flags: uninsdeletevalue

[Run]
Filename: "schtasks"; Parameters: "/create /tn ""{#TaskName}"" /tr ""\""{app}\{#AppExeName}\"" --minimized"" /sc onlogon /rl highest /f"; Tasks: startup; Flags: runhidden
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall shellexec runascurrentuser skipifsilent

[UninstallRun]
Filename: "schtasks"; Parameters: "/delete /tn ""{#TaskName}"" /f"; RunOnceId: "CyberManagerScheduledTaskRemoval"; Flags: runhidden

[UninstallDelete]
; Removes a folder left by an older build that was uninstalled before this
; layout existed, or by a version whose own uninstaller did not know about it.
Type: filesandordirs; Name: "{commonprograms}\{#AppName}"
Type: filesandordirs; Name: "{userprograms}\{#AppName}"

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usUninstall then
    Exit;

  { Older builds and the first-run fallback register the app under the per-user
    Run key instead of the scheduled task. Remove that entry as well. }
  RegDeleteValue(HKCU, 'Software\Microsoft\Windows\CurrentVersion\Run', '{#RunValueName}');

  { Match the mutex held by CyberManager's SingleInstance service. }
  while CheckForMutexes('{#MutexName}') do
  begin
    Log('CyberManager is running. Close it before uninstalling.');
    if UninstallSilent then
      Abort;
    if MsgBox(CustomMessage('CloseBeforeUninstall'), mbInformation, MB_RETRYCANCEL) <> IDRETRY then
      Abort;
  end;
end;
