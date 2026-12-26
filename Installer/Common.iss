; ================================================
; Common.iss - Simple File Encoding Viewer 公共安装与卸载配置 (Inno Setup 7+)
; ================================================
#if Ver < EncodeVer(7,0,0)
  #error Inno Setup 7.0 or newer is required to compile this installer.
#endif

#define MyAppName "Simple File Encoding Viewer"
#define MyAppName2 "SimpleFileEncodingViewer"
#define MyAppPublisher "RainbowWolfer"
#define MyAppCompanyName "RainbowWolfer"
#define MyAppURL "https://github.com/RainbowWolfer/SimpleFileEncodingViewer"
#define MyAppExeName "SimpleFileEncodingViewer.exe"
#define MyAppDataDir "{localappdata}\" + MyAppCompanyName + "\" + MyAppName2

#ifndef TargetArch
  #define TargetArch "x64"
#endif

#if TargetArch == "arm64"
  #define TargetRid "win-arm64"
  #define ArchTag "ARM64"
  #define ArchAllowed "arm64"
  #define ArchInstall64 "arm64"
#else
  #define TargetRid "win-x64"
  #define ArchTag "Win64"
  #define ArchAllowed "x64compatible"
  #define ArchInstall64 "x64compatible"
#endif

#ifndef BuildOutputDir
  #define BuildOutputDir "..\bin\Publish\" + TargetRid
#endif

#define MainExePath BuildOutputDir + "\" + MyAppExeName
#define CopyrightYear GetDateTimeString('yyyy', '', '')
#if FileExists(MainExePath)
  #define ExeFileVersion GetVersionNumbersString(MainExePath)
#else
  #define ExeFileVersion "1.0.0.0"
#endif

#ifndef MyAppVersion
  #if Copy(ExeFileVersion, Len(ExeFileVersion) - 1, 2) == ".0"
    #define MyAppVersion Copy(ExeFileVersion, 1, Len(ExeFileVersion) - 2)
  #else
    #define MyAppVersion ExeFileVersion
  #endif
#endif

#ifndef SetupOutputDir
  #define SetupOutputDir ".\Output"
#endif

#ifndef SetupOutputBaseFilename
  #define SetupOutputBaseFilename MyAppName2 + "_V" + MyAppVersion + "_" + ArchTag + "_Installer"
#endif

