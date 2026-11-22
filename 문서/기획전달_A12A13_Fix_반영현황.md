A12~A13 Fix 기획서 반영 현황 (11/21)

※ 코드 컴파일만 확인했고 실제 플레이 테스트는 아직 안 했습니다. 수치는 전부 인스펙터에서 바꿀 수 있습니다.

■ 기능 수정 - 몬스터 웨이브
- 몬스터마다 등장 시점과 생성 연출 시간을 따로 줄 수 있습니다.
  MonsterWave > Waves > Monsters 각 칸
    Spawn Time : 웨이브 시작 후 이 몬스터가 나오기까지(초). 0이면 바로
    Spawn Action Delay : 이 몬스터의 생성 연출 시간(초). 음수면 웨이브의 Spawn Action Delay 사용
- 늦게 나올 몬스터가 아직 안 나왔으면, 먼저 나온 몬스터를 다 잡아도 다음 웨이브로 넘어가지 않습니다.
- 생성 연출 중에는 이동·추적·공격·피격 판정이 전부 꺼집니다(대시도 통과). 둥지(MonsterNest) 소환에도 똑같이 적용됩니다.
  몬스터 인스펙터 > 소환 직후 = 생성 연출
    Spawn Trigger : 생성 연출 시작 때 거는 애니메이터 트리거 이름(기본 "Spawn", 컨트롤러에 있을 때만)
    Spawn Sound : 생성 연출 소리(선택)
- 부유산포균처럼 죽으면서 몬스터를 낳는 개체는, 낳은 몬스터까지 다 잡아야 처치로 칩니다.

■ 몬스터 공통 AI (모든 몬스터 인스펙터에 새 항목)
1. PC와 거리 유지 (Keep Distance / Keep Distance Range / Wander In Band / Wander Outer Range ...)
   - 비행균에만 있던 기능을 공통으로 옮겼습니다. 비행균은 기존 값 그대로 유지됩니다. 나머지 몬스터는 기본 꺼짐.
   - 지상형은 좌우로만, 비행형은 2D로, 거미류는 붙은 면을 따라 움직입니다.
   - Keep Distance Range를 공격 사거리보다 크게 두면 공격을 못 하니 주의해 주세요.
2. 지형 회피 (Avoid Terrain, 기본 켜짐 / Wall Detect Distance)
   - 비행형: 가려는 방향이 막히면 위쪽 → 아래쪽 → 벽을 따라 미끄러지기 순으로 빈 방향을 찾습니다(PC·오브젝트가 있는 방향 제외). 전부 막히면 기존처럼 벽에 붙습니다.
   - 지상형: 앞이 벽이면 순찰은 되돌아가고, 추적·후퇴는 그 자리에 섭니다. 바닥·완만한 경사는 벽으로 치지 않습니다.
3. 몬스터 간 거리 유지 (Separate From Monsters, 기본 켜짐 / Separation Distance 1.2 / Separation Strength 0.5)
   - 추적 중에만 적용되고 공격·패턴·넉백 중에는 적용하지 않습니다.
4. PC 벽 압박 시 후퇴 (Retreat When Pinned, 기본 꺼짐)
   - Pin Check Range 안에 PC가 있고, PC 등 뒤 Pin Wall Distance 안에 벽이 있으면 새 공격을 멈추고 물러납니다.
   - Retreat Distance만큼 벌어지거나 Retreat Max Time이 지나면 끝나고, Retreat Cooldown 동안은 다시 후퇴하지 않습니다(접근·후퇴 반복 방지).
   - 지상형: PC를 바라본 채 뒷걸음 / 비행형: 반대 방향으로 비행 / 거미균·침식거미균: 뒤로 점프(애니메이터 트리거 "Retreat")
   - 뒤가 막혔거나 낭떠러지면 무리하게 움직이지 않습니다. 소형거미균은 적용되지 않습니다.

■ 비행균
- 돌진 중 지형(PC·몬스터 제외)에 부딪히면 돌진을 끊고 반대로 살짝 튕긴 뒤 멈췄다가 행동을 재개합니다.
  돌진 중 지형 충돌 > Stop Dive On Terrain Hit / Dive Bounce Speed 3 / Dive Bounce Time 0.15 / Dive Bounce Pause 0.5

■ 침식 거미균
- 처치 후 섭취하지 않습니다. 사망 연출(Death Duration 1.5초, 트리거 "Death") → 사망 위치 중심에 다크셀 조각 생성 → 몸이 사라집니다.
  셀은 떨구지 않습니다. 다크셀 조각은 섭취(좌클릭)로만 얻을 수 있습니다.
  벽·천장에서 죽으면 조각이 바닥까지 떨어집니다. 조각을 안 먹고 씬을 나가도 다시 들어오면 그 자리에 남아 있습니다.
- 회복 오브젝트: 몸 중심에서 포물선으로 튀어나오고, 중력을 받아 바닥에 내려앉습니다. 벽·천장에 닿으면 튕겨서 벽 밖으로 나가지 않습니다.
  Heal Launch Side Speed (2~6) / Heal Launch Up Speed (7~11) / Heal Launch Gravity 25
- 벽면 이동: 첫 이동 전 준비 시간(Wall Move Windup 0.8초)을 추가했습니다. 시작할 때 "WallMove" 트리거를 겁니다(모션 연결 자리).

■ 그 외 메모
- 세이브 포인트 몬스터 리젠: 이미 구현돼 있습니다(모든 씬의 죽은 몬스터 재생성, 둥지 등 영구 파괴 대상 제외).
- 벽에 붙어 점프하면 낮게 뛰던 문제: 올라가는 중에는 벽 슬라이딩이 걸리지 않게 했고, 벽 쪽으로 밀착하며 생기던 마찰도 없앴습니다.
- 화이트셀 대시 공격 콜라이더: 몸 판정과 별도로 전방 범위 판정을 추가했습니다.
  실행하면 자식 오브젝트 "DashAttackCollider"가 자동으로 생깁니다. 프리팹에 미리 만들려면 PlayerController 컴포넌트 우클릭 > "대시 공격 콜라이더 만들기".
  오른쪽 대시 기준으로 위치·크기를 잡으면 대시 방향으로 돌려서 판정합니다. 콜라이더는 꺼진 상태가 정상입니다(모양으로만 사용).
  기본 크기 1.2 x 1.1, 앞쪽 0.55
- 효과음 자리: PlayerSFX > 분열 항목
    Fission Charge Sound : Q 홀드 중 재생, 중간에 떼면 끊김
    Fission Spawn Sound : 분열체가 생성되는 순간
    Switch Control Sound : 1~4(및 Tab) 조종 전환 직후
- 분열체 씬 이동 제거: 분열체는 씬 이동 통로(AreaPortal)로 넘어가지 않습니다.
  통로 영역에 분열체만 막는 방벽이 생기고, 조종 중인 분열체가 가까이 가면 페이드 인으로 보였다가 멀어지면 사라집니다. 본체는 그대로 통과합니다.
  AreaPortal > 분열체 차단 방벽 : Block Clones / Barrier Show Distance 3 / Barrier Fade Time 0.25 / Barrier Color
