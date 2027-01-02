# FruitsAtelier

![FruitsAtelier](assets/branding/wordmark-en.svg)

[English](README.md) | [简体中文](README.zh-CN.md) | [日本語](README.ja.md) | **한국어**

Windows, macOS, Linux에서 사용할 수 있는 독립 osu!catch 비트맵 편집기입니다. 곡 선택부터 패턴 제작, 테스트 플레이까지 하나의 작업 공간에서 진행하세요.

[공식 웹사이트](https://fruitsatelier.himiko.moe/) · [다운로드](https://github.com/frankhjwx/FruitsAtelier/releases/latest) · [Discord](https://discord.gg/Dwe7bshYHY)

**현재 버전: 1.7.1**

![FruitsAtelier의 편집 캔버스, 오브젝트 타임라인, Catch 미리 보기](assets/screenshots/twin-bloom.png)

*Gardens — Twin Bloom · Yumeno Himiko [Double Radiance].*

## 다음 Catch 비트맵을 만들어 보세요

- **라이브러리에서 시작하세요.** osu!stable의 Songs를 탐색하고 검색하거나 폴더와 `.osz`를 가져올 수 있습니다. 저장한 프로젝트를 이어서 편집하고, 탭으로 여러 난이도를 전환하며 별점을 확인할 수 있습니다. 별점 계산 중에도 난이도 이름이 표시되며, 완료 후 높은 별점 순으로 정렬됩니다. 라이브러리에서 [온라인 비트맵 업데이트를 확인](docs/WORKSPACE.md#online-difficulty-updates)하고 교체할 `.osu` 파일을 선택한 뒤 확정할 수 있습니다. **설정 → 일반**에서 온라인 확인을 끌 수 있습니다.
- **패턴을 직접 편집하세요.** 가로축은 Catch 위치, 세로축은 시간을 나타내는 캔버스에 과일과 바나나 샤워를 배치하세요. 화면 이동과 확대·축소, 선택한 오브젝트의 이동·복제·좌우 반전·삭제, 실행 취소와 다시 실행을 지원합니다. **Ctrl+Shift+R**을 눌러 회전 결과를 미리 확인하세요. Catch 캔버스에서는 개별 과일의 시점과 각 슬라이더의 시작 및 종료 시점이 유지됩니다.
- **타이밍과 히트사운드를 조정하세요.** 빨간선과 초록선 편집, 탭으로 템포 설정, 오브젝트 재스냅, 메트로놈을 지원합니다. 새 콤보와 각 슬라이더 끝점의 사운드도 설정할 수 있습니다. Hitsound Copier(Beta)로 적용 전에 결과를 확인하고 다른 난이도에서 사운드를 복사할 수 있습니다.
- **음악을 듣고, 확인하고, 플레이하세요.** MP3·OGG·WAV와 히트사운드를 10%·25%·50%·75%·100%·150% 속도로 재생합니다. 미리 보기와 테스트 플레이에서 난이도·가시성·속도 Mod를 공유하며, 현재 위치부터 테스트 플레이를 시작할 수 있습니다. 이동 키 설정, 대시, 콤보 표시, 자동 플레이도 사용할 수 있습니다. 오디오 설정에서 Varispeed를 켜면 재생 속도에 따라 음악의 음높이가 바뀝니다.
- **동영상을 녹화하세요.** [보기 → 녹화 패널](docs/RECORDING.md)에서 자동 플레이나 스토리보드의 구간을 지정하고 H.264 MP4로 내보낼 수 있습니다. 음악, 히트사운드, 스토리보드 샘플을 각각 켜거나 끌 수 있습니다.
- **익숙한 스킨과 언어를 사용하세요.** osu!stable 스킨을 불러오거나 `.osk`를 가져올 수 있습니다. UI는 영어, 중국어 간체, 중국어 번체, 일본어, 한국어, 러시아어, 스페인어, 프랑스어, 독일어, 폴란드어, 네덜란드어, 필리핀어, 인도네시아어, 태국어를 지원합니다.
- **편집기 색상을 바꿔 보세요.** **설정 → 외관**에서 프리셋을 선택하거나 사용자 지정 테마를 만드세요. 적용하기 전에 라이브러리, 매핑 캔버스, 테스트 플레이에서 색상을 미리 볼 수 있습니다.
- **프로젝트를 저장하고 내보내세요.** 편집 가능한 데이터를 저장하고 `.osu` 난이도나 `.osz` 비트맵 세트를 내보낼 수 있습니다. 연결된 난이도를 osu!stable과 동기화하고 외부 변경 충돌을 검토하세요. 버전 기록에서 저장된 난이도 스냅샷을 복원할 수도 있습니다.
- **미디어와 색상 관리.** Media 패널에서 배경·동영상을 지정하고 동영상 오프셋을 조정하며 난이도 간 미디어를 동기화할 수 있습니다. 기본적으로 맵 폴더를 탐색하고 필요하면 하위 폴더도 포함합니다. 배경에서 3~8개의 콤보 색상을 생성해 미리 확인한 뒤 적용하세요. 이미지에서 색상을 골라 미세 조정하고, 누르고 있는 동안 돋보기로 확인할 수 있습니다. 변경을 유지하기 전에 밝기 경고를 확인하세요.
- **Hitsounding 작업 공간.** 사운드 트랙을 편집하고 선택한 빨간선·초록선을 다른 난이도로 복사할 수 있습니다. 호환되는 초록선 사이에 비트 간격으로 음량 변화를 생성할 수 있습니다. Kiai는 빨간선과 빨간선·초록선 혼합 선택을 지원합니다. 잠긴 트랙에서 범위 선택을 시작할 수 있으며 잠기지 않은 트랙의 사운드만 선택됩니다. 선택한 Notes, 추가음, SB 사운드를 반투명 미리 보기와 가장자리 자동 스크롤로 이동할 수 있습니다. 배치 시 기존 추가음 뱅크와 Auto 상속을 유지합니다. 노트를 선택한 상태에서 Ctrl+좌우 방향키로 인접한 노트를 선택하고, W/E/R로 슬라이더의 개별 끝점에 추가음을 편집할 수 있습니다. Hitsounding 보기 설정은 난이도별로 저장됩니다.
- **난이도와 구간 비교.** Mapping Canvas의 [Catch (Multiview)](docs/EDITOR_UI.md#catch-multiview)에서 한 맵셋의 난이도 2~4개, 서로 다른 두 맵 또는 같은 난이도의 두 구간을 나란히 볼 수 있습니다. ‘타임라인 동기화’를 끄면 난이도별로 따로 스크롤할 수 있습니다. 레인에서 클릭하거나 스크롤하면 재생음과 위아래 타임라인이 해당 레인으로 전환됩니다. 선택한 오브젝트를 다른 레인으로 드래그해 복사할 수 있습니다. 종료할 때 변경 사항을 난이도별로 또는 한꺼번에 저장하거나 폐기할 수 있습니다.
- **조작 사용자 지정.** Mapping Canvas 선택기로 Catch와 osu!Legacy를 전환하세요. 설정의 키 바인딩에서 Default/Lazer 프로필별 단축키를 변경하면 도구 설명에도 반영됩니다.

## Catch를 위한 도구

- **자동 NC.** New Combo에 마우스를 올리고 **NC 설정…**을 열어 마디 또는 박자 단위로 콤보를 나누세요. 오브젝트를 선택하고 Q를 누르면 직접 조정할 수 있습니다.
- **Aspire 매핑.** **설정 → 실험적 기능**에서 **Aspire 매핑 모드**를 켜고 Catch 캔버스에서 **Aspire**를 클릭하세요. 과일을 피할 통로를 그리거나 손으로 그린 윤곽과 이미지 마스크를 과일로 채우고 슬라이더별 BPM 배율을 설정할 수 있습니다.
- **FSlider.** 제어점이나 베지어 핸들, 자유 그리기 모드로 시간에 따른 가로 이동을 그리세요. 반복을 추가하거나 선택한 여러 Legacy Slider를 각각 별도의 FSlider로 변환할 수 있습니다. 변환은 한 번에 실행 취소할 수 있습니다. 일반 osu! 슬라이더로 내보내며, 편집 가능한 곡선은 프로젝트에 보관합니다.
- **Collab Mapping.** 구간별 난이도 배정을 CSV 파일로 공유하세요. 대상 난이도에서 목록을 불러와 시간 범위를 확인한 뒤 **Sync references**를 선택하면 같은 프로젝트의 다른 난이도에서 오브젝트를 복사합니다.
- **흐름 스냅.** DS 설정에서 켜면 다음 한 박자의 움직임이 점선으로 표시됩니다. 안내선을 따라 과일을 배치하거나 새 FSlider의 곡선을 그릴 수 있습니다. Alt를 누르고 있는 동안 흐름 스냅이 일시 중지됩니다.
- **드롭렛 직접 편집.** 슬라이더 안의 과일이나 드롭렛을 개별 선택해 가로로 드래그하거나 X 좌표를 입력할 수 있습니다. 격자와 거리 스냅으로 간격을 조정하세요.
- **무작위화와 무작위화 보정.** NM 또는 HR에 맞춰 TinyDroplet의 무작위 위치 변화를 보정하거나, 무작위화 강도와 시드를 설정할 수 있습니다. HR 보정을 사용할 때는 두 미리 보기 모드에서 결과를 확인할 수 있습니다.
- **DPB와 거리 스냅.** Distance Per Beat(비트당 거리)를 가로 간격의 기준으로 설정하고, 최대 8개의 거리 프리셋을 동시에 사용할 수 있습니다. 비트 스냅은 시간을, 격자 스냅은 가로 위치를 맞춥니다.
- **이동 표시와 분석.** 앞뒤 오브젝트 간격과 Stand·Walk·Dash·Hyperdash 연결을 캔버스에서 확인하세요. 곡 전체의 Movement strain 그래프로 이동 부담이 큰 구간을 찾아 바로 이동할 수 있습니다. AiMod는 Catch 오브젝트 스냅, 타이밍, 리소스 및 맵셋 메타데이터를 검사합니다. AiMod 패널이 열려 있으면 편집 후 결과가 자동으로 갱신됩니다.
- **편집 가능한 스트림과 스택.** 곡선을 따라 지정한 비트 분할로 과일 스트림을 만들거나, 폭 변화를 설정해 좌우로 번갈아 배치되는 스택을 만들 수 있습니다. 부모 곡선과 개별 과일을 편집하거나 독립된 과일로 분리할 수도 있습니다. 둘 다 hit circle로 내보냅니다.
- **[패턴 검색기](docs/EDITOR_UI.md#pattern-searcher).** **레이아웃 → 패턴 검색기**에서 이동 부하가 높은 구간을 찾거나 DS와 속도 중 하나로 연속된 노트를 필터링하세요. 선택한 구간과 비슷한 패턴은 좌우 반전된 경우도 찾을 수 있습니다. 결과를 두 번 클릭하면 해당 위치로 이동하고 일치하는 오브젝트가 선택됩니다.
- **Pattern Gallery.** 독립된 패턴 스냅샷을 저장하고 스킨 미리 보기에서 다른 비트맵으로 BPM에 맞춰 드래그하세요. `.fpt` 파일로 공유하고, 원래 비트맵의 저장하지 않은 변경 사항을 유지하면서 [메인 캔버스에서 패턴을 편집](docs/PATTERN_GALLERY.md)할 수 있습니다.

Catch `.osu`는 v7–v14 및 stable과 호환되는 lazer v128을 읽을 수 있습니다. v7 비트맵은 기존 슬라이더 틱 규칙을 보존하도록 v7로 내보내며, 나머지는 v14로 내보냅니다. 동영상과 스토리보드는 작도 캔버스, Catch 미리보기 및 테스트 플레이에서 음악과 동기화되며, 스토리보드 샘플 음향과 게임플레이 트리거도 지원합니다. 미리보기의 히트사운드 트리거는 실제 소리 재생으로 활성화되며, 탐색만으로는 발동하지 않습니다.

## 시작하기

### Windows

1. [Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest)에서 Windows x64 ZIP을 다운로드하세요.
2. ZIP 전체를 압축 해제한 뒤 `FruitsAtelier.exe`를 실행하세요. 압축 해제한 파일은 함께 보관해야 합니다. .NET이 포함되어 있으며, Windows 10/11과 DirectX 11이 필요합니다.
3. 첫 실행 안내에 따라 폴더, 언어, 스킨, 오디오, 테스트 플레이를 설정하세요. 이 옵션들은 **라이브러리 > 설정**에서도 변경할 수 있습니다.
4. 비트맵을 가져오거나 새 프로젝트를 만든 뒤, 난이도를 열어 편집을 시작하세요.

업데이트 기능을 지원하는 설치본에서는 **설정 > 앱 업데이트 > 업데이트 확인**으로 다운로드한 뒤 저장하고 재시작할 수 있습니다. 프로젝트와 사용자 스킨은 앱의 `current/` 폴더 밖에 보관하세요.

### macOS

소스 빌드에는 .NET SDK **10.0.400**와 Xcode Command Line Tools가 필요합니다. 저장소의 루트에서 실행하세요.

```bash
bash scripts/Install-Mac-SDK.sh
./Run-Editor-Mac.command
```

패키징하기 전에 [녹화 인코더 빌드 도구(영어)](docs/RECORDING.md#building-the-encoder)를 설치하세요. `bash scripts/Publish-Mac.sh`로 독립 실행 앱을 만들 수 있습니다. 자세한 내용은 [macOS 가이드(영어)](docs/MACOS.md)를 참고하세요.

### Linux

[Releases](https://github.com/frankhjwx/FruitsAtelier/releases/latest)에서 Linux x64용 tar.gz 파일과 체크섬을 다운로드하세요. X11 또는 XWayland 데스크톱에서 체크섬을 확인한 뒤 압축을 풀고 `./FruitsAtelier/FruitsAtelier.Linux`를 실행하세요. 다운로드, 패키지 설치 및 소스 빌드 방법은 [Linux 가이드(영어)](docs/LINUX.md)를 참고하세요.

## 사용 안내와 커뮤니티

[사용자 설명서(영어)](docs/USER_MANUAL.md)는 설정, 편집, 저장, 테스트 플레이를 설명합니다. [키보드 및 마우스 조작 안내(영어)](docs/KEY_BINDINGS.md)에서 전체 단축키를 확인할 수 있습니다.

일반 편집 화면에서 **Ctrl+S**를 누르면 내보낼 때 연결한 `.osu` 파일도 업데이트됩니다. **Catch (Multiview)**에서는 기본 뷰의 난이도만 작업 공간에 저장됩니다. **Ctrl+Alt+E**로 내보내기 옵션을 열 수 있습니다.

작업 공간의 `.catchdiff` 파일에 편집 데이터를 보관하며, 이전 형식인 `.catchproj`도 열 수 있습니다. 전체 프로젝트 폴더와 참조 리소스를 함께 보관하세요. 버전 기록에서 스냅샷을 비교하고 난이도를 복원할 수 있으며, 보관 정책은 일반적으로 30일과 프로젝트당 100라운드로 제한됩니다. 자세한 내용은 [동기화와 복구(영어)](docs/SYNCHRONIZATION.md)를 참고하세요.

[Discord](https://discord.gg/Dwe7bshYHY)에 참여해 편집기를 테스트하고 의견을 나눠 주세요. 버그는 [GitHub Issues](https://github.com/frankhjwx/FruitsAtelier/issues)에 보고하거나 [osu!에서 저에게 연락해 주세요](https://osu.ppy.sh/users/1806962).

## 개발

C# 12와 .NET 10을 사용합니다. Windows 소스 빌드는 `global.json`에 지정된 SDK **10.0.400**을 사용하며, [Run-Editor.cmd](Run-Editor.cmd)로 빌드하고 실행할 수 있습니다. macOS 스크립트는 `macOS/`에 지정된 SDK를 사용합니다.

- [빌드와 테스트](docs/TESTING.md) · [패키징과 릴리스](docs/RELEASING.md)
- [편집 조작](docs/EDITOR_UI.md) · [작업 공간과 파일](docs/WORKSPACE.md)
- [프로젝트 아카이브](docs/PROJECT_ARCHIVES.md) · [동기화와 복구](docs/SYNCHRONIZATION.md)
- [Pattern Gallery](docs/PATTERN_GALLERY.md) · [히트사운드](docs/HITSOUNDS.md)
- [AiMod](docs/AIMOD.md) · [Mapset Verifier](docs/MAPSET_VERIFIER.md)
- [편집 성능](docs/EDITING_PERFORMANCE.md)
- [아키텍처](docs/ARCHITECTURE.md) · [프로젝트 모델](docs/PROJECT_MODEL.md) · [파일 형식](docs/STABLE_FORMAT.md)
- [현지화](docs/LOCALIZATION.md) · [서드 파티 라이선스](THIRD_PARTY_NOTICES.md)

기술 문서와 사용자 설명서는 영어로 관리합니다.

## 크레딧

- [ppy/osu](https://github.com/ppy/osu) — osu!catch 알고리즘 및 변환, 게임플레이, 난이도 계산, 호환성 동작의 참고 자료.
- [Naxesss/MapsetVerifier](https://github.com/Naxesss/MapsetVerifier) — Mapset Verifier 패널에서 사용하는 외부 비트맵 검증 엔진.
- [Exsper/osucatch-editor-realtimeviewer](https://github.com/Exsper/osucatch-editor-realtimeviewer) — 매핑 중 실시간 Catch 게임플레이 미리 보기의 영감.
- [Phob144/DropletDerandomizer](https://github.com/Phob144/DropletDerandomizer) — 드롭렛 무작위화 보정과 Catch 슬라이더 패턴 제작의 영감.

## 라이선스

FruitsAtelier의 자체 소스 코드는 [MIT 라이선스](LICENSE)로 공개합니다. 서드 파티 코드와 리소스는 각자의 라이선스를 유지합니다. 출처 표기와 보관된 라이선스 문서는 [서드 파티 고지](THIRD_PARTY_NOTICES.md)를 참고하세요. 포함된 CC BY-NC 4.0 osu! 리소스의 비상업적 사용 제한은 유지되며, SoundTouch.Net은 LGPL-2.1-or-later를 따릅니다.
