# NVorbis (고친 판)

OGG Vorbis를 푸는 [NVorbis](https://github.com/NVorbis/NVorbis) 0.10.5(`519d4e2`)의 소스다. 원본은 5.1채널을 항상 깨뜨리고, 다른 3채널 이상의 곡도 소리가 없는 채널이 있으면 깨뜨린다. 최신 소스(1.0.0-rc.3)에도 고쳐져 있지 않아, 가져와서 고쳐 쓴다. 라이선스는 MIT이다([LICENSE.txt](LICENSE.txt)).

푸는 데 필요한 파일만 가져왔다. OGG 파일을 읽는 부분(`Ogg/`, `VorbisReader.cs` 등)은 CMP의 `OggFile`과 `VorbisStream`이 대신한다.

## 고친 곳

코드에 `CMP:`로 표시했다. 나머지는 원본 그대로다.

- `Residue0.cs`: 소리가 없는 채널은 패킷에 들어 있지 않으므로 건너뛴다. 원본은 그것까지 읽어 나머지 채널이 모두 어긋났다.
- `Mapping.cs`, `Residue2.cs`: 채널을 여러 묶음(submap)으로 나눈 곡은 묶음마다 거기에 든 채널만 푼다. 5.1이 저음 채널을 따로 묶는다.
- `Mapping.cs`: 소리가 없는 채널은 블록 전체를 지운다. 원본은 앞쪽 절반에 남은 값을 소리로 내보냈다.

모노와 스테레오의 결과는 원본과 같다.

## 원본에 알린 것

같은 수정을 2026-12-30에 [NVorbis/NVorbis#88](https://github.com/NVorbis/NVorbis/pull/88)로 보냈다. 병합되어 정식판이 나오면 이 폴더를 없애고 NuGet 패키지로 돌아갈 수 있는지 살핀다.
