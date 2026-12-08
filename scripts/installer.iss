; Wraps Velopack's Setup.exe so Nuvora Player installs into C:\Apps\NuvoraPlayer by default
; (while letting the user pick another folder) and keeps Velopack's auto-updater, shortcuts,
; file associations, and Add/Remove Programs uninstaller in charge of the installed copy.

#ifndef AppVersion
  #define AppVersion "0.0.1"
#endif
#ifndef AppNumericVersion
  #define AppNumericVersion "0.0.1.0"
#endif
#ifndef VelopackSetup
  #define VelopackSetup "..\velopack-setup\VelopackSetup.exe"
#endif
#ifndef OutputDir
  #define OutputDir "..\Releases"
#endif
#ifndef AppIcon
  #define AppIcon "..\src\Player.App\Assets\app.ico"
#endif

[Setup]
AppId={{B4E7C1A2-8D3F-4E91-9A56-2F6C4E8D9B10}
AppName=Nuvora Player
AppVersion={#AppVersion}
VersionInfoVersion={#AppNumericVersion}
AppPublisher=AFU
AppPublisherURL=https://github.com/MihrimatriX/nuvora-media-player
DefaultDirName={sd}\Apps\NuvoraPlayer
AppendDefaultDirName=yes
UsePreviousAppDir=no
DisableWelcomePage=no
DisableDirPage=no
DisableProgramGroupPage=yes
DisableReadyPage=no
DirExistsWarning=no
CreateAppDir=no
CreateUninstallRegKey=no
Uninstallable=no
PrivilegesRequired=lowest
OutputDir={#OutputDir}
OutputBaseFilename=NuvoraPlayer-win-Setup
SetupIconFile={#AppIcon}
Compression=none
SolidCompression=no
WizardStyle=modern
ArchitecturesAllowed=x64compatible
ArchitecturesInstallIn64BitMode=x64compatible

[Languages]
Name: "turkish"; MessagesFile: "compiler:Languages\Turkish.isl"
Name: "english"; MessagesFile: "compiler:Default.isl"

[CustomMessages]
turkish.InstallingVelopack=Nuvora Player kuruluyor...
english.InstallingVelopack=Installing Nuvora Player...
turkish.NonEmptyDirError=Seçilen klasör boş değil ve mevcut bir Nuvora Player kurulumu içermiyor.%n%nLütfen boş bir klasör veya alt klasör seçin (ör. C:\Apps\NuvoraPlayer).
english.NonEmptyDirError=The selected folder is not empty and does not contain an existing Nuvora Player installation.%n%nPlease choose an empty folder or subfolder (e.g. C:\Apps\NuvoraPlayer).
turkish.RootDirError=Uygulama doğrudan bir sürücü köküne kurulamaz. Lütfen bir alt klasör seçin (ör. C:\Apps\NuvoraPlayer).
english.RootDirError=Cannot install directly to a drive root. Please choose a subfolder (e.g. C:\Apps\NuvoraPlayer).
turkish.VelopackFailed=Kurulum tamamlanamadı (hata kodu: %1). Klasöre yazma izniniz olduğundan emin olun veya farklı bir klasör seçin.
english.VelopackFailed=Installation failed (exit code: %1). Make sure you have write access to the selected folder or choose a different location.
turkish.InstallFailedHeading=Nuvora Player kurulamadı
english.InstallFailedHeading=Nuvora Player could not be installed
turkish.InstallFailedBody=Kurulum sırasında bir hata oluştu. Klasör yazma izinlerini kontrol edip kurulumu yeniden deneyebilirsiniz.
english.InstallFailedBody=An error occurred during installation. Please check folder write permissions and try running setup again.

[Files]
Source: "{#VelopackSetup}"; DestDir: "{tmp}"; DestName: "VelopackSetup.exe"; Flags: deleteafterinstall

[Run]
Filename: "{app}\NuvoraPlayer.exe"; Description: "{cm:LaunchProgram,Nuvora Player}"; Flags: nowait postinstall skipifsilent; Check: DidInstallSucceed

[Code]
var
  InstallSucceeded: Boolean;
  PreservedDataDir: String;

function DidInstallSucceed: Boolean;
begin
  Result := InstallSucceeded;
end;

function DirHasEntries(const Dir: String): Boolean;
var
  FindRec: TFindRec;
begin
  Result := False;
  if FindFirst(AddBackslash(Dir) + '*', FindRec) then
  begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
        begin
          Result := True;
          Break;
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

function IsExistingNuvoraInstall(const Dir: String): Boolean;
var
  Base: String;
begin
  Base := AddBackslash(Dir);
  Result := FileExists(Base + 'Update.exe') and
    (FileExists(Base + 'NuvoraPlayer.exe') or FileExists(Base + 'current\NuvoraPlayer.exe'));
end;

function IsDriveRoot(const Dir: String): Boolean;
var
  Cleaned: String;
begin
  Cleaned := RemoveBackslashUnlessRoot(Dir);
  Result := (Length(Cleaned) = 3) and (Cleaned[2] = ':') and (Cleaned[3] = '\');
end;

procedure CopyDirRecursive(const SrcDir, DstDir: String);
var
  FindRec: TFindRec;
  SrcPath, DstPath: String;
begin
  if not DirExists(SrcDir) then Exit;
  ForceDirectories(DstDir);
  if FindFirst(AddBackslash(SrcDir) + '*', FindRec) then
  begin
    try
      repeat
        if (FindRec.Name <> '.') and (FindRec.Name <> '..') then
        begin
          SrcPath := AddBackslash(SrcDir) + FindRec.Name;
          DstPath := AddBackslash(DstDir) + FindRec.Name;
          if (FindRec.Attributes and FILE_ATTRIBUTE_DIRECTORY) <> 0 then
            CopyDirRecursive(SrcPath, DstPath)
          else if not FileExists(DstPath) then
            FileCopy(SrcPath, DstPath, False);
        end;
      until not FindNext(FindRec);
    finally
      FindClose(FindRec);
    end;
  end;
end;

function NextButtonClick(CurPageID: Integer): Boolean;
var
  Dir: String;
begin
  Result := True;
  if CurPageID = wpSelectDir then
  begin
    Dir := RemoveBackslashUnlessRoot(WizardDirValue);
    if IsDriveRoot(Dir) then
    begin
      MsgBox(CustomMessage('RootDirError'), mbError, MB_OK);
      Result := False;
      Exit;
    end;
    if DirExists(Dir) and DirHasEntries(Dir) and (not IsExistingNuvoraInstall(Dir)) then
    begin
      MsgBox(CustomMessage('NonEmptyDirError'), mbError, MB_OK);
      Result := False;
      Exit;
    end;
  end;
end;

procedure CurStepChanged(CurStep: TSetupStep);
var
  TargetDir, DataDir, VelopackExe, Params: String;
  ResultCode: Integer;
begin
  if CurStep = ssInstall then
  begin
    InstallSucceeded := False;
    PreservedDataDir := '';
    TargetDir := RemoveBackslashUnlessRoot(ExpandConstant('{app}'));
    DataDir := AddBackslash(TargetDir) + 'data';
    if DirExists(DataDir) and DirHasEntries(DataDir) then
    begin
      PreservedDataDir := ExpandConstant('{tmp}\preserved-data');
      CopyDirRecursive(DataDir, PreservedDataDir);
    end;
  end
  else if CurStep = ssPostInstall then
  begin
    TargetDir := RemoveBackslashUnlessRoot(ExpandConstant('{app}'));
    VelopackExe := ExpandConstant('{tmp}\VelopackSetup.exe');
    Params := '--silent --installto "' + TargetDir + '"';

    WizardForm.StatusLabel.Caption := CustomMessage('InstallingVelopack');
    WizardForm.ProgressGauge.Style := npbstMarquee;
    try
      if Exec(VelopackExe, Params, '', SW_HIDE, ewWaitUntilTerminated, ResultCode) and (ResultCode = 0) then
      begin
        InstallSucceeded := True;
        if (PreservedDataDir <> '') and DirExists(PreservedDataDir) then
          CopyDirRecursive(PreservedDataDir, AddBackslash(TargetDir) + 'data');
      end
      else
      begin
        InstallSucceeded := False;
        if not WizardSilent then
          MsgBox(FmtMessage(CustomMessage('VelopackFailed'), [IntToStr(ResultCode)]), mbError, MB_OK);
      end;
    finally
      WizardForm.ProgressGauge.Style := npbstNormal;
      WizardForm.ProgressGauge.Position := WizardForm.ProgressGauge.Max;
    end;
  end;
end;

procedure CurPageChanged(CurPageID: Integer);
begin
  if (CurPageID = wpFinished) and (not InstallSucceeded) then
  begin
    WizardForm.FinishedHeadingLabel.Caption := CustomMessage('InstallFailedHeading');
    WizardForm.FinishedLabel.Caption := CustomMessage('InstallFailedBody');
  end;
end;
