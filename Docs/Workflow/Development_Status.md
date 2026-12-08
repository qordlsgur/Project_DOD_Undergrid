# Project Development Status

프로젝트의 개발 진행 상황을 기록하는 기준 문서입니다.

## 1. 진행 상태 요약

| 시스템 | 하위 기능 | 상태 | 비고 |
|---|---|---|---|
| Player | WASD 이동 | 구현 완료 | 사용자 확인 완료 |
| Player | Shift 스프린트 | 구현 완료 | 사용자 확인 완료 |
| Player | Space 대시 (일반) | 구현 완료 | dashSpeed 상향 (10.0 → 15.0); 사용자 확인 완료 |
| Player | 스프린트 중 대시 연계 | 구현 완료 | 스프린트 중 Space 대시 및 복귀 처리; 사용자 확인 완료 |
| Player | 대시 안전장치 (OnDisable) | 구현 완료 | 비활성화 시 대시 잠김 방지; 사용자 확인 완료 |
| Entity (DOD) | EntityManager | 구현 완료 | Decisions.md 확정 명세 및 확장 로직 구현 완료 |
| Entity (DOD) | EntityId | 구현 완료 | readonly struct 및 생성자 제한 구현 완료 |
| Entity (DOD) | Entity EditMode Tests | 구현 완료 | 사용자 EditMode 테스트 15개 통과 확인 |
| World (DOD) | 월드 그리드 및 바닥·벽 데이터 1단계 | 구현 완료 | Unity 비의존 연속 배열, 좌표 변환, 벽 내구도·파괴, 변경 셀 이벤트 구현; Unity EditMode 테스트 16개 전부 통과 사용자 확인 |
| World (DOD) | Seed 기반 절차적 지형·동굴 및 BFS 연결 | 구현 완료 | 결정적 Value Noise 벽·동굴 생성, Player·테스트 적 안전 영역, Queue 기반 4방향 BFS와 주요 동굴 통로 연결 구현; EditMode 및 Tilemap/Collider PlayMode 테스트 추가; 게임 기능 사용자 확인 완료 |
| World (DOD) | 32×32 청크 지형 및 경계 연결 기반 | 구현 완료 | 절대 월드 셀·청크·청크 로컬 좌표 분리, 별도 유한 월드 경계 기반 입구 활성화, 음수 청크 좌표 변환, 결정적 청크 내부 BFS 통로 생성 및 재실행 멱등성 테스트 추가; 청크 모드는 전체 월드 BFS를 사용하지 않고 비교용 전체 월드 경로 유지; 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (DOD) | 청크 데이터 저장소 및 월드 절대 좌표 API 3-A | 구현 완료 | 청크별 WorldGrid 저장소, Unloaded/Queued/Generating/Ready/Failed 상태, 별도 표시 상태, 부분 청크 bounds 처리 및 미준비 조회 상태를 명시하는 API 추가; 신규 EditMode 테스트 작성; 게임 기능 사용자 확인 완료, 테스트 상태는 2절 참조 |
| World (DOD) | 청크 지형 생성 및 변경 데이터 복원 3-B | 구현 완료 | 절대 셀 좌표 기반 결정적 Noise·동굴·청크 BFS 생성 파이프라인 추가; 플레이어 벽 변경만 청크별 메모리 델타로 저장하고 재생성 시 Ready 전 복원; 경계·회귀 테스트 포함 관련 World 테스트 49개 standalone .NET 실행 통과, 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (DOD/Unity) | 광물 생성 및 자원 수집 4-A | 구현 완료 | Seed·절대 셀 좌표 기반 구리·철 광맥 생성, 청크 변경 델타에 보상 정보 보존, 파괴 시 자원 수량 지급 및 광맥별 색상 표시; Unity 테스트 사용자 확인 완료 |
| World (DOD/Unity) | 슬롯 기반 인벤토리 4-B | 구현 완료 | 퀵슬롯 10칸·보관함 40칸과 장비 슬롯 6칸을 유지. Main 씬 기존 Canvas·슬롯 인스턴스를 보존하고 전체 패널 1600×760, 장비 260×520, 제작 420×600, 공통 슬롯 72×72 및 간격 8로 조정; 퀵슬롯 10열, 보관함 8×5, 방어구 세로 3칸, 장신구 가로 3칸 배치. TMP 제목·장비 라벨·제작 정보를 확대하고 공통 슬롯 색 대비를 조정. Sprite 없는 제작 결과 Image는 초기 비활성화하고 기존 데이터 갱신 코드가 유효 아이콘만 표시. 아이템 정의의 계산된 MaxStack을 획득·이동·제작에 공통 적용하고 분류에 따라 장비는 1개로 제한. Canvas Scaler 1920×1080 / Scale With Screen Size / Match 0.5와 PlayerInventoryUI의 Dock 전환·Scene Layout 보존을 유지. Game View 기능 사용자 확인 완료 |
| World (DOD/Unity) | 아이템 분류 및 공통 중첩 규칙 | 구현 완료 | ItemCategory를 추가하고 Material 기본 999, Consumable 기본 99 및 개별 재정의를 단일 MaxStack 해석 경로에 적용; Weapon·Armor·Accessory는 항상 1개. 기존 아이템 에셋은 Material/Weapon으로 분류하고 재정의값을 기본 사용으로 전환했으며 GUID와 Item ID는 유지. 슬롯 획득·이동·제작 테스트 추가, 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (Unity) | 퀵슬롯 UI 및 실제 아이템 선택·사용 | 구현 완료 | PlayerInventory 앞 10개 슬롯을 그대로 표시하고 숫자키 1~9/0 및 휠로 실제 슬롯 선택; 기본 Stone Weapon·Basic Pickaxe 시작 지급, 무기/채굴 데이터 연결, 빈 슬롯 해제 및 블록 아이템 선택 구현. UI 테스트에서 구형 내장 Sprite 경로가 남긴 오류 로그와 공격 횟수 테스트 fixture 누적을 수정했으며, Unity PlayMode 13개 재실행은 미확인 |
| World (Unity) | 선택 퀵슬롯 아이템 및 사용 모션 표시 | 구현 완료 | PlayerInputHandler가 퀵슬롯 선택과 SlotChanged 때 Sprite만 기존 WeaponView로 전달하며, 별도 GameObject 없이 같은 SpriteRenderer를 사용. 비사용 시 숨기고, 공격은 고정 조준 방향 기준 준비·약 120도 회전·회복, 채굴은 뒤로 당김·전진 임팩트·회복 모션으로 표시. 채굴 피해는 WeaponView가 임팩트 포즈를 적용한 프레임 뒤에 예약 당시 셀·월드·도구 피해량으로 1회 처리하며, 퀵슬롯 변경은 진행 중 타격을 앞당기지 않음. 장비 변경으로 채굴 쿨다운을 초기화하지 않아 기존 간격을 유지. PlayerDeathHandler가 채굴 컨트롤러도 중단하고 예약 타격을 취소하도록 연결. Main 씬에서 Floor/Wall은 Default Layer Order -10/2, WeaponView SpriteRenderer는 Default Layer Order 3으로 설정해 무기·도구가 벽 타일보다 앞에 표시되도록 구성; 위치·크기·모션·정렬은 Inspector에서 조절. 공격 쿨다운은 Press와 홀드 반복에서 공통 검사하고 Release·퀵슬롯 변경·비활성화로 초기화되지 않도록 수정; 활성 검 모션 재요청은 현재 모션을 재시작하지 않음. 연타/홀드 주기, 쿨다운 우회 방지, 공격당 중복 피해, 채굴 Release 회귀 테스트 추가; 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (DOD/Unity) | 1차 조합 시스템 | 구현 완료 | 기본 제작 레시피 ScriptableObject, SlotInventory 원자적 재료 소비·결과 지급, 돌 10개→돌 무기 1개 레시피와 UI를 유지. 제작 결과·검색 아이콘에서 실제 아이템 Sprite를 사용하고 누락 시 숨김; 실제 Sprite는 흰색 Image 색상 곱으로 원본 색을 유지하고 Sprite가 없을 때만 임시 아이콘 색조를 사용. 제작 후 가방 슬롯 표시 회귀 검증 유지. 인벤토리 닫기 시 검색 필터 해제 및 클릭으로 검색 아이콘을 집고 다음 클릭으로 놓는 동작을 유지하며, 필요 재료 영역은 현재 TMP 텍스트만 표시. 검색 필터 제작 테스트 fixture에 검색 슬롯 연결을 보강하고 TMP 기본 폰트를 기존 NotoSansKR 에셋으로 지정; 제작 결과 아이콘 Tint 검증을 실제 Sprite 표시 규칙에 맞춤, Unity Test Runner 재실행은 미확인 |
| World (DOD/Unity) | 인벤토리 아이템 이동 4-B 확장 | 구현 완료 | 좌클릭 선택 후 별도 슬롯 클릭으로 이동·교환·중첩, 남은 수량 원위치 보존 및 닫기·바깥 클릭 취소; 퀵슬롯 원본 아이콘도 선택·빈 상태에서 GameObject 표시를 보관함 슬롯과 일치시킴; 데이터·UI 테스트 추가, Unity Test Runner 재확인은 미확인 |
| World (DOD/Unity) | 흙·돌 채굴 보상 인벤토리 확장 | 구현 완료 | WallType.Soil/Stone 파괴 시 Dirt/Stone 아이템(각 ItemId 1003/1004) 1개 지급, 기존 보상 예약 흐름 및 999 중첩 재사용; 임시 타일 Sprite를 색조 처리해 UI 아이콘 연결, 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (Unity) | 아이템 아이콘 Sprite 연결 및 표시 크기 | 구현 완료 | ItemIcons_Base_Spritesheet의 분할 Sprite를 기존 6개 InventoryItemData에 연결. 실제 Sprite는 원본 색과 비율을 유지하고 임시 Sprite에만 기존 색상 보정 적용. 공통 슬롯 Prefab 아이콘을 35×35에서 56×56(72×72 슬롯의 77.8%)으로 확대하고, 제작 행·재료 검색·선택 아이콘도 RectTransform에서 비율을 키움; 수량 텍스트가 아이콘 위에 표시되는 기존 계층 순서를 유지. 슬롯과 패널 배치는 유지, Unity 화면 기능 사용자 확인 완료 |
| World (Unity) | 청크별 Tilemap 표시·해제 및 Collider 연동 3-C | 구현 완료 | Ready 청크의 절대 월드 위치 표시, 청크 단위 제거·재표시, Store 표시 상태 및 절대 셀 변경 이벤트 연결; Collider 형상 갱신과 EditMode/PlayMode 테스트 추가. ChunkDamageStages 테스트 fixture의 월드 원점(기본 0,0)과 Grid 원점(-2,-2) 불일치를 수정해 조회 Tilemap 좌표를 정렬; Unity EditMode 재실행은 미확인 |
| World (Unity) | Tilemap 렌더링 및 벽 충돌 2단계 | 구현 완료 | Floor/Wall Tilemap, 초기 블록 동기화 및 CellChanged 변경 셀 갱신 구현; Ground/Soil/Stone 바닥 Tile 에셋에 512×512, PPU 512의 Tile_CaveFloor Sprite를 연결하고 이미지 색이 그대로 보이도록 Tile 색상을 흰색으로 설정. 월드 셀 1×1과 Sprite 크기가 일치해 별도 Tile 변환 없이 틈 없이 배치되며, 벽 파괴 후 Floor Tilemap의 기존 바닥 타일이 계속 표시됨. Main 씬의 벽 Sprite 세트에 MiningTiles_Base_Spritesheet 16개 Sprite를 Stone/Soil/Copper/Iron별 정상·균열 1~3 단계로 연결하고, 남은 내구도 75%·50%·25% 경계에 따라 해당 셀만 갱신. 기존 벽 Tile 및 Collider 설정 유지; Unity 화면 기능 사용자 확인 완료 |
| World (Unity) | 플레이어 벽 채굴 및 장비 능력치 3단계 | 구현 완료 | 좌클릭 공통 행동 라우팅, 커서 셀·장비 사거리 기반 벽 선택, MiningToolData 능력치와 WorldGrid 피해 연결; 돌벽 파괴·충돌 해제·이동 가능·바닥 유지까지 실제 플레이 사용자 확인 완료 |
| World (DOD/Unity) | 퀵슬롯 Dirt·Stone 블록 설치 | 구현 완료 | Material 아이템 정의에 Soil/Stone 설치 종류를 연결하고 선택한 퀵슬롯에서 정확히 1개를 예약·차감. 바닥·벽 점유, Ready 청크, 3 Unity Unit 사거리, Player/Enemy 충돌을 검사하며 실패 시 슬롯과 입력을 보존·소비. 액터 겹침 검사에서 Wall TilemapCollider2D를 제외하고 플레이어와 몬스터 Collider는 유지; 상하좌우 인접 셀 설치 및 점유 셀 거부 테스트 추가. 기존 WorldGrid/WorldGridWorld 변경 이벤트로 Tilemap·Collider 갱신, 청크 월드 플레이어 변경 델타 기록 및 기존 채굴 재사용. Main Player에 컴포넌트와 참조 연결; Unity MCP 컴파일 통과, EditMode 152/152 및 PlayMode 73/73 통과, 최종 Console Error 0·Warning 0; 사용자가 인접 셀 설치, 플레이어 점유 위치 설치 방지, 설치 벽 충돌을 수동 확인함 |
| World (Unity) | 플레이어 추적 카메라 | 구현 완료 | 기존 Main Camera의 Player 부드러운 추적과 WorldGrid 경계 보정; 카메라 시작 정렬 및 실제 추적·경계 동작 사용자 확인 완료 |
| World (Unity) | 플레이어 중심 자동 청크 스트리밍 3-D | 구현 완료 | Player 중심 5×5 데이터 유지, 우선 3×3 및 화면 표시 청크의 Tilemap·Collider 준비, 이동 경계 대기와 대시 경로 예약, 프레임별 처리량 및 Profiler 표식 연결. 카메라 범위는 직교 Size·Aspect와 카메라 축으로 계산해 ViewportToWorldPoint 경계 호출을 제거; Size 9 범위 회귀 테스트 추가, 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| World (Unity) | 청크 스트리밍 Scene View 디버그 시각화 | 사용자 확인 대기 | 별도 Editor 전용 컴포넌트가 실제 WorldChunkStore의 표시 상태를 읽어 활성 청크 초록색·비활성 청크 회색, 카메라 노란색, 플레이어 빨간색으로 표시. 표시 상태 전환은 청록/주황 외곽선으로 잠시 강조하고 전체·표시 청크 수를 Scene View 라벨로 제공. Inspector 기본값은 OFF이며 별도 EditorOnly GameObject에 수동 추가 필요; Unity Editor 확인 대기 |
| Combat | CombatManager & HealthData | 구현 완료 | DOD HealthData 단일 원본 유지; 사망 상태에서도 등록된 세대의 최대 체력을 조회하도록 보강; 관련 PlayMode 확인 완료 |
| Combat | CombatReceiver | 구현 완료 | DOD 체력 데이터를 복제하지 않고 Custom Inspector에서 현재/최대 체력을 읽기 전용 표시; 피해와 체력 갱신 PlayMode 확인 완료 |
| Combat | CombatBootstrap | 구현 완료 | Main 씬 공유 매니저 초기화 및 EntityManager 공유 PlayMode 확인 완료 |
| Combat | 테스트 적 초기화 및 피해 연결 | 구현 완료 | EnemyCombatInitializer가 사망 이벤트에서 적 제거를 요청하고 OnDestroy에서 Dead Entity Release; PlayMode 확인 완료 |
| Combat | EnemyData | 구현 완료 | 종류별 ScriptableObject 설정 및 적 프리팹 연결; PlayMode 확인 완료 |
| Combat | 일반 몬스터 대기·추적·조사 | 구현 완료 | EnemyData별 감지·추적 종료 범위와 조사 시간, EnemyChaseAI 상태 전환 및 마지막 발견 위치 조사; PlayMode 확인 완료 |
| Combat | 일반 몬스터 다중 생성 및 종류별 데이터 | 구현 완료 | Slime/Goblin EnemyData와 프리팹, 종류별 생성 수 및 공유 매니저 초기화; 체력·이동·공격 독립 적용과 사망 정리 PlayMode 확인 완료 |
| Combat | 일반 몬스터 공격 AI | 구현 완료 | EnemyData 공격력·사거리·간격 사용 및 Player CombatReceiver 피해; 사거리와 반복 공격 PlayMode 확인 완료 |
| Combat | Slime 돌진·복귀 공격 | 구현 완료 | 인스턴스별 고정 복귀 기준점, 적중·빗나감 복귀, 경로 차단, 도착 후 1초 대기와 재공격; Slime/Goblin 동시 공격 독립성 PlayMode 테스트 13개 전부 통과 및 사용자 확인 완료 |
| Combat | 플레이어 체력 및 사망 처리 | 구현 완료 | 공유 매니저에 최대 체력 100 등록; 사망 시 입력·이동·무기 조준·공격 중단 및 추가 피해 차단; 사용자 확인 완료 |
| Combat | CombatReceiver 런타임 어셈블리 분리 | 사용자 확인 대기 | Combat asmdef 추가 및 Player.Weapons 참조 연결; 전투 PlayMode 확인 완료, 전체 Unity 컴파일 및 EditMode 결과 미확인 |
| Combat | Combat EditMode Tests | 사용자 확인 대기 | 기존 테스트에 사망 후 최대 체력 유지 검증 추가; 이번 변경 테스트 미실행 |
| Weapon | WeaponData 콘텐츠 | 구현 완료 | 무기별 공격 설정 ScriptableObject와 인벤토리 아이템 ID 연결 구성 |
| Weapon | 퀵슬롯 장비 선택 및 입력 | 구현 완료 | 별도 WeaponSlot 배열 제거; 인벤토리 앞 10칸 선택에 맞춰 무기·채굴 도구 연결, 빈 슬롯에서 해제 및 휠 순환 구현; 게임 기능 사용자 확인 완료; 자동 테스트 상태는 2절 참조 |
| Weapon | WeaponView | 구현 완료 | 기존 SpriteRenderer를 재사용해 비사용 시 아이콘을 숨기고 공격 요청에 120도 준비·휘두르기·회복 모션을 표시. 화면용 Transform만 움직이고 근접 판정은 기존 Player 기준을 유지; Unity 화면 기능 사용자 확인 완료 |
| Weapon | 공격 입력 및 반복 주기 | 구현 완료 | PlayerInputHandler 입력 전달, WeaponAttack의 즉시·반복 요청 및 무기 교체 취소; 사용자 확인 완료 |
| Weapon | 근접 공격 판정 | 구현 완료 | Arc/Thrust Physics2D 판정, Enemy Layer 필터 및 CombatReceiver 피해 전달; 사용자 확인 완료 |
| Weapon | 무기 시스템 EditMode Tests | 사용자 확인 대기 | 무기 참조 변경 이벤트와 공격 반복 테스트 유지; Unity Test Runner 재실행 대기 |

