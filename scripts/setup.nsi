Unicode True
RequestExecutionLevel user
ManifestSupportedOS all
ManifestDPIAware true
SetCompressor /SOLID zlib
CRCCheck force
Name "ZH Atlas"
OutFile "${OUTPUT}"
InstallDir "$LOCALAPPDATA\Programs\ZH Atlas"
BrandingText "ZH Entertainment"
; MUI2 assigns both icons when the interface is inserted, after the pages.
; Set its source paths so that it cannot replace the compass with stock icons.
!define MUI_ICON "${PORTABLE}\assets\atlas.ico"
!define MUI_UNICON "${PORTABLE}\assets\atlas.ico"
ShowInstDetails show
ShowUninstDetails show

!include 'FileFunc.nsh'
!include "MUI2.nsh"
!include "WinVer.nsh"
!include "x64.nsh"
!define ARP "Software\Microsoft\Windows\CurrentVersion\Uninstall\ZHAtlas"
!define CLASS "Software\Classes\ZHAtlas.Project"
!define EXT "Software\Classes\.zhatlas"
!define MUI_ABORTWARNING
!insertmacro MUI_PAGE_WELCOME
!insertmacro MUI_PAGE_COMPONENTS
!insertmacro MUI_PAGE_INSTFILES
!insertmacro MUI_PAGE_FINISH
!insertmacro MUI_UNPAGE_CONFIRM
!insertmacro MUI_UNPAGE_INSTFILES
!insertmacro MUI_LANGUAGE "French"
!insertmacro MUI_LANGUAGE "English"

LangString Unsupported ${LANG_FRENCH} "ZH Atlas nécessite Windows 11 x64."
LangString Unsupported ${LANG_ENGLISH} "ZH Atlas requires Windows 11 x64."
LangString AppName ${LANG_FRENCH} "ZH Atlas et son environnement .NET"
LangString AppName ${LANG_ENGLISH} "ZH Atlas and its .NET runtime"
LangString LinkName ${LANG_FRENCH} "Créer un raccourci sur le bureau"
LangString LinkName ${LANG_ENGLISH} "Create a desktop shortcut"
LangString Association ${LANG_FRENCH} "Associer les projets .zhatlas"
LangString Association ${LANG_ENGLISH} "Associate .zhatlas projects"
LangString Failed ${LANG_FRENCH} "Échec de l’installation. Fermez ZH Atlas et réessayez."
LangString Failed ${LANG_ENGLISH} "Installation failed. Close ZH Atlas and try again."

Function .onInit
    ${IfNot} ${IsNativeAMD64}
    ${OrIfNot} ${AtLeastWin11}
    ${OrIf} ${IsServerOS}
        MessageBox MB_ICONSTOP|MB_OK "$(Unsupported)" /SD IDOK
        Abort
    ${EndIf}
    SetRegView 64
    SetShellVarContext current
    StrCpy $INSTDIR "$LOCALAPPDATA\Programs\ZH Atlas"
    !ifdef SMOKE_DIRECTORY
        StrCpy $INSTDIR "${SMOKE_DIRECTORY}"
    !endif
    ${GetParameters} $0
    ClearErrors
    ${GetOptions} "$0" "/UPDATE" $1
    IfErrors normalLaunch
        IfFileExists "$INSTDIR\ZHAtlas.exe" 0 busy
        ; Exclude new sessions and wait for every running editor to release the image.
        System::Call 'kernel32::CreateFileW(w "$INSTDIR\update.lock", i 0x40000000, i 0, p 0, i 4, i 0x04000000, p 0) p.r2'
        IntCmp $2 -1 busy
        StrCpy $3 120
        retryImage:
        System::Call 'kernel32::CreateFileW(w "$INSTDIR\ZHAtlas.exe", i 0x40000000, i 0, p 0, i 3, i 0, p 0) p.r4'
        IntCmp $4 -1 waitImage
        System::Call 'kernel32::CloseHandle(p r4)'
        Sleep 500
        Goto normalLaunch
        waitImage:
        Sleep 250
        IntOp $3 $3 - 1
        IntCmp $3 0 busy busy retryImage
        busy:
        SetErrorLevel 32
        Quit
    normalLaunch:
    ClearErrors
FunctionEnd

