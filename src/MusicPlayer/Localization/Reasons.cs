namespace MusicPlayer.Localization;

/// <summary>
/// 오류의 까닭을 지금 언어로 적는다. Windows와 .NET의 오류 문구는 고른 언어를 따르지 않고 파일 경로까지 붙으므로 그대로 보여주지 않는다.
/// </summary>
public static class Reasons
{
    public static string Of(Exception e) => e is ReasonException ? e.Message : (uint)e.HResult switch
    {
        // 파일, 폴더, 드라이브가 없음. 장치가 준비되지 않음. 네트워크 경로나 공유 이름이 없음
        0x80070002 or 0x80070003 or 0x8007000F or 0x80070015 or 0x80070035 or 0x80070043 => Strings.FileMissing,
        0x80070020 or 0x80070021 => Strings.FileInUse,
        0x80070070 or 0x80070027 => Strings.DiskFull,
        0x80070026 => Strings.UnsupportedFile,          // 파일이 중간에 끝남
        0x80070005 => Strings.AccessDenied,
        0x80070490 => Strings.NoOutputDevice,           // 기본 출력 장치를 찾을 때만 나온다
        0x88890008 => Strings.UnsupportedByDevice,      // AUDCLNT_E_UNSUPPORTED_FORMAT
        0x8889000A => Strings.OutputDeviceInUse,        // AUDCLNT_E_DEVICE_IN_USE
        0x8889000E => Strings.ExclusiveNotAllowed,      // AUDCLNT_E_EXCLUSIVE_MODE_NOT_ALLOWED
        >= 0x88890000 and <= 0x8889FFFF => Strings.OutputDeviceFailed,      // AUDCLNT_E_*
        >= 0xC00D0000 and <= 0xC00DFFFF => Strings.UnsupportedFile,         // MF_E_*
        var code => Strings.UnknownError($"0x{code:X8}"),
    };
}

/// <summary>까닭을 직접 적은 오류. 읽을 때마다 지금 언어로 나온다.</summary>
public sealed class ReasonException(Func<string> reason, Exception? inner = null) : NotSupportedException(null, inner)
{
    public override string Message => reason();
}
