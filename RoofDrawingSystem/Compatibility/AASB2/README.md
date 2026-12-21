# Roof Drawing System의 As Above, So Below 2 지원

RimWorld 1.6과 1.7에서 AASB2를 함께 사용할 때 현재 층 위의 지붕, 벽면, 장식을 표시합니다. 실제 좌표, 통행, 건설 가능 여부, 바닐라 지붕 판정은 그대로입니다.

## 설치

1. 기존 Roof Drawing System을 이 버전으로 업데이트하고 이전에 설치한 별도 호환 모드 `RoofDrawingSystem_AASB2`를 끕니다. 기존 지붕과 수동 높이 설정은 같은 저장 키를 사용합니다.
2. Harmony와 Roof Drawing System을 활성화합니다. 지붕 에셋은 Roofs on Roofs 또는 RPG Style Roofs 등에서 제공합니다.
3. 다층 표시를 사용하려면 As Above, So Below 2를 Roof Drawing System보다 앞에 둡니다. 게임 버전에 맞는 호환 DLL과 번역, 메뉴가 자동으로 로드됩니다. AASB2를 사용하지 않으면 기본 코어만 로드됩니다.
4. 실험 중인 기능이므로 첫 테스트에는 저장 파일 사본을 권장합니다. 로그에 `[RDS+AASB2] Storey display enabled.`가 나오면 호환 기능이 켜진 상태입니다.

이전 독립판(`bammalting.roofdrawingsystem.aasb2`)을 켜 둔 경우에는 중복 실행을 피하기 위해 내장 호환 기능을 건너뜁니다.

## 사용법

- 화면 아래의 **지붕 모양 보이기**를 켜고 지붕 편집 탭을 닫습니다. 지상층과 그 위에서 현재 층 이상의 지붕, 외벽, 창문, 장식을 볼 수 있습니다. 겹치는 칸은 가장 높은 층의 보이는 타일과 그 타일의 장식을 사용합니다.
- 건축 메뉴의 **지붕 → 층 높이**를 선택하고, 위층을 올려 보이게 할 **아래층**의 설치된 지붕이나 벽면을 누릅니다. 현재 층에서 연결된 지붕에 적용됩니다. 메뉴에서 자동 또는 0~12칸을 고릅니다. 지붕 편집 중에는 현재 층의 실제 위치를 사용하므로 탭을 닫고 결과를 확인합니다.
- 자동 높이는 남북으로 연속된 벽면(`WallSide`) 중 가장 긴 줄의 길이입니다. 너비나 덧붙인 장식은 더하지 않습니다. 벽면이 없으면 0칸입니다. 지붕 장식이 전혀 없는 층은 수동 설정을 저장할 수 없습니다.
- 예를 들어 1층을 2칸, 2층을 1칸으로 두면 1층에서 본 2층은 2칸, 3층은 3칸 위로 보입니다. 2층으로 이동하면 3층은 1칸 위로 보입니다.
- 폰 선택, 물건 선택, 마우스 위치에 따른 표시 설정은 Roof Drawing System의 설정을 따릅니다. 해당 건물의 내부를 볼 때 현재 층과 위층을 함께 숨깁니다. 일반 건설 미리보기에도 적용됩니다.
- 게임에 실제로 존재하는 타일에만 건설과 해체를 할 수 있습니다. 위층을 편집하려면 AASB2로 그 층에 이동합니다.

## 경계와 저장

- 동서남북으로 연결된 실제 지붕을 같은 층의 한 구역으로 읽습니다. 층 사이에는 같은 평면 좌표의 지붕이 겹치면 한 건물로 묶습니다. 지붕이 맞붙은 건물은 함께 숨겨질 수 있습니다. 위층 지붕 하나가 아래층 두 동에 걸치면 두 동 중 큰 높이를 사용합니다.
- 수동 높이만 해당 층의 기존 장식에 저장합니다. 해당 장식을 전부 없애면 값도 사라집니다. 자동으로 되돌리면 별도 높이를 저장하지 않습니다. 호환 기능을 끄고 다시 저장하면 수동 설정은 사라질 수 있습니다.
- 지하, 일반 지도, 지붕 편집과 중력선 캡처 중에는 원래 표시 방식을 사용합니다. 안개에 가린 원본과 표시 지점, 층 경계를 벗어나는 타일은 투영하지 않습니다.
- 패치가 필요한 함수를 찾지 못하면 로그에 `[RDS+AASB2] Using the original roof display.` 경고를 남기고 원래 표시로 돌아갑니다.

## 확인 범위

두 버전으로 빌드하고 제공된 AASB2 DLL을 각각 참조해 사용하는 일곱 함수의 형식을 확인했습니다. 배치 규칙과 모의 지도에서의 Harmony 동작을 검사했습니다. 실제 RimWorld에서 조명, 카메라 전환, 대형 맵 성능과 세이브 재로드는 추가 확인이 필요합니다.

## 코드 위치

- `Sources/RoofsOnRoofs_AASB2.cs`에 호환 기능을 모았습니다. `Extension_UpperRoof`에서 지붕의 수동 높이와 층간 위치 차이를 구합니다.
- `UpperRoofVisibility`는 기존 `MapComponent_RoofVisibility`에서 지붕 목록과 선택 영역을 읽습니다. `ConnectRoofs()`가 연결된 지붕을 묶고 `SetUpperRoofs()`가 각 층을 표시할 위치를 정합니다.
- `Designator_StoreyHeight.OnClickTarget()`이 선택한 층의 높이를 바꿉니다. `BamRDS_AASB2_storeyRise` 저장 키와 기존 메뉴의 클래스 이름을 유지합니다.
- `Patch_SectionLayer_RoofSurface_Regenerate_AASB2`가 원래 칸의 이웃을 기준으로 지붕을 그린 뒤, 새로 그린 부분에만 층별 위치 차이를 적용합니다.

## 소스 빌드

.NET 10 SDK로 `RoofDrawingSystem/Compatibility/AASB2`에서 실행합니다.

```sh
dotnet restore Sources --locked-mode
dotnet build Sources -c Release --no-restore
dotnet run --project Tests -c Release
```

1.6용 net472와 1.7용 net10.0을 함께 빌드합니다. 각 버전의 코어 DLL을 참조하고 이 폴더 아래의 버전별 `Assemblies`에 호환 DLL만 복사합니다. AASB2의 함수는 게임에서 불러올 때 연결하며 AASB2 배포 파일은 포함하지 않습니다.

테스트는 별도 프로젝트에서 모의 지도와 Harmony를 사용합니다. 기본 테스트 버전은 Harmony 2.4.2입니다. Harmony 3으로 확인하려면 다음 명령을 사용합니다.

```sh
dotnet run --project Tests -c Release -p:HarmonyVersion=3.0.0-rc.7
```