## 2. 사용자 확인 반영 및 잔여 검증

- 사용자가 구현되어 사용자 확인 대기 중이던 게임 기능을 직접 확인했으며 정상 동작한다고 확인했습니다. 이에 따라 절차적 지형·동굴, 청크 데이터 및 생성·복원·표시·스트리밍, 인벤토리·아이템 분류·퀵슬롯·제작·채굴 보상·아이콘, Tilemap 렌더링·충돌, Weapon 콘텐츠·선택·표현 항목을 위 표에서 `구현 완료`로 갱신했습니다.
- 이번 확인은 게임 기능의 사용자 확인 결과입니다. 아래 기술 검증 및 측정 항목은 별도로 완료 처리하지 않았습니다.

### 남은 기술 검증

- 청크 지형 및 연결(3-A~3-C)의 Unity EditMode/PlayMode 자동 테스트 재실행이 필요합니다. 기존 standalone .NET 결과는 Unity Test Runner 검증을 대체하지 않습니다.
- 플레이어 중심 청크 스트리밍의 Unity 회귀 테스트와 실제 Profiler 측정은 미완료입니다. Profiler 측정 전에는 성능 개선을 완료했다고 기록하지 않습니다.
- Scene View 청크 디버그 시각화의 Editor 컴파일·표시 동작 확인은 대기 중입니다.
- Combat 런타임 어셈블리 분리의 전체 컴파일 및 EditMode 검증, Combat EditMode Tests와 Weapon EditMode Tests의 최신 실행 결과는 별도로 확인해야 합니다.
- 2026-12-07 Unity MCP에서 기록한 전체 EditMode 150/150, PlayMode 67/67 통과 결과는 당시 실행 결과로 유지합니다. 이후 변경분에 대한 재실행 결과로 간주하지 않습니다.
- 2026-12-09 블록 설치 변경에 대해 Unity MCP 컴파일 완료, 관련 EditMode 2/2 및 인접 셀·액터 점유 PlayMode 검증 통과, 전체 회귀 EditMode 152/152 및 PlayMode 73/73 통과를 확인했습니다. 최종 Console 조회는 Error 0개, Warning 0개였습니다. 이후 사용자가 인접 셀 설치, 플레이어 점유 위치 설치 방지, 설치 벽 충돌을 수동 확인해 블록 설치 시스템을 구현 완료로 갱신했습니다.
## 3. 다음 예정 작업

