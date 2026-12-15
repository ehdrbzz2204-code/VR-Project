# VR 영화관 — 시야·좌석·UI 통합 (위치 추적 / 회전 고정 / 거리 1.2m)

대상: VR-Project-main(2).zip / Unity 6000.3.22f1 / CinemaScene / Meta Quest.

## 설치
1. Unity 종료. 기존 프로젝트 및 별도로 추가한 CinemaKorean.ttf/.meta, 직접 편집한 프리팹 백업.
2. 압축 내부 Assets를 기존 프로젝트 루트에 병합해 덮어쓰기.
3. 기존 영화관 에셋 및 URP 변환한 머티리얼 유지. CinemaScene 열기, 컴파일 후 Play.
4. 별도 씬 생성, 설치 메뉴, Inspector 연결 불필요.

## 변경 내용
- 기본값 Follow Rig=true, Follow Head=false, Follow Tracked Position=true. 좌석 이동과 XR Origin 이동뿐 아니라 시뮬레이터/헤드셋의 추적 위치 변경도 매 프레임 따라갑니다. 머리의 회전은 따라가지 않습니다.
- 메뉴 열기 및 좌석 이동 때 스크린 방향을 기준으로 수평 방향을 저장합니다. 이후 머리 위치만 갱신하며 방향은 XR Origin 기준으로 유지합니다. Follow Tracked Position을 해제하면 기존 XR Origin 고정 기준점 방식으로 돌아갑니다.
- 기본 거리 1.2m, Scale 0.00105, Vertical Offset -0.05m. XR Origin의 스케일 1 기준. 거리와 높이는 월드 좌표 기준으로 적용됩니다.
- Keep Menu Open After Move=true: 이동 후 메뉴 유지. B/M/닫기로 숨기고 다시 열 수 있습니다.
- Follow Head=true이면 기존 헤드 고정 방식(우선 적용). 두 Follow 옵션을 모두 해제하면 공간 고정 방식.
- 위치, 거리, 크기, 추적 옵션은 Play 중 Inspector에서 즉시 반영됩니다.
- 이전 한글 UI, 좌석 색상, 열별 확대, 눈높이 슬라이더, 슬라이더 겹침 수정, 단축키, VR 템플릿 리소스 및 GUID 유지.

## Inspector 조절
영구: Play 종료 후 Assets/CinemaSeatFeature/Resources/CinemaMenu.prefab 더블클릭 → 최상위 CinemaMenu → Cinema Menu Style.
실시간: Play 중 Hierarchy의 XR Origin (XR Rig) / CinemaCanvas (Runtime) / SeatPanel (Prefab) 선택 → Cinema Menu Style. Play 중 바꾼 값은 종료 시 사라지므로 원본 프리팹에 다시 입력.
- Menu Distance: 1
- Menu Scale: 0.00105 (가장자리가 잘리면 0.00085~0.00095 등으로 감소)
- Vertical Offset: -0.05
- Follow Head: 해제
- Follow Rig: 체크
- Follow Tracked Position: 체크 (추적 위치만 따라가기)
- Keep Menu Open After Move: 체크

## 입력
PC: B/M 메뉴, Enter 또는 숫자패드 Enter 이동, 마우스 선택.
Quest: 오른쪽 B 메뉴, A 이동, Trigger 선택. 실제 Quest와 시뮬레이터 입력은 별도 확인.

## 디자인 및 팀원 작업
CinemaMenu.prefab과 CinemaSeatButton.prefab에서 디자인 편집 가능. 기존 이름 및 컴포넌트 유지. VRTemplateAssets의 기존 스프라이트를 재사용합니다. 기존 씬, 좌석 관리, 상영 영상, 공간 음향, URP/OpenXR 설정과 외부 에셋은 변경하지 않습니다.
Quest에서 한글 글꼴이 필요하면 사용 가능한 라이선스의 한글 TTF를 Resources/CinemaKorean.ttf에 추가. 폰트는 동봉하지 않습니다.

## GitHub
Assets/CinemaSeatFeature 폴더와 Assets/CinemaSeatFeature.meta, README_CinemaSeat.md만 담당 브랜치에 추가. 팀원의 기존 README 및 씬은 교체하지 않습니다.

## 검증
기존 RigFollow 패키지의 CinemaUI.cs, CinemaMenuStyle.cs, CinemaMenu.prefab 및 README 수정. GUID/메타 유지 및 ZIP 검사. Unity 컴파일과 실제 Quest/시뮬레이터 실행은 미검증.
