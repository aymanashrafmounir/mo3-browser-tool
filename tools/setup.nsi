Unicode true
RequestExecutionLevel user
Name "Tymra"
OutFile "..\dist\Tymra-Setup-2.0.0-win-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\Tymra"
Icon "..\assets\Tymra.ico"
UninstallIcon "..\assets\Tymra.ico"
VIProductVersion "2.0.0.0"
VIAddVersionKey "ProductName" "Tymra"
VIAddVersionKey "FileDescription" "Tymra Setup"
VIAddVersionKey "FileVersion" "2.0.0"
VIAddVersionKey "LegalCopyright" "Tymra contributors"
!include "x64.nsh"
!include "LogicLib.nsh"
!define KEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\Tymra"
Page instfiles
UninstPage uninstConfirm
UninstPage instfiles

Function .onInit
  SetRegView 64
  ReadRegDWORD $0 HKLM "SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full" "Release"
  ${IfNot} ${RunningX64}
  ${OrIf} $0 < 528040
    MessageBox MB_OK "Requires Windows x64 and Microsoft .NET Framework 4.8 or newer." /SD IDOK
    Abort
  ${EndIf}
  IfFileExists "$INSTDIR\Tymra.exe" 0 ready
  ClearErrors
  FileOpen $1 "$INSTDIR\Tymra.exe" a
  IfErrors busy
  FileClose $1
  Goto ready
busy:
  MessageBox MB_OK "Close Tymra before upgrading or repairing." /SD IDOK
  SetErrorLevel 32
  Abort
ready:
  MessageBox MB_OKCANCEL "Install or repair Tymra for this account? Close Tymra first. Profile data will be preserved." /SD IDOK IDOK +2
  Abort
FunctionEnd

Section
  SetRegView 64
  SetOutPath "$INSTDIR"
  File "..\src\bin\Tymra.exe"
  File "..\LICENSE"
  File "..\docs\Lucide-LICENSE.txt"
  File "..\docs\Notices.md"
  WriteUninstaller "$INSTDIR\Uninstall.exe"
  CreateShortcut "$SMPROGRAMS\Tymra.lnk" "$INSTDIR\Tymra.exe"
  WriteRegStr HKCU "${KEY}" "DisplayName" "Tymra"
  WriteRegStr HKCU "${KEY}" "DisplayVersion" "2.0.0"
  WriteRegStr HKCU "${KEY}" "DisplayIcon" "$INSTDIR\Tymra.exe"
  WriteRegStr HKCU "${KEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
SectionEnd

Section "Uninstall"
  SetRegView 64
  Delete "$INSTDIR\Tymra.exe"
  IfErrors 0 +3
    MessageBox MB_OK "Close Tymra and retry." /SD IDOK
    Abort
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Lucide-LICENSE.txt"
  Delete "$INSTDIR\Notices.md"
  Delete "$SMPROGRAMS\Tymra.lnk"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
SectionEnd