[Setup]
AppId={{6D98FD11-868D-451B-86D0-799F929C9B1B}
AppName={#MyAppName}
AppVersion={#MyAppVersion}
AppVerName={#MyAppName} {#MyAppVersion}
AppPublisher={#MyAppPublisher}
AppPublisherURL={#MyAppURL}
AppSupportURL={#MyAppURL}
AppUpdatesURL={#MyAppURL}

VersionInfoVersion={#ExeFileVersion}
VersionInfoTextVersion={#MyAppVersion}
VersionInfoProductName={#MyAppName}
VersionInfoProductVersion={#ExeFileVersion}
VersionInfoProductTextVersion={#MyAppVersion}
VersionInfoCompany={#MyAppCompanyName}
VersionInfoDescription={#MyAppName} Installer
VersionInfoCopyright=Copyright (C) {#CopyrightYear} {#MyAppPublisher}

DefaultDirName={autopf}\{#MyAppCompanyName}\{#MyAppName}
SetupIconFile=..\AppIcon.ico
UninstallDisplayIcon={app}\{#MyAppExeName}

WizardStyle=modern dynamic
CloseApplications=yes
RestartApplications=no
ChangesAssociations=no
DisableProgramGroupPage=yes
PrivilegesRequired=admin
ShowLanguageDialog=auto

Compression=lzma2/ultra
SolidCompression=yes
OutputDir={#SetupOutputDir}
OutputBaseFilename={#SetupOutputBaseFilename}

LicenseFile=..\LICENSE
ArchitecturesAllowed={#ArchAllowed}
ArchitecturesInstallIn64BitMode={#ArchInstall64}

[Languages]
Name: "english"; MessagesFile: "compiler:Default.isl"
Name: "chinesesimplified"; MessagesFile: "compiler:Languages\ChineseSimplified.isl"

[CustomMessages]
english.AdditionalTasks=Additional tasks:
chinesesimplified.AdditionalTasks=附加任务:

english.AddFolderContextMenu=Add "Scan Encoding with Simple File Encoding Viewer" to folder context menu
chinesesimplified.AddFolderContextMenu=添加「使用简易文件编码查看器扫描编码」到文件夹右键菜单

english.ContextMenuName=Scan Encoding with Simple File Encoding Viewer
chinesesimplified.ContextMenuName=使用简易文件编码查看器扫描编码

english.CreateUninstallShortcut=Create uninstall shortcut in Start Menu
chinesesimplified.CreateUninstallShortcut=在开始菜单中创建卸载快捷方式

english.UninstallProgram=Uninstall {#MyAppName}
chinesesimplified.UninstallProgram=卸载 {#MyAppName}

english.UninstallWizardTitle=Uninstall Wizard - {#MyAppName}
chinesesimplified.UninstallWizardTitle=卸载向导 - {#MyAppName}

english.UninstallProcessRunning=Warning: {#MyAppName} is detected to be running.%nClicking "Continue Uninstall" will force close the program.
chinesesimplified.UninstallProcessRunning=警告：检测到 {#MyAppName} 正在运行。%n点击“继续卸载”将会强制关闭该程序。

english.UninstallPreparing=You are about to uninstall {#MyAppName}.
chinesesimplified.UninstallPreparing=您正在准备卸载 {#MyAppName}。

english.KeepUserData=Keep user configuration data (located in AppData\Local directory)
chinesesimplified.KeepUserData=保留用户配置数据 (位于 AppData\Local 目录中)

english.ContinueUninstall=Continue Uninstall
chinesesimplified.ContinueUninstall=继续卸载

english.UninstallCancel=Cancel
chinesesimplified.UninstallCancel=取消

[Tasks]
Name: "desktopicon"; Description: "{cm:CreateDesktopIcon}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "uninstshortcut"; Description: "{cm:CreateUninstallShortcut}"; GroupDescription: "{cm:AdditionalIcons}"
Name: "contextmenu"; Description: "{cm:AddFolderContextMenu}"; GroupDescription: "{cm:AdditionalTasks}"

[Registry]
; Windows 资源管理器文件夹右键快捷扫描
Root: HKA; Subkey: "Software\Classes\Directory\shell\ScanWithSimpleFileEncodingViewer"; ValueType: string; ValueName: ""; ValueData: "{cm:ContextMenuName}"; Tasks: contextmenu; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Directory\shell\ScanWithSimpleFileEncodingViewer"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#MyAppExeName},0"; Tasks: contextmenu; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Directory\shell\ScanWithSimpleFileEncodingViewer\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%1"""; Tasks: contextmenu; Flags: uninsdeletekey

Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\ScanWithSimpleFileEncodingViewer"; ValueType: string; ValueName: ""; ValueData: "{cm:ContextMenuName}"; Tasks: contextmenu; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\ScanWithSimpleFileEncodingViewer"; ValueType: string; ValueName: "Icon"; ValueData: "{app}\{#MyAppExeName},0"; Tasks: contextmenu; Flags: uninsdeletekey
Root: HKA; Subkey: "Software\Classes\Directory\Background\shell\ScanWithSimpleFileEncodingViewer\command"; ValueType: string; ValueName: ""; ValueData: """{app}\{#MyAppExeName}"" ""%V"""; Tasks: contextmenu; Flags: uninsdeletekey

Root: HKA; Subkey: "Software\Microsoft\Windows\CurrentVersion\App Paths\{#MyAppExeName}"; ValueType: string; ValueName: ""; ValueData: "{app}\{#MyAppExeName}"; Flags: uninsdeletekey

[Icons]
Name: "{autoprograms}\{#MyAppCompanyName}\{#MyAppName}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; WorkingDir: "{app}"
Name: "{autodesktop}\{#MyAppName}"; Filename: "{app}\{#MyAppExeName}"; Tasks: desktopicon; WorkingDir: "{app}"
Name: "{autoprograms}\{#MyAppCompanyName}\{#MyAppName}\{cm:UninstallProgram}"; Filename: "{uninstallexe}"; Tasks: uninstshortcut

[UninstallDelete]
Type: filesandordirs; Name: "{app}"

[Run]
Filename: "{app}\{#MyAppExeName}"; Description: "{cm:LaunchProgram,{#StringChange(MyAppName, '&', '&&')}}"; Flags: nowait postinstall skipifsilent

[Code]
#include "CodeDependencies.iss"

function InitializeSetup: Boolean;
begin
  Dependency_AddDotNet100Desktop;
  Result := True;
end;

var
  ShouldDeleteAppData: Boolean;

function IsAppProcessRunning(): Boolean;
var
  ResultCode, I: Integer;
  Output: TExecOutput;
  Prefix: String;
begin
  Result := False;
  Prefix := '"' + Lowercase('{#MyAppExeName}') + '",';
  if ExecAndCaptureOutput(ExpandConstant('{sys}\tasklist.exe'),
    '/NH /FO CSV /FI "IMAGENAME eq {#MyAppExeName}"', '',
    SW_HIDE, ewWaitUntilTerminated, ResultCode, Output) and (ResultCode = 0) then
  begin
    for I := 0 to GetArrayLength(Output.StdOut) - 1 do
    begin
      if Pos(Prefix, Lowercase(Trim(Output.StdOut[I]))) = 1 then
      begin
        Result := True;
        exit;
      end;
    end;
  end;
end;

procedure ForceStopAppProcess();
var
  ResultCode: Integer;
begin
  Exec(ExpandConstant('{sys}\taskkill.exe'), '/F /IM {#MyAppExeName} /T', '', SW_HIDE, ewWaitUntilTerminated, ResultCode);
  Sleep(400);
end;

function PromptUninstallOptions(): Boolean;
var
  CustomForm: TSetupForm;
  ProcessRunning, HasAppData: Boolean;
  InfoLabel: TNewStaticText;
  KeepDataCheck: TNewCheckBox;
  BtnUninstall, BtnCancel: TNewButton;
  BtnWidth, BtnHeight, MarginX: Integer;
begin
  if UninstallSilent then
  begin
    if IsAppProcessRunning() then
    begin
      ForceStopAppProcess();
    end;
    ShouldDeleteAppData := False;
    Result := True;
    exit;
  end;

  Result := False;
  ShouldDeleteAppData := False;
  ProcessRunning := IsAppProcessRunning();
  HasAppData := DirExists(ExpandConstant('{#MyAppDataDir}'));

  // CreateCustomForm 内部自动按当前 DPI 缩放窗口尺寸，传参保持 100% DPI 基准值
  CustomForm := CreateCustomForm(480, 210, False, True);
  try
    CustomForm.Caption := ExpandConstant('{cm:UninstallWizardTitle}');
    CustomForm.Position := poScreenCenter;

    MarginX := ScaleX(20);

    InfoLabel := TNewStaticText.Create(CustomForm);
    InfoLabel.Parent := CustomForm;
    InfoLabel.Left := MarginX;
    InfoLabel.Top := ScaleY(18);
    InfoLabel.AutoSize := False;
    InfoLabel.Width := CustomForm.ClientWidth - (MarginX * 2);
    InfoLabel.Height := ScaleY(105);
    InfoLabel.WordWrap := True;
    if ProcessRunning then
      InfoLabel.Caption := ExpandConstant('{cm:UninstallProcessRunning}')
    else
      InfoLabel.Caption := ExpandConstant('{cm:UninstallPreparing}');

    KeepDataCheck := TNewCheckBox.Create(CustomForm);
    KeepDataCheck.Parent := CustomForm;
    KeepDataCheck.Left := MarginX;
    KeepDataCheck.Top := ScaleY(130);
    KeepDataCheck.Width := CustomForm.ClientWidth - (MarginX * 2);
    KeepDataCheck.Height := ScaleY(24);
    KeepDataCheck.Caption := ExpandConstant('{cm:KeepUserData}');
    KeepDataCheck.Checked := True;
    KeepDataCheck.Visible := HasAppData;

    BtnWidth := CustomForm.CalculateButtonWidth([
      ExpandConstant('{cm:ContinueUninstall}'),
      ExpandConstant('{cm:UninstallCancel}')
    ]);
    BtnHeight := ScaleY(26);

    BtnCancel := TNewButton.Create(CustomForm);
    BtnCancel.Parent := CustomForm;
    BtnCancel.Caption := ExpandConstant('{cm:UninstallCancel}');
    BtnCancel.ModalResult := mrCancel;
    BtnCancel.Cancel := True;
    BtnCancel.Width := BtnWidth;
    BtnCancel.Height := BtnHeight;
    BtnCancel.Left := CustomForm.ClientWidth - MarginX - BtnWidth;
    BtnCancel.Top := CustomForm.ClientHeight - ScaleY(16) - BtnHeight;

    BtnUninstall := TNewButton.Create(CustomForm);
    BtnUninstall.Parent := CustomForm;
    BtnUninstall.Caption := ExpandConstant('{cm:ContinueUninstall}');
    BtnUninstall.ModalResult := mrOk;
    BtnUninstall.Default := True;
    BtnUninstall.Width := BtnWidth;
    BtnUninstall.Height := BtnHeight;
    BtnUninstall.Left := BtnCancel.Left - ScaleX(10) - BtnWidth;
    BtnUninstall.Top := BtnCancel.Top;

    if CustomForm.ShowModal() = mrOk then
    begin
      if ProcessRunning then
      begin
        ForceStopAppProcess();
      end;
      ShouldDeleteAppData := HasAppData and (not KeepDataCheck.Checked);
      Result := True;
    end;
  finally
    CustomForm.Free;
  end;
end;

procedure CurUninstallStepChanged(CurUninstallStep: TUninstallStep);
begin
  if CurUninstallStep = usUninstall then
  begin
    if not PromptUninstallOptions() then
    begin
      Abort;
    end;
  end
  else if CurUninstallStep = usPostUninstall then
  begin
    if ShouldDeleteAppData then
    begin
      DelTree(ExpandConstant('{#MyAppDataDir}'), True, True, True);
    end;
  end;
end;
