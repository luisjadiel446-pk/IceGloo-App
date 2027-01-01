; Instalador de la beta de IceGloo para Windows (Inno Setup 6). Uso: iscc windows\instalador.iss
; Se instala al lado de la 2.0.0: otra carpeta, otro identificador y otros datos.
[Setup]
AppId={{B7C1F3C2-6F1D-4B7E-9A34-3A00E1CE6100}
AppName=IceGloo Beta
AppVersion=3.0.0 beta 11
AppPublisher=IceGloo
AppPublisherURL=https://luisjadiel446-pk.github.io/icegGoo/
VersionInfoVersion=3.0.0
; Solo para la cuenta actual: no pide permisos de administrador.
PrivilegesRequired=lowest
DefaultDirName={localappdata}\Programs\IceGloo Beta
DisableProgramGroupPage=yes
DisableDirPage=yes
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible
MinVersion=10.0.17763
OutputDir=salida
OutputBaseFilename=IceGloo-Beta-Setup
SetupIconFile=App\Assets\iceberg.ico
UninstallDisplayIcon={app}\IceGloo.exe
WizardStyle=modern
Compression=lzma2/max
SolidCompression=yes
CloseApplications=yes
; Al terminar, Windows vuelve a leer los iconos.
ChangesAssociations=yes

[Languages]
Name: "es"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "{cm:CreateDesktopIcon}"

[InstallDelete]
; Lo que sobre de una beta anterior no debe quedarse.
Type: filesandordirs; Name: "{app}"

[Files]
Source: "salida\app\*"; DestDir: "{app}"; Flags: recursesubdirs ignoreversion
Source: "salida\MicrosoftEdgeWebview2Setup.exe"; DestDir: "{tmp}"; Flags: deleteafterinstall; Check: NeedsWebView2

[Icons]
; El icono va por su archivo: Windows recuerda el dibujo del programa por su ruta y seguiría enseñando el viejo.
Name: "{autoprograms}\IceGloo Beta"; Filename: "{app}\IceGloo.exe"; IconFilename: "{app}\Assets\iceberg.ico"
Name: "{autodesktop}\IceGloo Beta"; Filename: "{app}\IceGloo.exe"; IconFilename: "{app}\Assets\iceberg.ico"; Tasks: escritorio

[Run]
Filename: "{tmp}\MicrosoftEdgeWebview2Setup.exe"; Parameters: "/silent /install"; StatusMsg: "Instalando Microsoft Edge WebView2…"; Check: NeedsWebView2
Filename: "{sys}\ie4uinit.exe"; Parameters: "-show"; Flags: runhidden skipifdoesntexist
Filename: "{app}\IceGloo.exe"; Description: "{cm:LaunchProgram,IceGloo Beta}"; Flags: nowait postinstall skipifsilent

[UninstallRun]
; Los iconos que la persona puso a sus extensiones.
Filename: "{app}\IceGloo.exe"; Parameters: "--quitar-accesos"; Flags: waituntilterminated runhidden; RunOnceId: "accesos"

[Code]
const Client = 'Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}';

function Installed(Root: Integer; Key: String): Boolean;
var Found: String;
begin
  Result := RegQueryStringValue(Root, Key, 'pv', Found) and (Found <> '') and (Found <> '0.0.0.0');
end;

function NeedsWebView2: Boolean;
begin
  Result := not (Installed(HKLM, 'SOFTWARE\WOW6432Node\' + Client) or Installed(HKCU, 'Software\' + Client));
end;

procedure CurUninstallStepChanged(Paso: TUninstallStep);
var Orden: String;
begin
  if Paso <> usPostUninstall then Exit;
  // El enlace icegloo:// solo se quita si apunta a la beta: puede ser de la 2.0.0.
  if RegQueryStringValue(HKCU, 'Software\Classes\icegloo\shell\open\command', '', Orden) and (Pos(Uppercase(ExpandConstant('{app}\')), Uppercase(Orden)) > 0) then
    RegDeleteKeyIncludingSubkeys(HKCU, 'Software\Classes\icegloo');
  // La sesión guardada no debe quedarse en el equipo.
  DelTree(ExpandConstant('{localappdata}\IceGloo Beta'), True, True, True);
end;
