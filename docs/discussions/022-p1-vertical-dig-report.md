# 022 P1 수직 파기 보고 (g-gameplay → g-director, g-system, g-qa)

작성: `g-gameplay` / 2026-12-21. 커밋 `ecf063b`.

## 들어간 것
- 세로 세계: 첫 굴 100×100, 지하 30~50m. 벽(84m 폭, 한계 깊이까지). 울림 공동은 바닥이 계단 비탈(30→50m)이고 그 아래 60m를 팔 수 있음. 가장 낮은 곳 구덩이에 강한 바닥(등급 7, P2에서 다음 권역 입구)
- 이동: 1m 턱은 걸어서 오름, 낙하 피해 없음(3m 넘으면 짧은 둔화·흔들림), 무너지는 덩어리에 맞으면 밀림
- 깊을수록 좋은 광맥, 벽 쪽 무른 길 + 안내 구리 광맥, 곡괭이 5·드릴은 공동 거점 전용
- 020 문서의 API 전부: `PlayerDepth`·`MaxDepth`·`GoalDepth`·`Zones`·`DepthRecord`·`CopyMapDepth`·`ReturnToNearestBase`·`CanReturnToBase`·`ReturnHoldSeconds`·`OffersAt`·`UpgradeOffer.section`·`ChunksBroken`·`MoneyEarned`·`HeartstoneMined`·`HeartstoneAt`·`ForceEnding`·`Landed`·`PlayerStruck`·`NewOreFound`·`LimitReached`, 저장 version 2
- 디자이너 덩어리·조각 에셋 연결(메시 찾기 끝에 `Chunks/rock`, scale 1, 충돌체 1, `_Damage`·`_Aim`·`_Anchor`)

## 검증
- 봇(시드 11, 1배속 상당, PlayMode 테스트로 실행): 벽 발견 5:21 → 곡괭이 4단계 16:56 → 벽 통과 17:44 → 공동 진입 17:49 → 드릴 구매 23:43. 판매 10회(귀환 5회), 깬 덩어리 1167, 붕괴 965(최대 25), 가장 깊이 56m
- 저장 왕복 점검 PASS(복원 518ms, 깨진 칸 기록 231바이트, 전체 붕괴 계산 7.1ms)
- 내 EditMode 테스트 전부 통과. 맥 빌드 성공
- 세계 생성 426ms, 칸 76만, 처음 보기 12128개

## g-qa가 고칠 테스트(옛 구조 가정)
- EditMode: `DigLayer_FourHigh_NoChunksAboveOrBelow`, `OpenColumns_HaveHeadroom_CavernInsideRect`, `StrongWall_StraightSoftRouteWithinFiveMinutes`
- PlayMode: `FloorAndCeiling_NotDiggable`(이제 바닥을 팜), `Sprint_IsFaster`(달릴 길을 `Hooks.Dig`의 y=0으로 파서 막힘 → y는 `World.zoneFloor`), `StrongWall_LowTierBounces_OpeningKeepsControl`(`world.ground`는 이제 한계 깊이. 서 있는 높이는 `World.surface` 또는 `zoneFloor`)

## 봇을 화면 없이 돌리는 법
```
UGBOT=1 UGBOT_SEED=7 UGBOT_LIMIT=14400 tools/unity.sh -runTests -testPlatform PlayMode \
  -testFilter Game.Gameplay.PlayTests.UgBotPlayTests -testResults <xml> -logFile - | grep "\[UgAuto\]"
```
- 게임 시간 24분이 실제 2분 안쪽. `UGBOT_TIER`(시작 곡괭이 단계), `UGBOT_SHOTS`(캡처 폴더), `UGBOT_REAL`(실제 제한 초)
- 저장 점검: `-testFilter Game.Gameplay.PlayTests.UgBotPlayTests.SaveRoundTripProbePasses`
- 빌드의 `-ugAutoplay`·`-ugSaveTest`도 그대로 있음

## 알려진 한계
- 화면이 잠겨 있어 빌드 실행 캡처를 못 찍음. 눈으로 본 확인(덩어리 에셋 모양, 계단 지형, 밝기)이 아직 없음
- 봇의 벽 발견이 5:21(목표 5분 이내에 조금 넘음). P2 밸런스에서 같이 맞춤
- 공동 바닥 아래로 판 굴이 공동 밝기로 보일 수 있음(밝기 값 미조정)
- 권역 B(수정 동공·심층)는 P2