- 플레이어 중심 자동 청크 스트리밍 3-D의 실제 Profiler 측정 및 결과 기록
## 4. 확인된 이슈 및 주의 사항

- 네임스페이스 오타(`Prohect_DOD_Undergird`): 추후 사용자 승인 후 일괄 리팩토링 검토 필요
- Player Rigidbody2D Interpolation을 Interpolate로 설정했으며, 사용자가 달리기·대시 중 Jitter 해소를 확인함
- Unity batchmode 실행은 종료 코드 1 및 결과 XML 미생성으로 검증에 사용할 수 없었으나, Unity MCP Test Runner에서 EditMode 150/150 및 PlayMode 67/67 통과를 확인함. 이는 MCP를 통한 테스트 검증 결과이며 batchmode 문제와는 별도임
- Main 씬 테스트 생성기는 Slime·Goblin 프리팹을 각각 1마리, 2.0 간격으로 생성하고 TestEnemy는 종류별 목록이 없을 때 사용하는 단일 프리팹 fallback으로 연결됨; 정식 콘텐츠용 Enemy 프리팹 및 웨이브 스폰 시스템은 미구현
- Main.unity에 저장된 Main Camera Orthographic Size는 5이며, 사용자 런타임 확인값 9와 차이가 있음; 이번 청크 경고 수정에서는 카메라 설정을 덮어쓰지 않았으므로 Unity Inspector 및 씬 저장 상태 확인 필요
- 테스트 적 생성 경로는 Main 씬 전용이며 정식 Enemy 프리팹 및 웨이브 생성 시스템은 미구현
- 투사체 생성 및 유도 기능은 미구현

