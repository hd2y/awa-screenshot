Unicode true
RequestExecutionLevel user
SetCompressor /SOLID lzma
SetCompressorDictSize 16
SetDatablockOptimize on
SetCompress force
AllowRootDirInstall false
ManifestDPIAware true
!ifndef RID
  !define RID "win-x64"
!endif
!ifndef PublishDir
  !define PublishDir "..\artifacts\publish"
!endif
!include "x64.nsh"
!include "LogicLib.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\AwAScreenshot"
!define RUN "Software\Microsoft\Windows\CurrentVersion\Run"

Name "轻截图 · AwAScreenshot ${AppVersion}"
OutFile "..\artifacts\packages\AwAScreenshot-v${AppVersion}-${RID}-setup.exe"
InstallDir "$LOCALAPPDATA\Programs\AwAScreenshot"
Icon "..\Snap.Desktop\snap.ico"
UninstallIcon "..\Snap.Desktop\snap.ico"
BrandingText "AwAScreenshot"
Page instfiles
UninstPage uninstConfirm
UninstPage instfiles
LoadLanguageFile "${NSISDIR}/Contrib/Language files/SimpChinese.nlf"
ShowInstDetails nevershow
ShowUninstDetails nevershow

Function .onInit
  !if "${RID}" == "win-arm64"
    ${IfNot} ${IsNativeARM64}
  !else
    ${IfNot} ${IsNativeAMD64}
  !endif
    MessageBox MB_OK|MB_ICONEXCLAMATION "请下载与当前 CPU 架构匹配的安装包。" /SD IDOK
    Abort
  ${EndIf}
  SetRegView 64
  ReadRegStr $0 HKCU "Software\Microsoft\Windows\CurrentVersion\Uninstall\hd2y.AwAScreenshot_is1" "UninstallString"
  StrCmp $0 "" +3
  MessageBox MB_OK|MB_ICONINFORMATION "请先卸载旧版 Inno Setup 安装的轻截图。个人设置和截图会保留。" /SD IDOK
  Abort
  IfSilent +3
  MessageBox MB_OKCANCEL|MB_ICONQUESTION "安装轻截图到 $INSTDIR？请先从托盘退出运行中的轻截图。" IDOK +2
  Abort
FunctionEnd

Section
  SetShellVarContext current
  SetOutPath "$INSTDIR"
  SetOverwrite on
  File "${PublishDir}\AwAScreenshot.exe"
  File "..\LICENSE"
  File "..\THIRD-PARTY-NOTICES.txt"
  WriteUninstaller "$INSTDIR\uninstall.exe"
  CreateShortcut "$SMPROGRAMS\AwAScreenshot.lnk" "$INSTDIR\AwAScreenshot.exe" "--show"
  WriteRegStr HKCU "${KEY}" "DisplayName" "轻截图 · AwAScreenshot"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "${AppVersion}"
  WriteRegStr HKCU "${KEY}" "Publisher" "hd2y"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\AwAScreenshot.exe"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\uninstall.exe"'
  WriteRegDWORD HKCU "${KEY}" "NoModify" 1
  WriteRegDWORD HKCU "${KEY}" "NoRepair" 1
  IfSilent +2
  Exec '"$INSTDIR\AwAScreenshot.exe" --show'
SectionEnd

Section "Uninstall"
  SetRegView 64
  SetShellVarContext current
  ClearErrors
  Delete "$INSTDIR\AwAScreenshot.exe"
  IfErrors 0 +3
  MessageBox MB_OK|MB_ICONEXCLAMATION "请先从托盘退出轻截图，再运行卸载程序。" /SD IDOK
  Abort
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\THIRD-PARTY-NOTICES.txt"
  Delete "$INSTDIR\uninstall.exe"
  Delete "$SMPROGRAMS\AwAScreenshot.lnk"
  ReadRegStr $0 HKCU "${RUN}" "AwAScreenshot"
  StrCmp $0 '"$INSTDIR\AwAScreenshot.exe" --tray' 0 +2
  DeleteRegValue HKCU "${RUN}" "AwAScreenshot"
  DeleteRegKey HKCU "${KEY}"
  RMDir "$INSTDIR"
SectionEnd