Section "$(AppName)" Main
    SectionIn RO
    ClearErrors
    SetOutPath "$INSTDIR"
    SetOverwrite on
    File /r /x "*.zhatlas" "${PORTABLE}\*"
    IfErrors failed
    !if /FileExists "${PORTABLE}\samples\*.zhatlas"
        SetOutPath "$INSTDIR\samples"
        SetOverwrite off
        File "${PORTABLE}\samples\*.zhatlas"
        SetOverwrite on
        SetOutPath "$INSTDIR"
    !endif
    ClearErrors
    WriteUninstaller "$INSTDIR\Uninstall.exe"
    !ifndef SMOKE_DIRECTORY
    WriteRegStr HKCU "${ARP}" "DisplayName" "ZH Atlas"
    WriteRegStr HKCU "${ARP}" "DisplayVersion" "${VERSION}"
    WriteRegStr HKCU "${ARP}" "Publisher" "ZH Entertainment"
    WriteRegStr HKCU "${ARP}" "DisplayIcon" '"$INSTDIR\ZHAtlas.exe",0'
    WriteRegStr HKCU "${ARP}" "InstallLocation" "$INSTDIR"
    WriteRegStr HKCU "${ARP}" "UninstallString" '"$INSTDIR\Uninstall.exe"'
    WriteRegDWORD HKCU "${ARP}" "NoModify" 1
    WriteRegDWORD HKCU "${ARP}" "NoRepair" 1
    CreateShortcut "$SMPROGRAMS\ZH Atlas.lnk" "$INSTDIR\ZHAtlas.exe" "" "$INSTDIR\ZHAtlas.exe" 0
    !endif
    IfErrors failed done
    failed:
        MessageBox MB_ICONSTOP|MB_OK "$(Failed)" /SD IDOK
        Abort
    done:
SectionEnd

Section /o "$(LinkName)" Shortcut
    !ifndef SMOKE_DIRECTORY
    ClearErrors
    CreateShortcut "$DESKTOP\ZH Atlas.lnk" "$INSTDIR\ZHAtlas.exe" "" "$INSTDIR\ZHAtlas.exe" 0
    WriteRegDWORD HKCU "${ARP}" "Desktop" 1
    ${If} ${Errors}
        MessageBox MB_ICONSTOP|MB_OK "$(Failed)" /SD IDOK
        Abort
    ${EndIf}
    !endif
SectionEnd

Section "$(Association)" Associate
    !ifndef SMOKE_DIRECTORY
    ClearErrors
    IfSilent skipAssociation normalAssociation
    skipAssociation:
    Return
    normalAssociation:
    WriteRegStr HKCU "${CLASS}" "" "ZH Atlas"
    WriteRegStr HKCU "${CLASS}\DefaultIcon" "" '"$INSTDIR\ZHAtlas.exe",0'
    WriteRegStr HKCU "${CLASS}\shell\open\command" "" '"$INSTDIR\ZHAtlas.exe" "%1"'
    WriteRegNone HKCU "${EXT}\OpenWithProgids" "ZHAtlas.Project"
    ${If} ${Errors}
        MessageBox MB_ICONSTOP|MB_OK "$(Failed)" /SD IDOK
        Abort
    ${EndIf}
    ReadRegStr $0 HKCU "${EXT}" ""
    ${If} $0 == ""
        ClearErrors
        WriteRegStr HKCU "${EXT}" "" "ZHAtlas.Project"
        ${If} ${Errors}
            MessageBox MB_ICONSTOP|MB_OK "$(Failed)" /SD IDOK
            Abort
        ${EndIf}
    ${EndIf}
    System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
    !endif
SectionEnd

!insertmacro MUI_FUNCTION_DESCRIPTION_BEGIN
    !insertmacro MUI_DESCRIPTION_TEXT ${Main} "$(AppName)"
    !insertmacro MUI_DESCRIPTION_TEXT ${Shortcut} "$(LinkName)"
    !insertmacro MUI_DESCRIPTION_TEXT ${Associate} "$(Association)"
!insertmacro MUI_FUNCTION_DESCRIPTION_END

Section "Uninstall"
    SetRegView 64
    SetShellVarContext current
    !ifdef SMOKE_DIRECTORY
        StrCmp $INSTDIR "${SMOKE_DIRECTORY}" +2
        Abort
    !else
    ReadRegStr $0 HKCU "${ARP}" "InstallLocation"
    ${If} $0 != $INSTDIR
        Abort
    ${EndIf}
    ReadRegDWORD $0 HKCU "${ARP}" "Desktop"
    ${If} $0 == 1
        Delete "$DESKTOP\ZH Atlas.lnk"
    ${EndIf}
    Delete "$SMPROGRAMS\ZH Atlas.lnk"
    ReadRegStr $0 HKCU "${EXT}" ""
    ${If} $0 == "ZHAtlas.Project"
        DeleteRegValue HKCU "${EXT}" ""
    ${EndIf}
    DeleteRegValue HKCU "${EXT}\OpenWithProgids" "ZHAtlas.Project"
    DeleteRegKey /ifempty HKCU "${EXT}\OpenWithProgids"
    DeleteRegKey /ifempty HKCU "${EXT}"
    DeleteRegKey HKCU "${CLASS}"
    DeleteRegKey HKCU "${ARP}"
    System::Call 'shell32::SHChangeNotify(i 0x08000000, i 0, p 0, p 0)'
    !endif
    !include "${REMOVAL}"
    Delete "$INSTDIR\Uninstall.exe"
    RMDir "$INSTDIR"
SectionEnd
