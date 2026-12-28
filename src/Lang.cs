global using static Soritgil.Lang;
using System.Globalization;

namespace Soritgil;

internal enum UiLanguage { System, Korean, English }

internal static class Lang
{
    private static readonly Dictionary<string, (string Ko, string En)> Labels = new()
    {
        ["App"] = ("소릿길", "Soritgil"),
        ["Save"] = ("저장 후 트레이로", "Save to tray"),
        ["Cancel"] = ("취소", "Cancel"),
        ["Apply"] = ("적용", "Apply"),
        ["Tray"] = ("트레이 보기", "Tray menu"),
        ["Style"] = ("화면 스타일", "Layout"),
        ["Mode"] = ("색상 모드", "Theme"),
        ["Accent"] = ("강조색", "Accent color"),
        ["Common"] = ("공통 조합키 변경", "Edit modifiers"),
        ["Pick"] = ("장치 선택", "Choose devices"),
        ["Outputs"] = ("출력 장치", "Outputs"),
        ["Profiles"] = ("오디오 프로필", "Audio profiles"),
        ["AddProfile"] = ("프로필 추가", "Add profile"),
        ["EditProfile"] = ("프로필 편집", "Edit profile"),
        ["ProfileName"] = ("프로필 이름", "Profile name"),
        ["ProfilePlayback"] = ("기본 출력", "Playback output"),
        ["ProfileCalls"] = ("통신 출력", "Communications output"),
        ["KeepCalls"] = ("현재 통신 출력 유지", "Keep current communications output"),
        ["ProfileShortcut"] = ("단축키 사용", "Assign a shortcut"),
        ["ProfileHint"] = ("설정을 저장하면 트레이에서도 프로필을 실행할 수 있습니다.", "Save your settings to use this profile from the tray."),
        ["ProfileEmpty"] = ("게임이나 통화에 쓸 출력 조합을 저장하세요.", "Save a pair of outputs for games or calls."),
        ["BadProfileName"] = ("프로필 이름을 1~32자로 입력하세요.", "Enter a profile name of 1 to 32 characters."),
        ["DuplicateProfile"] = ("이미 사용 중인 프로필 이름입니다.", "That profile name is already in use."),
        ["Edit"] = ("편집", "Edit"),
        ["Delete"] = ("삭제", "Delete"),
        ["DeleteProfile"] = ("‘{0}’ 프로필을 삭제할까요?", "Delete the profile “{0}”?"),
        ["ProfileChanged"] = ("저장하면 트레이 메뉴와 단축키에 반영됩니다.", "Save to update the tray menu and shortcuts."),
        ["RunProfile"] = ("{0} 프로필 실행", "Activate {0}"),
        ["ProfileSummary"] = ("기본 · {0}    통신 · {1}", "Playback · {0}    Calls · {1}"),
        ["Keep"] = ("유지", "Keep current"),
        ["Link"] = ("기본 통신 출력도 함께 전환", "Also switch the communications output"),
        ["LinkedHint"] = ("장치 전환 시 통신 출력도 바뀝니다. 프로필은 자체 설정을 따릅니다.", "Device switches include calls. Profiles use their own settings."),
        ["UnlinkedHint"] = ("장치 전환 시 통신 출력을 유지합니다. 프로필은 자체 설정을 따릅니다.", "Device switches keep calls unchanged. Profiles use their own settings."),
        ["AlertPosition"] = ("전환 알림 위치", "Notification position"),
        ["Preview"] = ("미리 보기", "Preview"),
        ["Alert"] = ("전환 알림", "Notification"),
        ["Current"] = ("현재 출력", "Current output"),
        ["Calls"] = ("통신 출력", "Calls"),
        ["Next"] = ("다음 장치", "Next output"),
        ["None"] = ("없음", "None"),
        ["On"] = ("켬", "On"),
        ["Off"] = ("끔", "Off"),
        ["Compact"] = ("간결하게", "Compact"),
        ["System"] = ("시스템 설정", "System"),
        ["Light"] = ("밝게", "Light"),
        ["Dark"] = ("어둡게", "Dark"),
        ["Blue"] = ("파랑", "Blue"),
        ["Mint"] = ("청록", "Teal"),
        ["Violet"] = ("보라", "Purple"),
        ["Center"] = ("하단 중앙", "Bottom center"),
        ["Right"] = ("오른쪽 하단", "Bottom right"),
        ["Silent"] = ("끄기", "Off"),
        ["Language"] = ("표시 언어", "Language"),
        ["Login"] = ("Windows 로그인 시 자동 시작", "Start at sign-in"),
        ["LoginHint"] = ("이 계정으로 로그인하면 트레이에서 시작합니다.", "Launch in the system tray for this Windows account."),
        ["LoginRead"] = ("자동 시작 설정을 읽을 수 없습니다.", "Could not read the sign-in setting."),
        ["LoginBusy"] = ("같은 이름의 다른 시작 항목이 있습니다. 기존 항목은 유지됩니다.", "Another sign-in entry uses this name. It will be left unchanged."),
        ["LoginLong"] = ("실행 파일 경로가 너무 깁니다. 더 짧은 경로로 옮겨 주세요.", "Move the app to a shorter path to enable start at sign-in."),
        ["LoginMoved"] = ("저장하면 자동 시작 경로를 현재 실행 파일로 갱신합니다.", "Saving will update the sign-in path to this copy of Soritgil."),
        ["LoginWrite"] = ("자동 시작 설정을 변경하지 못했습니다. Windows 권한을 확인해 주세요.", "Could not update the sign-in setting. Check Windows permissions."),
        ["LoginChanged"] = ("자동 시작 설정이 외부에서 바뀌었습니다. 설정 창을 다시 열어 주세요.", "The sign-in setting changed. Reopen settings and try again."),
        ["Rollback"] = ("자동 시작 설정을 복원할 수 없습니다. Windows의 시작 앱을 확인하세요.", "Could not restore the sign-in setting. Check Windows Startup apps."),
        ["Alias"] = ("별명", "Alias"),
        ["AliasTitle"] = ("장치 별명", "Device alias"),
        ["AliasFor"] = ("{0} 별명 변경", "Edit alias for {0}"),
        ["AliasInfo"] = ("소릿길에서만 표시됩니다. 비워 두면 원래 이름을 사용합니다.", "Only shown in Soritgil. Leave blank to use the original name."),
        ["AliasReset"] = ("원래 이름 사용", "Use original name"),
        ["AliasError"] = ("별명은 줄 바꿈 없이 32자 이내로 입력하세요.", "Use up to 32 characters on one line."),
        ["AliasSaved"] = ("별명은 저장 후 적용됩니다.", "Save to apply the new name."),
        ["First"] = ("장치를 확인한 뒤 저장하면 단축키가 켜집니다.", "Review your devices and save to enable shortcuts."),
        ["Ready"] = ("장치 이름을 누르면 바로 전환됩니다.", "Click a device name to switch now."),
        ["RefreshError"] = ("장치 정보를 새로 고칠 수 없습니다.", "Could not refresh audio devices."),
        ["ListSaved"] = ("변경된 목록은 저장 후 적용됩니다.", "Save to apply your device list."),
        ["KeySaved"] = ("새 단축키는 저장 후 적용됩니다.", "Save to enable the new shortcuts."),
        ["Offline"] = ("연결 끊김", "Disconnected"),
        ["Headset"] = ("헤드폰 / 헤드셋", "Headphones / headset"),
        ["Virtual"] = ("가상 출력", "Virtual output"),
        ["Speakers"] = ("스피커", "Speakers"),
        ["Monitor"] = ("모니터", "Monitor"),
        ["Playback"] = ("재생 장치", "Playback device"),
        ["InUse"] = ("사용 중", "Active"),
        ["Empty"] = ("장치 선택에서 사용할 출력을 골라 주세요.", "Select your outputs under Choose devices."),
        ["Order"] = ("등록한 순서대로 순환", "Cycle in the selected order"),
        ["EditKey"] = ("단축키 변경", "Edit shortcut"),
        ["KeyFor"] = ("{0} 단축키 변경 {1}", "Edit shortcut for {0}, {1}"),
        ["NextAction"] = ("다음 장치로 전환", "Next output"),
        ["ConnectedNext"] = ("연결된 다음 장치", "Next connected device"),
        ["SwitchNow"] = ("지금 전환", "Switch now"),
        ["SwitchTo"] = ("{0} 전환", "Switch to {0}"),
        ["DeviceHeading"] = ("자주 쓰는 출력 장치를 선택하세요.", "Choose your favorite outputs"),
        ["Count"] = ("{0} / 9개 선택  ·  체크한 순서로 순환합니다.", "{0} of 9 selected  ·  Cycles in the order you select."),
        ["AllShortcuts"] = ("장치와 순환 단축키 (프로필 제외)", "Device and cycle shortcuts (excludes profiles)"),
        ["ChangeMods"] = ("프로필 단축키는 프로필 편집 창에서 따로 바꿀 수 있습니다.", "Change profile shortcuts separately in the profile editor."),
        ["KeysHint"] = ("원하는 조합을 키보드로 누르거나 아래에서 선택하세요.", "Press the shortcut or select a combination below."),
        ["LastKey"] = ("마지막 키", "Shortcut key"),
        ["ExistingKeys"] = ("기존 키", "existing keys"),
        ["WindowsKey"] = ("Win 조합은 Windows에서 예약했을 수 있습니다.", "Windows may reserve some Win key combinations."),
        ["ChangedCount"] = ("개별 설정을 포함해 {0}개 단축키에 적용합니다.", "This replaces the modifiers on all {0} shortcuts."),
        ["KeyCheck"] = ("저장 시 Windows에 등록할 수 있는지 확인합니다.", "Shortcut availability is checked when you save."),
        ["NoNumber"] = ("빈 숫자가 없습니다. 순환 단축키를 먼저 변경하세요.", "No free number keys. Change the cycle shortcut first."),
        ["BadSettings"] = ("설정 값이 올바르지 않습니다.", "Invalid settings."),
        ["Limit"] = ("출력 장치를 1~9개 선택하세요.", "Choose 1 to 9 outputs."),
        ["KeyRequired"] = ("조합키와 마지막 키를 선택하세요.", "Choose at least one modifier and a key."),
        ["Duplicate"] = ("{0} 단축키가 겹칩니다. 다른 키를 선택하세요.", "{0} is already assigned. Choose another shortcut."),
        ["BadDevices"] = ("장치 목록을 확인하세요.", "Check the list of devices."),
        ["RegisterError"] = ("{0} 단축키를 등록할 수 없습니다. 다른 조합을 선택하세요. (Windows {1})", "Could not register {0}. Try another shortcut. (Windows {1})"),
        ["NotConnected"] = ("선택한 장치가 연결되어 있지 않습니다.", "The selected device is disconnected."),
        ["LostDevice"] = ("전환 도중 장치 연결이 끊겼습니다.", "The device disconnected during the switch."),
        ["VerifyFailed"] = ("Windows에서 출력 변경을 확인하지 못했습니다.", "Windows did not confirm the new output."),
        ["FailedRestored"] = ("전환 실패 · 이전 출력을 유지합니다.", "Switch failed. The previous output is still active."),
        ["Failed"] = ("전환 실패 · Windows 소리 설정을 확인하세요.", "Switch failed. Check Windows sound settings."),
        ["RestoreFailed"] = ("기존 기본 출력 복원 실패", "Could not restore the previous output."),
        ["TrayError"] = ("Windows 트레이에 아이콘을 추가할 수 없습니다.", "Could not add the system tray icon."),
        ["NoDevice"] = ("사용 가능한 장치 없음", "No available devices"),
        ["Cycle"] = ("순환", "Cycle"),
        ["TrayClick"] = ("클릭 · 장치 선택", "Click to switch"),
        ["Settings"] = ("설정 열기", "Settings"),
        ["Exit"] = ("종료", "Exit"),
        ["LoadFailed"] = ("저장된 설정을 읽지 못했습니다. 다시 선택하세요.", "Could not read saved settings. Select your devices again."),
        ["Saved"] = ("저장됨 · 트레이 아이콘에서 열기", "Saved. Open from the system tray."),
        ["PreviewAlert"] = ("알림 미리 보기", "Notification preview"),
        ["NoOther"] = ("전환할 다른 장치가 없습니다.", "No other connected outputs."),
        ["Disconnected"] = ("장치 연결이 끊겼습니다.", "Device disconnected."),
        ["SaveFailed"] = ("설정을 저장하지 못했습니다. 폴더 권한과 여유 공간을 확인하세요.", "Could not save. Check folder permissions and available space."),
    };

    internal static bool UsesKorean(UiLanguage language, CultureInfo culture) =>
        language == UiLanguage.Korean || (language == UiLanguage.System && culture.TwoLetterISOLanguageName == "ko");

    private static bool korean = UsesKorean(UiLanguage.System, CultureInfo.CurrentUICulture);
    internal static string T(string key, params object[] values)
    {
        var label = Labels[key];
        var text = korean ? label.Ko : label.En;
        return values.Length == 0 ? text : string.Format(CultureInfo.CurrentCulture, text, values);
    }
    internal static void Translate(UiLanguage language)
    {
        korean = UsesKorean(language, CultureInfo.CurrentUICulture);
        if (Application.Current is not { } app) return;
        foreach (var key in Labels.Keys)
        {
            string resource = "Lang." + key;
            string value = T(key);
            if (!Equals(app.Resources[resource], value)) app.Resources[resource] = value;
        }
    }
}
