<p align="center">
  <img src="assets/HanaAutoCompat.png" alt="HanaAutoCompat logo" width="240">
</p>

# HanaAutoCompat

**SPT 5.0.x · Server mod · MIT**  
[Download the install ZIP](https://github.com/Kawaii-Yuki/HanaAutoCompat/releases/latest) · [한국어 설치 안내](#한국어)

HanaAutoCompat checks how modded parts were cloned and which slots already accept their originals. It adds compatible parts and carries over conflicts at server start. Existing restrictions are preserved. No client plug-in or HANA item pack is required.

## Installation

1. Stop the server and game. Back up your profile and move any previous HanaAutoCompat folder outside the mods directory.
2. Download **HanaAutoCompat-3.2.0-Install.zip** from Releases. Extract the ZIP directly into your **SPT game root** (the folder containing `EscapeFromTarkov.exe`). Merge the included `SPT_Runtime` folder with the existing one. Do not extract inside `SPT_Runtime`.
3. Check for `SPT_Runtime/user/mods/HanaAutoCompat/HanaAutoCompat.dll` and `config.json`. Restart the server after installing or changing mods.

Before removing the mod, detach parts that rely on its added compatibility.

## Scope and configuration

Version 3.2.0 retains discovery for grips, tactical devices, optics and sights. The new `variants` setting extends clone checks to mounts, external magazines, muzzle devices, suppressors, stocks, receivers, barrels, handguards, gas blocks, charging handles, bipods and launchers. A match needs evidence from the original prefab or stock attachment lists. Magazine checks also compare ammunition filters, reload type and animation index. Ammunition itself is unchanged.

Use the supplied 3.2.0 config and reapply your custom settings. Keeping an older config without `variants` disables the extra scan. Required, shared and multi-filter slots are skipped. Check physical clearance and animations in game.

An isolated SPT 5.0.1 comparison retained all 532 previous rules and added 229 attachment links and 111 conflict rules. Results depend on installed mods.

Changes apply automatically. Set `dryRun` to true in `config.json` to preview them in `audit.log`, which is replaced on each startup. Use `deny` for excluded 24-character template IDs or set `enabled` to false to disable processing.

## Build and testing

With the .NET 10 SDK and a local SPT installation, run `dotnet build src -c Release -p:SptRoot="D:\5.0"` from the repository root. Substitute your own installation path. Package the built DLL alongside src/config.json.

The original SPT 5.0.0 audit covered 562 presets and 29 default weapon assemblies. The public build uses SPT 5.0.1 references. In-game fit is unverified. The fixture is for disposable servers only. The Python regression script requires separately captured audit data and a local database. Neither is distributed here.

## Credits

HANA · [MIT](LICENSE.txt). Based on concepts from AutoCompat Framework 1.3.2 by Solid-Rhoads. See the [original MIT notice](Legacy-LICENSE.txt).

## 한국어

**SPT 5.0.x 서버 모드**로, 복제 원본과 기존 장착 필터를 비교해 부품 호환과 충돌 제한을 추가합니다. HANA 아이템 팩이나 별도 클라이언트 플러그인은 필요하지 않습니다.

프로필을 백업하고 Releases에서 **HanaAutoCompat-3.2.0-Install.zip**을 받으세요. ZIP을 **게임 루트(`EscapeFromTarkov.exe`가 있는 폴더)**에 바로 풀고 기존 `SPT_Runtime` 폴더와 병합하세요. `SPT_Runtime` 안에서 압축을 풀면 폴더가 중복됩니다. 설치 후 DLL 위치는 `SPT_Runtime/user/mods/HanaAutoCompat/HanaAutoCompat.dll`입니다.

서버와 클라이언트를 종료하고 이전 HanaAutoCompat 폴더를 mods 밖에 백업한다. 설정을 변경하지 않았다면 새 모드 추가 후 서버를 다시 시작하면 된다. 제거 전 추가 조합을 분리한다.

## 동작
기동 초기에 서버에 포함된 Harmony로 CustomItemService.CreateItemFromClone의 성공 결과와 원본 ID를 관찰한다. 최종 검사 시 자신의 관찰 코드를 해제한다. 서버 파일 자체는 수정하지 않는다. items, CustomItems 및 일부 HANA JSON의 clone, itemTplToClone, sptID를 함께 읽는다. 등록 후 DB와 순정 DB를 비교한다. 다른 모드가 검사 이후에 바꾸는 내용은 다음 기동 전까지 추적하지 않는다.
모드 장착처에서 순정 부품이 누락된 경우 2.0.1의 순정 허용 집합 비교와 CQR 단방향 규칙을 유지한다. 순정 장착처에 모드 부품을 새로 넣을 때는 원본 ID와 같은 분류, 동일 프리팹 또는 지정된 색상 접미사, 순정과 현재 DB 양쪽의 원본 허용을 확인한다. 3.1은 위 일반 규칙 외에도 순정 원본 장착 슬롯 전체가 이미 확인되거나, 복제 원본 파일명에 _retex가 붙고 순정 슬롯 5개 이상에서 확인된 경우 현재 원본 부품을 받는 다른 장착처도 검사한다. 두 경우 모두 원본 순정 슬롯이 10개 이상이어야 한다. 번호형 전술장비, 조준경, 마운트 등에서도 개별 필터에 원본이 있어야 하며 mod_equipment는 확장하지 않는다. 기존 순정 허용 범위 전체와 일치하는 모드 부품은 다른 모드 장착처에서도 검사한다. 확인된 원본의 충돌 관계는 직접 및 역방향으로 추가하며 기존 제한은 삭제하지 않는다.
3.2.0은 기존 손잡이·전술장비·조준기 탐색에 더해 마운트, 외부 탄창, 총구장치, 소음기, 개머리판, 리시버, 총열, 핸드가드, 가스블록, 장전손잡이, 양각대, 발사기 등의 복제 파츠를 검사합니다. 원본 프리팹 또는 순정 장착 목록을 대조하며, 탄창은 탄종 필터와 장전 방식, 애니메이션 인덱스도 비교합니다. 탄약 자체는 변경하지 않습니다.

새 설정 파일의 `variants`가 확장 범위를 정합니다. 기존 설정을 그대로 쓰면 추가 탐색이 꺼지므로 3.2.0 설정에 개인 설정을 옮겨 주세요. 필수 슬롯, 공유 필터, 다중 필터는 제외합니다. 실제 모델 간섭 및 모션은 게임에서 확인해야 합니다.

SPT 5.0.1 격리 서버에서 기존 532건을 유지하고 장착 호환 229건과 충돌 규칙 111건을 추가했습니다. 설치한 모드에 따라 결과가 달라집니다.
기본값은 자동 적용이다. dryRun은 기록만 남긴다. deny는 24자리 템플릿 ID 배열이며 enabled로 동작을 끈다. groups는 구형 수동 규칙용이다. audit.log는 서버 시작마다 교체된다. observed clones는 관측 횟수, proof는 근거, hold는 보류, added는 변경, conflict는 충돌 제한, STOP은 처리 오류다. observer warning은 API 관찰 문제다.

## 기존 격리 서버 검증
SPT 5.0.0과 EchoKO 1.0.1, Resonance 0.35.5를 사용했다. 신규 모드 모의 실행과 적용, 제거 후 재기동에서 모두 HTTP 200을 받았다. 3.1은 호출자 정보가 없을 때 등록된 모드의 호출 스택을 확인해 원래 소유 모드를 전달한다. 추적을 끈 대조군과 모드 20개, 캐시 ID 549건이 일치했다. 기존 설치 구성에서 호환 추가 1,770건 및 충돌 제한 87건을 확인했다. 프리셋 562개의 신규 충돌 여부와 기본 무기 29종의 필수 슬롯, 부모 관계, 호환 필터를 검사했다. 클라이언트의 실제 메시 및 모션은 별도 확인 대상이다.

## 빌드
공개용 DLL은 SPT 5.0.1을 참조해 빌드했으며 게임 내 장착과 모션은 미검증 상태입니다. 소스의 src에서 .NET 10 SDK로 dotnet build -c Release -p:SptRoot=D:\5.0 실행. tests/fixture는 폐기할 수 있는 격리 서버 전용이며 실제 서버에 설치하지 않는다. verify31.py는 LocalAudit로 추출한 baseline, dry31, live31, release310의 items 및 presets 감사 파일과 final201, dry31, live31, release310의 auditlog 파일, server/SPT_Data/database/templates/items.json이 있는 환경 전용이다. python verify31.py live31 및 python verify31.py release310 실행. 게임 데이터와 타 모드 파일은 포함하지 않는다.
AutoCompat Framework 1.3.2를 참고한 독립 구현이다. 고지는 Legacy-LICENSE.txt 참조.
