namespace Soritgil;

internal static partial class Lang
{
    internal static void AddProfileEditorLabels()
    {
        Labels["EditorKeep"] = ("변경 안 함", "Keep current");
        Labels["CaptureInputs"] = ("현재 마이크도 포함", "Include current microphones");
        Labels["CaptureInputReadFailed"] = ("마이크 목록을 읽지 못했습니다. 현재 출력만 가져왔습니다.", "Could not read microphones. Only outputs were copied.");
        Labels["CaptureInputMissing"] = ("기본·미디어·통신 마이크를 모두 확인할 수 없어 현재 출력만 가져왔습니다.", "One or more microphone defaults are unavailable. Only outputs were copied.");
        Labels["CaptureInputSplit"] = ("기본 마이크와 미디어 입력이 달라 현재 출력만 가져왔습니다. 마이크는 직접 선택할 수 있습니다.", "Default and multimedia inputs differ. Only outputs were copied. You can choose microphones manually.");
        Labels["EditorGameChat"] = ("{0}의 Game을 기본 출력으로, Chat을 통신 출력으로 선택", "Use {0} Game for playback and Chat for communications");
    }
}
