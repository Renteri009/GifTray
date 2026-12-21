Unicode true
!include "MUI2.nsh"
!include "LogicLib.nsh"
!define APPKEY "Software\Microsoft\Windows\CurrentVersion\Uninstall\GifTray"
Name "GifTray 1.0.1"
RequestExecutionLevel user
InstallDir "$LOCALAPPDATA\Programs\GifTray"
SetCompressor /SOLID lzma
!ifdef QA
OutFile "work\Trial.exe"
!define DESK "$INSTDIR\Desktop"
!define MENU "$INSTDIR\Menu"
!define BOOT "$INSTDIR\Startup"
!else
OutFile "GifTray-Setup.exe"
!define DESK "$DESKTOP"
!define MENU "$SMPROGRAMS"
!define BOOT "$SMSTARTUP"
!endif
VIProductVersion "1.0.1.0"
VIAddVersionKey "ProductName" "GifTray"
VIAddVersionKey "FileDescription" "Установка GifTray"
VIAddVersionKey "FileVersion" "1.0.1"
VIAddVersionKey "LegalCopyright" "GifTray"
!define MUI_ICON "tray.ico"
!define MUI_UNICON "tray.ico"
!define MUI_ABORTWARNING
!define MUI_COMPONENTSPAGE_TEXT_TOP "GifTray открывает меню GIF по Ctrl + Alt + G. Выберите дополнительные параметры установки для текущего пользователя."
!define MUI_COMPONENTSPAGE_NODESC
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!define MUI_FINISHPAGE_RUN "$INSTDIR\GifTray.exe"
!define MUI_FINISHPAGE_RUN_TEXT "Запустить GifTray"
!define MUI_FINISHPAGE_TEXT "Нажмите Ctrl + Alt + G в поле сообщения и выберите GIF. Для выхода из программы используйте значок в трее."
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "Russian"

!macro CheckRunning
System::Call 'kernel32::OpenMutexW(i 0x100000, i 0, w "Local\GifTray_Renteri_1") p.r0'
${If} $0 != 0
System::Call 'kernel32::CloseHandle(p r0)'
MessageBox MB_ICONEXCLAMATION|MB_OK "Сначала закройте GifTray через значок в трее и повторите попытку." /SD IDOK
SetErrorLevel 2
Abort
${EndIf}
!macroend
Function .onInit
!insertmacro CheckRunning
FunctionEnd
Function un.onInit
!insertmacro CheckRunning
FunctionEnd

Section "GifTray и 6 анимированных реакций" main
SectionIn RO
SetOutPath "$INSTDIR"
File "outputs\GifTray.exe"
File "README.txt"
SetOutPath "$INSTDIR\Reactions"
File "Reactions\*.gif"
SetOutPath "$INSTDIR"
WriteUninstaller "$INSTDIR\Uninstall.exe"
!ifdef QA
CreateDirectory "${MENU}"
CreateDirectory "${DESK}"
CreateDirectory "${BOOT}"
!else
WriteRegStr HKCU "${APPKEY}" "DisplayName" "GifTray"
WriteRegStr HKCU "${APPKEY}" "DisplayVersion" "1.0.1"
WriteRegStr HKCU "${APPKEY}" "DisplayIcon" "$INSTDIR\GifTray.exe"
WriteRegStr HKCU "${APPKEY}" "InstallLocation" "$INSTDIR"
WriteRegStr HKCU "${APPKEY}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
WriteRegDWORD HKCU "${APPKEY}" "NoModify" 1
WriteRegDWORD HKCU "${APPKEY}" "NoRepair" 1
!endif
CreateShortcut "${MENU}\GifTray.lnk" "$INSTDIR\GifTray.exe"
SectionEnd
Section "Ярлык на рабочем столе" desktop
CreateShortcut "${DESK}\GifTray.lnk" "$INSTDIR\GifTray.exe"
SectionEnd
!ifndef QA
Section /o "Запускать в трее при входе в Windows" start
!else
Section "Запускать в трее при входе в Windows" start
!endif
CreateShortcut "${BOOT}\GifTray.lnk" "$INSTDIR\GifTray.exe" "--tray"
SectionEnd
Section -Final
${IfNot} ${SectionIsSelected} ${desktop}
Delete "${DESK}\GifTray.lnk"
${EndIf}
${IfNot} ${SectionIsSelected} ${start}
Delete "${BOOT}\GifTray.lnk"
${EndIf}
SectionEnd
Section "Uninstall"
Delete "${BOOT}\GifTray.lnk"
Delete "${DESK}\GifTray.lnk"
Delete "${MENU}\GifTray.lnk"
!ifndef QA
DeleteRegKey HKCU "${APPKEY}"
!endif
Delete "$INSTDIR\GifTray.exe"
Delete "$INSTDIR\README.txt"
Delete "$INSTDIR\Reactions\АХАХ.gif"
Delete "$INSTDIR\Reactions\ДА.gif"
Delete "$INSTDIR\Reactions\ЛЮБЛЮ.gif"
Delete "$INSTDIR\Reactions\НЕТ.gif"
Delete "$INSTDIR\Reactions\ОГО.gif"
Delete "$INSTDIR\Reactions\СПАСИБО.gif"
RMDir "$INSTDIR\Reactions"
Delete "$INSTDIR\Uninstall.exe"
RMDir "$INSTDIR"
SectionEnd

