namespace Soritgil;

internal static partial class Lang
{
    internal static void AddDeviceManagerLabels()
    {
        Labels["DeviceManager"] = ("장치 관리", "Manage devices");
        Labels["ManagerAliases"] = ("마이크 별명", "Microphone aliases");
        Labels["ManagerNoInputs"] = ("연결되거나 프로필에 저장된 마이크가 없습니다.", "No microphones are connected or saved in profiles.");
        Labels["ManagerMissing"] = ("연결이 끊긴 장치 교체", "Replace a disconnected device");
        Labels["ManagerNoMissing"] = ("교체할 장치가 없습니다.", "No disconnected devices to replace.");
        Labels["ManagerSource"] = ("저장된 장치", "Saved device");
        Labels["ManagerTarget"] = ("새 장치", "New device");
        Labels["ManagerOutput"] = ("출력", "Output");
        Labels["ManagerInput"] = ("마이크", "Microphone");
        Labels["ManagerChoose"] = ("교체할 새 장치를 선택하세요.", "Choose a replacement device.");
        Labels["ManagerNoTarget"] = ("같은 종류의 장치를 연결한 뒤 장치 관리를 다시 여세요.", "Connect a device of the same type and reopen Manage devices.");
        Labels["ManagerPreview"] = ("함께 변경되는 항목", "Affected settings");
        Labels["ManagerVolumeReset"] = ("새 장치의 음량은 바뀌지 않습니다. 필요하면 프로필에서 음량을 다시 지정하세요.", "The new device keeps its volume. You can set a new level in each profile.");
        Labels["ManagerChanged"] = ("장치 연결 상태가 바뀌었습니다. 장치 관리를 다시 여세요.", "Device connections changed. Reopen Manage devices.");
        Labels["ManagerFavoriteConflict"] = ("이미 목록에 있는 출력입니다. 단축키를 유지하려면 목록에 없는 장치를 선택하세요.", "This output is already a favorite. Choose an output outside the list to keep the shortcut.");
        Labels["ManagerNameConflict"] = ("두 장치의 별명이 다릅니다. 한쪽 별명을 먼저 지워 주세요.", "The devices have different aliases. Clear one alias first.");
        Labels["ManagerHint"] = ("설정을 저장하면 반영됩니다. 현재 출력과 마이크는 그대로 유지됩니다.", "Save your settings to keep these changes. Your current outputs and microphones will stay active.");
    }
}