## 5. Unity MCP 연결 및 검증 기록

- 2026-12-07 연결 확인: Unity MCP에 `Project_DOD_Undergrid`가 연결되어 있고 Unity `6000.4.0f1`, 활성 Scene `Main`으로 확인됨. Editor는 유휴 상태이며 컴파일 중이 아니고 도구 실행 준비 상태임.
- 사용 가능한 Unity MCP 도구는 전체 49개이며, 현재 프로젝트 전용 custom tool 리소스는 36개를 보고함.
- Unity MCP Test Runner 실행 결과: EditMode 150개 성공, 실패 0개, 스킵 0개. PlayMode 67개 성공, 실패 0개, 스킵 0개. `get_test_job`으로 각 실행의 완료 및 통과 상태를 확인함.
- 테스트 종료 직후 Console 조회는 Error 0개, Warning 0개였음. 후속 연결 확인 시점에는 Error 0개, Warning 1개가 조회됨: Input Manager가 폐기 예정이라는 Unity 경고. 조회 시점이 다른 결과를 구분하여 기록함.
- 일부 PlayMode 테스트 출력에는 Audio Listener가 없다는 메시지가 포함되었으나, 테스트 결과는 통과였음. 현재 Console의 Error/Warning 조회 결과와 테스트별 출력은 별도로 취급함.
