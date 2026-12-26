Unicode true
RequestExecutionLevel user
Name "Tymra"
OutFile "..\dist\Tymra-Setup-${VERSION}-win-x64.exe"
InstallDir "$LOCALAPPDATA\Programs\Tymra"
Icon "..\assets\Tymra.ico"
UninstallIcon "..\assets\Tymra.ico"
VIProductVersion "${VERSION}.0"
VIAddVersionKey "ProductName" "Tymra"
VIAddVersionKey "FileDescription" "Tymra Setup"
VIAddVersionKey "FileVersion" "${VERSION}"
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
FunctionEnd

Section
  InitPluginsDir
  SetOutPath "$PLUGINSDIR"
  File "/oname=Tymra.exe" "${BINARY}"
  File "..\LICENSE"
  File "..\docs\Lucide-LICENSE.txt"
  File "..\docs\Notices.md"
  WriteUninstaller "$PLUGINSDIR\Uninstall.exe"
  StrCpy $1 "interactive"
  IfSilent 0 +2
  StrCpy $1 "silent"
  ClearErrors
  ExecWait '"$PLUGINSDIR\Tymra.exe" --setup "$INSTDIR" $1' $0
  IfErrors failed
  StrCmp $0 0 done
failed:
  SetErrorLevel 32
  Abort
done:
SectionEnd

Section "Uninstall"
  SetRegView 64
  IfFileExists "$INSTDIR\portable.flag" failed
  ReadRegStr $0 HKCU "${KEY}" "InstallLocation"
  StrCmp $0 "$INSTDIR" 0 failed
  ClearErrors
  Delete "$INSTDIR\Tymra.exe"
  IfErrors failed
  Delete "$INSTDIR\LICENSE"
  Delete "$INSTDIR\Lucide-LICENSE.txt"
  Delete "$INSTDIR\Notices.md"
  Delete "$INSTDIR\Tymra.install"
  Delete "$SMPROGRAMS\Tymra.lnk"
  DeleteRegKey HKCU "${KEY}"
  Delete "$INSTDIR\Uninstall.exe"
  RMDir "$INSTDIR"
  Goto done
failed:
  MessageBox MB_OK "Close Tymra and retry from the registered installation." /SD IDOK
  SetErrorLevel 32
  Abort
done:
SectionEnd
