; Instalador de ProcMaze Lab (Inno Setup 6 o 7: https://jrsoftware.org/isinfo.php)
;
; No se compila a mano: lo hace publicar.ps1 después de publicar la app en
; publicacion\ProcMazeLab\. El resultado es publicacion\ProcMazeLab-<versión>-instalador.exe.
;
; Se instala para el usuario actual en %LocalAppData%\Programs\ProcMaze Lab, sin permisos
; de administrador. Así la app puede escribir su config.json junto al .exe (rutas de Python
; que se cambian en Ajustes), cosa que no podría en Archivos de programa.

#ifndef Version
  #define Version "0.1.0"
#endif

[Setup]
AppId={{6F3B2C71-8D4E-4A5B-9C2E-1A7F0D3E5B92}
AppName=ProcMaze Lab
AppVersion={#Version}
AppVerName=ProcMaze Lab {#Version}
AppPublisher=AdrianColomoMoragues
AppPublisherURL=https://github.com/AdrianColomoMoragues/procmaze-lab
AppSupportURL=https://github.com/AdrianColomoMoragues/procmaze-lab
DefaultDirName={localappdata}\Programs\ProcMaze Lab
DisableProgramGroupPage=yes
PrivilegesRequired=lowest
OutputDir=..\publicacion
OutputBaseFilename=ProcMazeLab-{#Version}-instalador
SetupIconFile=..\Aplicacion_WPF\Imagenes\icono.ico
UninstallDisplayIcon={app}\Aplicacion_WPF.exe
UninstallDisplayName=ProcMaze Lab
Compression=lzma2
SolidCompression=yes
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "spanish"; MessagesFile: "compiler:Languages\Spanish.isl"

[Tasks]
Name: "escritorio"; Description: "Crear un acceso directo en el escritorio"; Flags: unchecked

[Files]
Source: "..\publicacion\ProcMazeLab\*"; DestDir: "{app}"; Flags: ignoreversion recursesubdirs createallsubdirs

[Icons]
Name: "{autoprograms}\ProcMaze Lab"; Filename: "{app}\Aplicacion_WPF.exe"
Name: "{autodesktop}\ProcMaze Lab"; Filename: "{app}\Aplicacion_WPF.exe"; Tasks: escritorio

[Run]
Filename: "{app}\Aplicacion_WPF.exe"; Description: "Abrir ProcMaze Lab"; Flags: nowait postinstall skipifsilent

[UninstallDelete]
; config.json lo crea la app al arrancar; las preferencias (%AppData%) y los GIF (Documentos) se conservan
Type: files; Name: "{app}\config.json"

[Messages]
spanish.FinishedLabel=ProcMaze Lab se ha instalado.%n%nPara jugar, probar modelos y ver resultados necesita el proyecto de Python proyecto-rl-procgen con su entorno .venv (ver el README). Si no está en C:\proyectos\proyecto-rl-procgen, indica su ruta en Ajustes.
