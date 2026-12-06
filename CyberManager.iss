; Script generated for CyberManager
; Fast process manager and system monitor for Windows
; Built by CyberGems (https://cybergems.org)

#define AppName "CyberManager"
#define AppPublisher "CyberGems"
#define AppURL "https://cybergems.org"
#define AppDescription "See what is slowing your PC down and take action without losing your place."
#define AppExeName "CyberManager.exe"

[Setup]
AppId={{D5032E3A-3F5C-4E0E-A0E2-34DD8225ECA3}
AppName={#AppName}
AppVersion={#AppVersion}
AppPublisher={#AppPublisher}
AppPublisherURL={#AppURL}
AppSupportURL={#AppURL}
AppUpdatesURL={#AppURL}
AppComments={#AppDescription}
DefaultDirName={autopf}\{#AppName}
DefaultGroupName={#AppName}
AllowNoIcons=yes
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
Name: "startup"; Description: "{cm:RunAtStartup}"; GroupDescription: "{cm:OptionsGroup}"

[Files]
Source: ".\publish-win64\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{group}\{#AppName}"; Filename: "{app}\{#AppExeName}"; IconFilename: "{app}\Assets\CyberManager.ico"
Name: "{group}\Uninstall {#AppName}"; Filename: "{uninstallexe}"
Name: "{autodesktop}\{#AppName}"; Filename: "{app}\{#AppExeName}"; Tasks: desktopicon; IconFilename: "{app}\Assets\CyberManager.ico"

[Registry]
Root: HKLM; Subkey: "Software\Microsoft\Windows NT\CurrentVersion\AppCompatFlags\Layers"; ValueType: string; ValueName: "{app}\{#AppExeName}"; ValueData: "~ RUNASADMIN HIGHDPIAWARE"; Flags: uninsdeletevalue

[Run]
Filename: "schtasks"; Parameters: "create /tn ""CyberManager"" /tr """"{app}\{#AppExeName}"" --minimized"" /sc onlogon /rl highest /f"; Tasks: startup; Flags: runhidden
Filename: "{app}\{#AppExeName}"; Description: "{cm:LaunchProgram,{#AppName}}"; Flags: nowait postinstall shellexec runascurrentuser

[UninstallRun]
Filename: "schtasks"; Parameters: "delete /tn ""CyberManager"" /f"; RunOnceId: "CyberManagerScheduledTaskRemoval"; Flags: runhidden

[Code]
procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep <> usUninstall then
    Exit;

  { Match the mutex held by CyberManager's SingleInstance service. }
  while CheckForMutexes('CyberManager_SingleInstance') do
  begin
    Log('CyberManager is running. Close it before uninstalling.');
    if UninstallSilent then
      Abort;
    if MsgBox(CustomMessage('CloseBeforeUninstall'), mbInformation, MB_RETRYCANCEL) <> IDRETRY then
      Abort;
  end;
end;
