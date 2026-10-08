# SimpleCapGIF v1.0.0 — Codex Goal 실행 계획

> 상태: 완료 — 2026-09-30 사용자 수동 테스트 완료 확인 및 목표 종료 요청 반영. G100-00~08 구현·자동 검증·패키지 검증과 사용자 수동 인수를 기록했다. 2026-10-09 별도 사용자 배포 승인으로 v1.0.0 정식 태그·Release 공개 완료. 배포 커밋·검증·ZIP 해시는 실행 기록의 정식 배포 항목 참조.
> 조사 기준: `88063c2037336182e6921020d010f59d06e56ecc` (`v0.3.0`)
> 구현 시작점: [v0.3.1 실행 기록](codex-execution-v0.3.1.md)의 구현·검증 결과와 미실행 항목을 확인한 기준 커밋
> 목표: UI를 복잡하게 만들지 않고 게임/영상 녹화 성능, 배포 크기, 저장 신뢰성을 개선한다.

## 최종 완료 기록 — 2026-09-30

사용자가 제공된 빌드로 수동 테스트를 모두 마쳤다고 확인하고, 필요한 후속 정리 후 중단된 goal을 종료하도록 요청했다. 기존 외부 수동 검증 대기는 이 사용자 확인으로 해소한다. 이 최종 기록이 아래의 과거 active/blocked 상태와 중간 미실행 목록보다 우선한다.

- G100-00~04: v0.3.1 기준선 고정, bounded 계측, 커서/샘플 비용 절감, D3D 소유권·시간격자·부분 저장/재시도 구현. 캡처 변경 `880360d`, GIF 종료 경계 `a4f5e7b`, 실제 접근 거부 및 복구 재시도 근거 보존.
- G100-05~06: minimal runtime과 fixture 도구 분리 `cd1d9a1`, 고정 소스/해시·고지·패키지 검증, B/C 측정과 독립 디코딩, 20회 반복·30초 고부하·60초 Soak 결과 보존. 전체 성능 향상을 주장하지 않으며 느려진 profile과 긴 GIF 비용도 유지한다.
- G100-07: 저장 단계·취소·콜백 무효화 `2cfcb9a`, 검증 중 취소·normalization 임시 파일 정리 `00447a0`. 9개 언어와 취소 회귀 검증.
- G100-08: 공통 검증·동일 artifact 공개 게이트 `62197f6`, 보완 후보 `c2ae271`의 Release 빌드/Core 136/통합 134/Soak 1/실제 ZIP smoke 4건 및 actionlint 통과. 사용자 수동 테스트 완료 확인으로 인수 종료.

사용자 제공 ZIP은 `artifacts/manual-test-v1.0.0-rc.1/SimpleCapGIF-v1.0.0-rc.1-win-x64.zip`, 92,397,907 bytes, SHA-256 `64bfdcbaa5acdc8ddc188db2d04827199465e6e82eb70a456715fc78d356b183`이다. 자동 검증 ZIP(c2ae271, SHA-256 `8d6b767450f198cf3fd2f9196baa715a6dfdb3f8351fd0522d8df1f4b422d52f`)과 압축 내부 파일 23개가 모두 내용 해시까지 일치한다. ZIP 자체 해시는 다르므로 두 산출물을 혼동하지 않는다. 연결 근거는 수동 테스트 폴더의 `acceptance.json`에 보관했다.

수동 테스트 완료는 **사용자 보고**이며 에이전트가 직접 관찰한 하드웨어별 검증으로 바꾸지 않는다. 개별 게임·장비·DPI 결과표와 새 성능 측정값은 제공되지 않았으므로 만들어 채우지 않았다. 하단 체크리스트의 개별 증거 미기록 항목, 과거 실패/미실행 로그는 이력을 위해 유지한다. hosted CI 실행과 bit-identical 재빌드는 계속 미실행이며 이번 종료 요청을 근거로 성공 처리하지 않는다. 정식 버전 승격·태그·push·Release 공개는 이번 목표 종료와 별개이며 수행하지 않았다. 테스트한 RC와 앱 코드를 그대로 보존한다.
## 과거 실제 환경 검증 차단 기록 — 2026-09-30

독립적으로 진행할 수 있던 취소 회귀·공통 ZIP 재검증·워크플로 정적 검사·실제 NTFS 접근 거부/재시도 검증을 마쳤다. 최근 연속 목표 턴에서 동일하게 남아 있던 실제 게임/내장 GPU/깨끗한 Windows 검증은 외부 환경이나 사용자 결과 없이는 완료할 수 없다. 현재 GPU는 RX 9070 XT와 Parsec 가상 어댑터뿐이다. 게임/재현 장면 및 추가 내장 GPU 장비 여부를 사용자에게 요청했으나 아직 답변이 없다.

Windows UI 도구도 확인했다. computer-use 스킬의 공식 node_repl/@oai/sky 초기화는 첫 실행과 재시도 모두 실패했으며 최종 오류는 `windows sandbox failed: helper_unknown_error: apply deny-read ACLs`, kernel exited(code=1)이었다. 앱 UI 입력은 전혀 수행하지 않았다. 이는 검증 성공이나 자동 승인 심사의 거부가 아니라 도구 실행 환경 오류다.

현재 소스 작업 트리는 clean이고 진행 중인 검증 프로세스는 없다. 앱 후보는 c2ae271, RC ZIP SHA-256은 8d6b767450f198cf3fd2f9196baa715a6dfdb3f8351fd0522d8df1f4b422d52f다. 문서 기록 커밋은 앱 후보를 바꾸지 않는다. 목표를 완료하거나 사용자가 요청하지 않은 일시중지로 처리하지 않고, 반복된 외부 검증 차단으로 blocked 상태로 전환한다.

재개 조건: native UI 도구 실행 환경 복구 또는 동일 후보의 수동 UI 결과, 재현 가능한 게임 장면, 내장 GPU/깨끗한 Windows 검증 환경 또는 해당 후보의 테스트 결과. 물리 장치 제거/디스크 full 및 전체 DPI/커서/게임 포커스 매트릭스도 결과를 실제로 얻기 전까지 미실행이다. 태그·push·Release 공개는 수행하지 않았다.
## 최신 감사 보완 — 검증 중 취소

완료 감사에서 WebP verifier의 취소 토큰 누락을 발견해 GIF/WebP 검증 루프와 최종 rename 직전 취소 확인을 보완했다. normalization 임시 파일 소유권/실패 정리도 보완하고 관련 3개 회귀 테스트를 통과했다. 이전 62197f6 ZIP은 수정 전 후보로 보존한다. 첫 rc-validation-cancel-final 실행은 Soak 도중 세션이 사라졌고 종료 증거가 없어 미완료다. 프로세스가 남지 않았음을 확인한 뒤 rc-validation-cancel-retry에서 같은 clean 커밋 c2ae271로 다시 실행해 빌드/Core 136/통합 134/Soak 1/실제 ZIP smoke 4건을 통과했다. actionlint 1.7.12의 네 워크플로 정적 검사도 통과했으며 hosted CI는 미실행이다.

G100-04 추가 근거: 현재 후보의 production encoder와 패키지 runtime으로 실제 NTFS 파일 생성 권한 거부를 GIF/WebP 모두 시험했다. 실패 시 이전 파일·녹화 보존과 partial 제거, 원래 ACL 복원 후 같은 녹화 재시도를 확인했다. `access-denied-01/results.json` 및 실행 기록 참조. 실제 Recovery 툴바, 디스크 full·장치 제거까지 검증한 것은 아니다.
## 과거 재개 상태 — 2026-09-30

사용자가 `/goal` 재개를 명시했고 실제 상태도 `active`로 확인했다. 아래의 중단 인계 기록은 과거 snapshot이며 현재 작업을 중단하라는 지시가 아니다.

| Goal | 현재 확인된 결과 | 남은 검증 |
|---|---|---|
| G100-00~04 | 캡처/시간격자/커서/복구는 `880360d`에 분리. A→B 실제 HDR·회전 화면 측정과 결정적 회귀 테스트 기록. | 게임 frame-time, 내장 GPU, 전체 커서/DPI/회전 조합, 실제 장치 제거/디스크 full/UI 경합 미실행. |
| G100-05 | manifest/의존성 ZIP 고정, minimal runtime 전환, 소스/고지 동봉. 같은 현재 encoder로 B→C 6개 고정 fixture 준비+3회 측정, 출력 바이트 동일. | bit-identical 재빌드 미실행. 실제 HDR DXGI B→C 비교 완료. 첫 800×450 부분 종료는 보존하고 완주 판정 보완 후 양쪽 재측정 통과; 게임 비교는 미실행. |
| G100-06 | Core 136/통합 134/60초 Soak 통과. 20회 반복 정리, 30초 고변화, repo 밖 실제 RC ZIP 및 누락/변조/fallback 차단 통과. | 고부하 GIF는 567.21초, FFmpeg private peak 약 4.62 GB로 비용이 큼. 깨끗한 Windows와 실제 GUI 전체 매트릭스 미실행. |
| G100-07 | 단계 안내·취소·세션 콜백 무효화·9개 언어 검증 통과. | 실제 게임 포커스와 창 종료/취소 경합 수동 검증 미실행. |
| G100-08 | 공통 validate 경로와 동일 artifact 공개 게이트 구현. `1.0.0-rc.1` clean commit `c2ae271` ZIP 92,397,907 bytes 실제 실행 검증. 문서와 별도 커밋 연결 완료. | hosted CI/게임/GPU/깨끗한 Windows 미실행. |

최근 ZIP 근거는 `artifacts/verification/v1.0.0/rc-validation-cancel-retry/verified-artifact/validation.json`이며 커밋 `c2ae27155f26005fbbbae5a8e1cee57578a6724f`, `dirty=false`이다. SHA-256은 `8d6b767450f198cf3fd2f9196baa715a6dfdb3f8351fd0522d8df1f4b422d52f`. 이전 rc-validation-01은 별도 작업 트리 후보 기록으로 보존한다. 자세한 실패·재검증 경위는 [실행 기록](codex-execution-v1.0.0.md), 수치는 [성능 기준선](performance-baseline.md)을 따른다. 태그·Release는 생성하지 않았다.

## 과거 중단 시점 인계 기록 — 2026-09-30

아래 표는 당시 사용자 요청에 따라 중단했을 때의 snapshot이다. 이후 재개 결과는 위 현재 상태와 실행 기록이 우선한다. 이 표의 미착수/미실행 표기는 당시 상태를 보존한 것이며 현재 완료 항목을 되돌리지 않는다.

### 완료한 작업과 남은 완료 조건

| Goal | 이번까지 구현·검증한 내용 | 이어서 할 일 / 미실행 |
|---|---|---|
| G100-00 | v0.3.1 기준 커밋·실제 배포 ZIP·도구 해시 고정. 기존 Release 빌드, Core 128 / 통합 102, 60초 Soak 통과. 고정 fixture 준비 실행 + 3회 측정 및 A/B 자료 보관. | 실제 게임 기준선, 내장 GPU, 최종 후보 ZIP에 연결된 수동 매트릭스 미실행. |
| G100-01 | opt-in bounded 계측, 앱/자식 프로세스 자원 표본, 구간 시간·프레임 메타데이터 수집. 계측 OFF/ON 비교 및 실제 HDR DXGI 측정. | 실제 게임 frame-time, 장시간 고부하 자원 측정과 커서/샘플 영향 분리 보완. GPU 명령 제출 시간은 실제 GPU 실행 시간이 아님. |
| G100-02 | DXGI 포인터 shape 캐시·중복/잔상 방지, immutable 샘플 snapshot 복사 감소, 메모리 상한 기록. 결정적 커서/추정 테스트 및 B-cursor 실측. | 하드웨어 커서 표시/숨김·shape·애니메이션·게임 자체 커서의 전체 조합 미실행. |
| G100-03 | D3D 전용 worker 소유권, stop/cancel 정리, 고정 시간격자·bounded catch-up, stop 이후 장면 제외, 회전 수정. 프레임 ID/PTS·지연/stop 경계 테스트와 HDR/세로 화면 실측. | 전체 GPU/DPI/회전 조합과 게임 실측 미실행. Map 실측으로 staging ring 이득이 입증되지 않아 즉시 readback 유지. 전반적 성능 개선을 주장하지 않음. |
| G100-04 | 사용자 취소/시스템 실패 분리, 검증된 부분 저장, 재시도/다른 폴더 저장, 활성 세션 lock·복구 보존 상한. Core 136 / 통합 120 non-Soak 및 이후 60초 Soak 1건 통과. | 물리 장치 제거·실제 디스크 full·접근 거부, 실제 UI 취소/종료 경합 미실행. 전체 non-Soak은 마지막 부분 저장 알림 조합 수정 직전 결과이며 이후 Release 빌드는 통과. |
| G100-05 | 소스/컴파일러/옵션 manifest, WSL minimal 빌드 절차, 후보 build-06, CLI 및 production 파일 검증, 대응 소스/고지 포함 의존성 ZIP 생성·해시 확인. | **앱 runtime은 아직 기존 full FFmpeg.** manifest의 archive pin, runtime/fetch/verify/csproj/package 연결, 더 넓은 품질 비교, 실제 앱 ZIP 크기·동작 검증 필요. |
| G100-06 | 벤치마크의 fixture/runtime 인자는 구분되어 있음. | 전체 통합 테스트의 고정 fixture 도구 분리와 minimal 실행 증거, 누락/변조 시 fallback 차단, repo 밖 실제 ZIP, 30초/60초/20회 반복 검증 미실행. |
| G100-07 | 이번 단계 구현 미착수. | EncodeProgress 실제 UI 연결, 변환/확인/완료 구분, 세션 콜백 무효화·실패/취소 경합, 9개 언어 검증. |
| G100-08 | 이번 단계 구현 미착수. | 재사용 CI/동일 artifact 공개 게이트, RC/숫자 버전 분리, 실제 ZIP/hash 검증, 사용자·개발 문서 갱신 및 최종 수동 매트릭스. 태그/Release는 생성하지 않음. |

### 기준, 변경 분리 및 검증 근거

- 기준: `v0.3.1` / `e3aa199b1a301933346387067385d702b5a70f4a`.
- 캡처·타임라인·복구 별도 커밋: `880360d` — `Improve capture timing and preserve interrupted recordings`.
- G100-05 후보/스크립트/검증 helper와 이번 인계 문서는 **미커밋 상태로 보존**한다. 새 커밋·push·태그·GitHub Release를 수행하지 않았다. 앱 버전은 아직 `0.3.1`이다.
- 상세 근거: [실행 기록](codex-execution-v1.0.0.md), [성능 기준선](performance-baseline.md), [minimal 빌드 절차](ffmpeg-minimal-build.md), [설계 결정](decisions.md).
- 최근 앱 검증: `artifacts/verification/v1.0.0/B-recovery/recovery-full-final.log`, `final-build.log`, `soak.log`. C 후보 검증이 기존 도구로 수행한 전체 앱 회귀를 대체하지 않는다.
- A→B-timeline stop→저장 중앙값: 800×450는 901.01→916.91 ms, 1280×720는 3037.40→3039.64 ms. **전체 속도 향상 입증 안 됨.** 실제 HDR 데스크톱 WPF fixture와 외장 GPU 1종의 결과이며 게임 성능이 아니다. B→C 성능 측정은 미실행.

### 중단 시점 minimal 후보

- `dependencies/ffmpeg-minimal.json`에 소스·툴체인·configure 및 검토한 후보 출력 해시가 고정되어 있다. 상태는 `build-candidate-not-enabled-at-runtime`이다. 런타임 allowlist는 변경하지 않았다.
- FFmpeg 소스 `8c9502e9b048e21e1cae96477e338ac0635645ba`, libwebp `733c91e461c18cf1127c9ed0a80dccbcfed599d3`. libwebp는 원본 빌드 recipe 근거이며 원본 바이너리 내부 소스 commit의 독립 증명은 아니다. GCC는 원본 15.2.0에서 후보 MinGW 13.2.0으로 달라졌다. bit-identical 재현 검증은 미실행.
- 최종 빌드 로그: `artifacts/minimal-ffmpeg/build-06.log`; 실행 파일 및 입력 snapshot: `artifacts/minimal-ffmpeg/output/`.
- ffmpeg: **4,674,048 bytes**, SHA-256 `65b4619107eef45987b52a6b74de0833a84638dbcfa159677f5402a9b431b228`.
- ffprobe: **4,456,448 bytes**, SHA-256 `8cefb3a2a795ccd6e5cfe8d7eb9cbfe314cfe7847dc777bd9fe3a83c40a44a60`.
- 합계 **9,130,496 bytes**로 바이너리 합계 목표 12,000,000 bytes 이내. 실제 앱 portable ZIP 목표 100,000,000 bytes 이하는 **미검증**.
- `artifacts/verification/v1.0.0/C-minimal/smoke-03/`: raw BGRA 64×32 / 10 FPS / 10프레임 → FFV1 디코딩 픽셀 동일성, candidate ffprobe GIF 10프레임/1초, 기존 품질 설정 GIF/WebP 및 production verifier·정지 WebP normalization 통과. 작은 fixture의 GIF/WebP는 기존 도구 출력과 바이트 동일. 이를 모든 입력의 시각 품질 검증으로 확대하지 않는다.
- `smoke-results.json` SHA-256 `0e3886bf452a9c46ec4eea072d9000c2b292f8d2861cc3f2c197f769b328500d`; `production-verification.json` SHA-256 `af2da91c875c00a3a455542fc6d25a6180427a48474fd0029a8eca790b255354`. Production GIF 검증은 독립 확인용 기존 ffprobe를 사용했으며, 후보 ffprobe의 프레임 검사는 CLI smoke에서 별도로 통과했다.
- 최종 두 PE의 import는 `bcrypt.dll`, `KERNEL32.dll`, `msvcrt.dll`, `SHELL32.dll`. `pe-imports.json`에 기록.
- 의존성 ZIP: `dependencies/ffmpeg-minimal-win-x64-1.zip`, **24,543,122 bytes**, SHA-256 `e28f195033935cd029d05b391d9f6b0817351d90bc4db6c59bc8826190f2ee98`. 17개 항목, 실행 파일·실제 FFmpeg/libwebp 소스 archive·라이선스/고지·재빌드 입력/스크립트·검증 결과 포함. ZIP 내부 실행 파일/소스 해시까지 확인했고 `dependency-archive-verification.json`에 기록. **사용자 배포 앱 ZIP이 아니다.**
- ZIP 내부 manifest/README는 빌드 입력과 패키징 당시 snapshot이다. 입력 manifest의 `outputs:null`은 의도된 입력 snapshot이며, 저장소의 후보 출력 pin과 구분한다. 이 ZIP의 재생성 동일 해시는 보장하지 않는다. archive 자체 pin은 다음 작업에서 연결한다.
- 앞선 smoke-01 버전 표기 실패와 smoke-02 GIF parser 누락 실패는 삭제하지 않았다. `--enable-parser=gif` 추가 후 build-06/smoke-03에서 해결됨을 기록했다.

### 다음 작업 시작 순서

1. `git status`와 위 파일/해시를 확인하고 사용자 새 변경을 보존한다. ignored `artifacts`의 로그·후보·SDK는 이 로컬 작업 공간에 있으므로 재개 시 존재 여부부터 확인한다. 백그라운드 빌드/측정 프로세스는 남기지 않았다.
2. **G100-05 잔여 작업부터**: 현재 의존성 ZIP의 고정 배포/재사용 방식을 확정하고 archive SHA를 manifest에 연결한다. `FfmpegToolchain`, `fetch-ffmpeg.ps1`, `verify-ffmpeg.ps1`, App csproj와 `package.ps1`을 같은 신뢰 manifest 기준으로 전환한다. 대응 소스·고지의 실제 앱 ZIP 포함도 연결한다. 임의 바이너리 해시 자동 허용 금지.
3. G100-06에서 fixture용 full 도구를 별도로 고정하고 실제 변환/추정/취소/검증 테스트를 minimal로 실행한다. 배포에서는 묶인 경로만 사용하며 누락·변조 시 개발 도구로 fallback하지 않게 검증한다. 필요한 필터가 없다는 이유로 테스트를 skip하지 않는다.
4. 같은 캡처 코드/품질로 B→C 측정(준비 실행+3회), 넓은 품질·타임라인 비교, 30초 고변화/60초 Soak/20회 반복 및 자원 정리 검증을 수행한다. G100-07 저장 진행 연결, G100-08 실제 ZIP/CI/문서 순서로 이어 간다.
5. 마지막에 새 후보 커밋·실제 ZIP 해시와 미실행 게임/GPU/장애 항목을 연결한다. 미검증 하드웨어 항목은 미완료로 남긴다. **태그 생성·Release 공개는 하지 않는다.**

## 체크박스 근거와 미완료 범위

체크된 작업은 구현과 해당 자동/실측 근거를 확인한 항목이다. 해당 Goal 전체의 정식 출시 완료를 뜻하지 않는다. G100-00~04 근거는 캡처 변경 `880360d` 및 A/B 실행 기록, 추가 GIF 종료 경계 회귀는 `a4f5e7b`이다. G100-05/06의 manifest·runtime·fixture 분리·패키지 진단·측정 도구는 `cd1d9a1`, G100-07 진행/취소/다국어는 `2cfcb9a`이다. 자동 테스트 근거는 rc-validation-01의 build/tests/soak 로그, 실제 ZIP 결과는 verified-artifact의 manifest와 smoke 결과를 따른다.

전체 GPU/DPI/커서 조합, 게임 포커스·frame-time, 물리 장치 제거·실제 디스크 full 및 clean Windows는 미실행이다. 실제 파일 권한 거부는 encoder 수준에서 추가 검증했으며 interactive Recovery는 미실행이다. staging ring/query 항목은 실측상 이득이 입증되지 않아 미채택이며 단일 슬롯 동기 Map을 유지한다. 필수 게임 성능 판정 및 최종 하드웨어 매트릭스를 통과한 것으로 해석하지 않는다. G100-08 워크플로 체크는 구현/로컬 경로 검증 기준이며 hosted CI/실제 공개는 미실행이다. 최종 clean commit 검증은 `artifacts/verification/v1.0.0/rc-validation-final/verified-artifact/validation.json` 생성 후 그 실제 결과로 판단한다. 이 경로는 Release 경고/오류 0, Core 136/통합 132/Soak 1, 실제 앱 smoke 4개 시나리오를 통과했다. 이 결과를 적은 후속 문서 커밋은 검증된 앱 후보 커밋을 바꾸지 않는다.
## 1. Codex 실행 계약

핵심 작업은 두 가지다. 첫째는 DXGI readback/capture pipeline 최적화, 둘째는 전용 minimal FFmpeg/ffprobe 배포다. 저장 상태 안내, 실패 처리, 회귀 테스트와 릴리스 검증은 이 두 작업의 정식 출시 조건이다.

- 시작 시 현재 브랜치, 미커밋 변경, v0.3.1 완료 여부를 확인한다. 이미 구현된 기능을 덮어쓰지 않는다.
- 실행 순서: `G100-00 → G100-01 → G100-02 → G100-03 → G100-04 → G100-05 → G100-06 → G100-07 → G100-08`.
- 캡처 최적화는 기존 FFmpeg를 고정한 상태에서 먼저 검증한다. minimal FFmpeg 전환은 별도 변경으로 진행한다.
- 각 Goal의 체크박스에는 실제 구현/검증 근거를 남긴다. 계측값, 통과 결과, 장비별 호환성, 배포 크기를 추정으로 채우지 않는다.
- 자동화 가능한 일은 계속 진행하되, Windows/GPU 실측이 불가능하면 그 검증과 정식 출시만 미완료로 남긴다. WARP/합성 테스트를 실제 게임 테스트로 표현하지 않는다.
- 태그 push, GitHub Release 공개, 서버/계정/권한 변경은 별도 승인 없이 수행하지 않는다. 계획 추가와 릴리스 공개는 다른 작업이다.

## 2. 제품 범위와 절대 보존 조건

### 유지할 사용자 경험

`영역 조절 → 녹화 → 중단 및 저장 → 같은 설정으로 재녹화`를 유지한다. GIF/WebP, 기존 해상도/FPS, 자동 종료, 시작 지연, 커서 옵션, 30 MB 경고, 영역 복원, 클립보드, HDR→SDR, 다국어를 보존한다.

### 이번 버전에 넣지 않을 것

창 스냅, 자동 FPS/해상도 선택 UI, 60 FPS, WGC 전환, 편집/트리밍, MP4/오디오, GPU 하드웨어 영상 코덱 도입, 클라우드 업로드, 계정, 파일 라이브러리, 자동 업데이트, 프레임워크 교체, NativeAOT 전환은 범위 밖이다. 게임 프로세스 후킹/주입이나 보호 콘텐츠 우회도 하지 않는다.

### 정확성/자원 제약

- 사용자 선택 해상도, FPS, 화질을 조용히 낮추어 성능 향상으로 보고하지 않는다.
- UI 캡처 제외, HDR 톤매핑, 회전/DPI 처리, 무한 반복, 재생 시간 검증을 제거하지 않는다.
- 프레임/샘플/진단 큐는 상한을 둔다. 큐 개수뿐 아니라 해상도에 따른 총 메모리 예산을 명시한다.
- GIF/WebP 최종 파일은 검증 후 같은 디렉터리에서 partial→최종 이름으로 확정한다. 기존 사용자 파일은 덮어쓰지 않는다.
- `30 MB = 30,000,000 bytes`를 유지한다. 8초·30 MB 조건은 기존 지정 fixture의 회귀 기준이지 모든 게임 화면에 대한 보장이 아니다.
- .NET self-contained portable ZIP과 `SimpleCapGIF.exe + resources` 구조를 유지한다. 사용자에게 별도 런타임/FFmpeg 설치를 요구하지 않는다.

## 3. 기준 코드와 읽을 파일

현재 파이프라인은 DXGI → GPU crop/scale/HDR 처리 → staging readback → BGRA/커서/추정 샘플 → FFmpeg stdin → FFV1 MKV → GIF/WebP 변환 → 검증이다. 즉시 Map은 병목 후보이며, 실측된 최대 병목으로 단정하지 않는다.

우선 확인할 구현:

| 경로 | 검토 목적 |
|---|---|
| `src/SimpleCapGIF.Windows/Capture/DxgiFrameSource.cs` | 즉시 Map, GPU/CPU 복사, DXGI 수명 |
| `src/SimpleCapGIF.Windows/Capture/DxgiCaptureSession.cs` | 스케줄링, 파이프 쓰기, 중단/실패 |
| `src/SimpleCapGIF.Windows/Capture/CursorCompositor.cs` | 매 프레임 비트맵 변환, 커서 중복 합성 |
| `src/SimpleCapGIF.Windows/Capture/CapturePerformanceMonitor.cs` | 성능 경고/중단 정책 |
| `src/SimpleCapGIF.Windows/Encoding/FfmpegSampleEstimator.cs` | 캡처 경로의 축소/복사와 추정 프로세스 |
| `src/SimpleCapGIF.Windows/Encoding/FfmpegAnimationEncoder.cs` | 최종 인코딩과 시간 보정 |
| `src/SimpleCapGIF.Windows/Encoding/AnimationFileVerifier.cs` | GIF ffprobe 검증, WebP 구조 검증 |
| `src/SimpleCapGIF.Windows/Encoding/FfmpegToolchain.cs` | 버전/해시/도구 탐색 |
| `src/SimpleCapGIF.Windows/Storage/SessionStorage.cs` | 실패 시 보존과 임시 파일 정리 |
| `src/SimpleCapGIF.App/MainWindow.xaml.cs` | 명령 직렬화, 완료/실패 UI |
| `tests/SimpleCapGIF.IntegrationTests` | 합성/수명/타임라인/오류 시험 |
| `scripts/fetch-ffmpeg.ps1`, `verify-ffmpeg.ps1`, `package.ps1` | 최소 빌드 전환과 패키징 |
| `.github/workflows/build.yml`, `release.yml`, `soak.yml` | 검증과 공개 순서 |

[개발 안내](../DEVELOPMENT.md), [아키텍처](architecture.md), [설계 결정](decisions.md), [수동 테스트](manual-test-checklist.md)도 읽는다. 파일명/구조가 v0.3.1에서 달라졌다면 대응 경로를 찾아 기록한다.

## G100-00 — 기준선과 비교 실험 고정

### 작업

- [ ] v0.3.1의 영역 복원, 즉시 재녹화, 설정 마이그레이션, 단축키와 CI 보완이 완료되었는지 확인한다.
- [x] 기존 테스트, 60초 soak, 실제 패키지를 실행해 기준 커밋과 FFmpeg 해시를 기록한다.
- [ ] 고정된 합성 화면, 스크롤/UI, 빠른 장면 전환, 게임 내 재현 가능한 구간을 구분한다. 재배포 권한이 없는 게임/영상 파일을 저장소에 추가하지 않는다.
- [ ] 같은 장비·전원 모드·해상도·주사율·HDR·GPU 드라이버·앱 설정으로 전후 비교한다. 준비 실행 후 최소 3회 측정하고 편차를 기록한다.
- [x] 구현 전에 `docs/performance-baseline.md` 같은 별도 결과 문서를 만들거나 동등한 검토 산출물을 정한다. 원본 측정 자료는 artifacts에 두고 경로/해시를 기록한다.

### 단계별 비교

| 단계 | 캡처 코드 | 도구 |
|---|---|---|
| A | 검증된 v0.3.1 | 기존 고정 FFmpeg/ffprobe |
| B | 최적화된 파이프라인 | A와 동일한 도구 |
| C | B와 동일한 코드 | minimal FFmpeg/ffprobe |

A→B는 캡처 개선, B→C는 도구 교체 영향을 분리한다. 소스 버전/코덱 품질 변경과 최적화를 한꺼번에 비교하지 않는다.

### 완료 조건

측정 방법과 비교 설정이 재현 가능하다. 속도/용량 감소 목표를 첫 측정 없이 확정하거나 이미 달성한 것으로 기록하지 않는다.

## G100-01 — 구간별 성능 계측

### 수집 항목

- 프레임 획득, GPU 명령 제출, Map 대기/CPU 복사, 커서 합성, 샘플 생성, 파이프 쓰기, 임시 파일 finalization, 최종 인코딩, 파일 검증 시간.
- 목표 FPS, 실제 기록 FPS, 새 데스크톱 프레임 수, 중복/누락/드롭 수, 프레임 나이와 시간 간격, 큐 점유 최대치.
- 앱과 각 FFmpeg/ffprobe 자식 프로세스의 CPU, private bytes/RSS 등 사용 가능한 메모리 지표, 임시 파일 쓰기량, 디스크 여유.
- 녹화 시작 요청→첫 유효 프레임, 중단 요청→프레임 공급 종료, 중단 요청→최종 파일 사용 가능 시간.
- 실제 게임의 녹화 전/중 frame-time 중앙값과 p95/p99, 가능하면 1% low. 다른 측정 도구를 쓰면 이름/설정을 기록한다.

### 구현 조건

- [x] 진단은 개발/명시적 진단 모드로 제공하고 사용자 UI에 새 대시보드를 추가하지 않는다. 화면 내용이나 사용자 식별 정보를 외부로 전송하지 않는다.
- [x] 매 프레임 로그 문자열/파일 쓰기 대신 메모리 집계 후 세션 종료 시 요약한다. 상세 이벤트도 bounded로 제한한다.
- [x] CPU에서 GPU 호출을 둘러싼 시간과 실제 GPU 실행 시간을 구분한다. 비동기 제출 시간을 GPU 작업 완료 시간으로 보고하지 않는다.
- [x] 예측 샘플/커서 on-off 비교를 진단 실험으로 제공한다. 최종 사용자 옵션 기본값은 바꾸지 않는다.
- [x] 자체 큐가 bounded여도 외부 FFmpeg 내부 메모리는 별도 측정한다. GIF 팔레트 필터의 긴 입력 처리도 포함한다.
- [x] 계측 모드 자체의 오버헤드를 확인하고 성능 비교에서 동일하게 적용한다.

### 완료 조건

실제 병목의 비중과 측정 한계를 설명할 수 있다. 단순히 FPS 경고가 줄었다는 이유만으로 최적화 성공으로 처리하지 않는다.

## G100-02 — 저위험 비용 절감과 커서 정확성

### 작업

- [x] 측정된 불필요한 할당/복사부터 줄인다. pool을 사용할 경우 반환 시점과 최대 보유량을 명시한다.
- [ ] 커서 비트맵을 캐시하되 모양, 크기, DPI, 애니메이션/동일 핸들 내용 변경을 올바르게 무효화한다. 핸들 값 하나만 영구 캐시 키로 쓰지 않는다.
- [x] 커서 없는 원본 데스크톱 버퍼와 출력 합성 버퍼의 역할을 분리한다. 새 DXGI 이미지가 없을 때 이전 합성 결과에 커서를 반복해 누적하지 않는다.
- [ ] DXGI 포인터 메타데이터를 확인해 이미 그려진 커서를 다시 합성하지 않는다. 하드웨어/소프트웨어 커서, monochrome/masked shape, hotspot, 회전/축소를 시험한다.
- [x] `IncludeCursor=false`는 앱의 추가 합성을 끄는 계약이다. 게임이 자체 렌더링한 커서까지 항상 제거한다고 약속하지 않는다.
- [x] 예상 용량 샘플의 축소와 snapshot 비용을 계측하고 필요한 경우 bounded 작업 경로로 옮긴다. 캡처 스레드에서 무거운 작업을 기다리지 않는다.
- [x] 과부하 시 추정 빈도를 줄일 수 있지만 마지막 추정값/초기 보수적 값과 경고 정책을 유지한다. 실패한 추정 샘플이 녹화를 중단시키면 안 된다.
- [x] 추정용 첫 프레임 비용 보정, 정지 화면 추정, 실제 결과 기반 calibration의 기존 테스트를 유지한다.

### 완료 조건

정지 화면에서 커서 이동/정지/숨김을 반복해도 잔상이나 alpha 누적이 없고, 출력 크기·화질을 바꾸지 않은 전후 비용 비교가 있다. 성능 개선이 없는 복잡한 캐시는 제거한다.

## G100-03 — readback/캡처 파이프라인과 시간 계약

### 설계 원칙

staging texture 링 2~3개와 작은 bounded 프레임 큐는 후보이며 의무 구조가 아니다. Map 대기가 의미 있는 병목으로 측정될 때 채택한다. 효과가 없으면 더 단순한 경로를 유지하고 근거를 기록한다. 목표는 링 도입이 아니라 검증된 병목 완화다.

### GPU 및 버퍼 수명

- [x] DXGI/D3D11 immediate context 작업의 소유 경로를 정한다. 동일 context에 동시에 접근하지 않는다.
- [x] 기존 `Task.Factory.StartNew(... LongRunning).Unwrap()`만으로 await 이후에도 전용 OS 스레드가 유지된다고 가정하지 않는다. 전용 worker 또는 검증 가능한 직렬 실행 방식을 사용한다.
- [ ] staging 슬롯에 frame ID, 취득 시간, 완료/사용 중 상태를 둔다. GPU copy가 끝나기 전에 Map/재사용하지 않는다.
- [ ] `DO_NOT_WAIT`/완료 query 등은 선택한 API에 맞게 검증한다. 아직 준비되지 않은 결과를 오류 프레임으로 쓰거나 무제한 busy-spin하지 않는다.
- [x] producer→writer 사이에서는 버퍼 소유권을 이전한다. 비동기 WriteAsync 완료 전에 재사용/반환/수정하지 않는다.
- [ ] RowPitch, 마지막 행, 홀수 크기 정책, HDR·회전·DPI·커서 처리를 유지한다.
- [ ] 정상 중단 시 stop 시점 이전의 유효한 in-flight 작업을 제한된 범위에서 정리한다. 취소/오류에서도 COM 자원, 버퍼와 자식 프로세스가 남지 않게 한다.

### 타임라인 계약

현재 전체 길이에 비례한 `setpts` 보정만으로 불규칙한 드롭의 순간 타이밍까지 해결된다고 가정하지 않는다.

- [x] 단조 증가 시간원과 세션 시작/stop 기준점을 정의하고, 프레임 취득 시간과 기록 시간을 구분해 보관한다.
- [x] 기존 rawvideo 파이프는 프레임마다 별도 PTS를 전달하지 않는다는 제약을 반영한다. 정해진 출력 시간격자에 재샘플링하는 방법 또는 타임스탬프 sidecar를 이용한 후처리 등 실행 가능한 방법을 선택해 결정 문서에 남긴다.
- [x] 늦은 프레임, 큐 포화, 중복 프레임, 누락 프레임, 첫/마지막 프레임의 정책을 명시한다. 기록된 프레임을 몰래 버리고 전체 영상을 늘이는 방식만으로 완료하지 않는다.
- [x] FFmpeg writer가 지속적으로 느릴 때 무한 큐/무한 catch-up으로 해결하지 않는다. 기존 경고와 심각한 과부하의 안전 중단 정책을 유지하며 G100-04의 부분 저장으로 연결한다.
- [x] 출력 FPS, 화질, 해상도를 사용자 동의 없이 낮추지 않는다. 동일 장면 프레임의 정상적인 중복과 성능 손실을 계측에서 구분한다.
- [x] GIF/WebP 시간 단위와 마지막 프레임 길이를 고려해 검증한다. 기존 타임라인 허용오차를 임의로 느슨하게 만들지 않는다.

### 완료 조건

- [x] 규칙적/불규칙적 지연, 짧은 stall, 심각한 stall, 즉시 stop/cancel을 주입하는 결정적 테스트가 있다.
- [x] 화면에 시각적 시간표/프레임 ID가 있는 fixture로 총 길이뿐 아니라 중간 사건의 시점도 검사한다.
- [x] 실제 stop 시점 이후의 장면이 결과에 끼어들지 않는다. 큐 배출 시간이 영상 길이에 추가되지 않는다.
- [ ] 성능과 메모리 상한을 기존 도구를 사용한 A→B 비교로 입증한다.

## G100-04 — 사용자 취소와 시스템 실패 분리

### 결과 정책

| 종료 이유 | 정책 |
|---|---|
| 정상 stop/자동 종료 | in-flight 정리, 임시 영상 마무리, 최종 인코딩/검증/저장 |
| 사용자의 명시적 취소 | 저장하지 않고 해당 세션 정리; 이전 성공 파일 유지 |
| 캡처 장치 변경/획득 실패/심각한 성능 저하 | 추가 캡처 중단; 기존 기록이 유효하면 제한된 시간 안에 마무리하고 부분 저장 시도 |
| FFmpeg 비정상 종료/손상된 임시 영상 | 유효성 확인 없이 성공으로 표시하지 않음 |
| 최종 저장 폴더 문제 | 녹화 임시 데이터가 유효하면 제한된 재시도 또는 다른 폴더 저장 제공 |

### 작업

- [x] 종료 이유와 저장 결과를 타입/상태로 구분한다. 모든 예외를 사용자 Cancel 경로로 보내지 않는다.
- [ ] 캡처 실패 감시, Stop, Cancel, 창 종료가 경쟁해도 정리/인코딩이 한 번만 일어나게 한다.
- [x] 캡처 오류를 받자마자 FFV1 프로세스를 무조건 kill하지 말고, 정상 EOF/finalization이 가능한 경로와 timeout 후 강제 종료를 구분한다.
- [x] 임시 저장 드라이브와 최종 저장 드라이브를 각각 검사한다. 디스크가 가득 찬 상태에서 복구가 항상 성공한다고 보장하지 않는다.
- [x] 성공 파일과 복구 가능한 현재 세션을 무조건 삭제하지 않는다. 보존한 임시 데이터의 위치, 만료/용량 상한, 명시적 취소 시 삭제 정책을 정한다.
- [x] 자동 정리는 활성 세션이나 다른 프로세스의 세션을 삭제하지 않는다. 회수 불가능한 데이터는 실패 이유를 기록한 후 정책대로 정리한다.
- [x] 복구 UI는 현재 세션의 짧은 상태/재시도 액션으로 한정한다. 기록 목록/복구 관리자 창으로 확장하지 않는다.
- [x] 부분 저장 성공은 실제 저장된 길이와 중단 이유를 알린다. 정상 완주한 녹화처럼 표시하지 않는다.

### 완료 조건

장치 변경, 파이프 오류, 디스크 부족, 최종 파일 잠금, 접근 거부, 취소 경합 테스트에서 삭제/성공/실패의 의미가 일관된다. 유효한 결과만 최종 파일로 확정되고, 자식 프로세스와 active 임시 세션이 누적되지 않는다.

## G100-05 — 전용 minimal FFmpeg/ffprobe 빌드

### 빌드 정책

**ffprobe는 제거하지 않는다.** GIF 검증기를 새로 만드는 작업도 하지 않는다. 최소화 대상은 사용하지 않는 구성요소이며, 필요한 검증 기능이 아니다.

- [x] 먼저 기존 FFmpeg/libwebp 소스와 빌드 옵션을 확인하고 가능한 한 같은 소스 버전으로 최소화한다. 원본 소스를 확보할 수 없으면 명시적으로 기록하고 검증된 대체 버전을 별도 변경으로 취급한다.
- [x] FFmpeg/libwebp 및 의존성의 소스 commit/archive hash, compiler/toolchain, configure 옵션, 패치와 출력 해시를 단일 manifest에서 관리한다. 실행 파일을 만들어 보고 해시를 허용하는 식의 런타임 우회는 금지한다.
- [x] 빌드 스크립트/컨테이너 등으로 재현 절차를 제공한다. 비트 단위 재현까지 검증하지 않았으면 동일 비트 결과를 보장한다고 표현하지 않는다.
- [x] GPL/nonfree/x264/x265 등 기존 금지 정책을 유지하고 실제 링크 의존성과 라이선스를 확인한다. 플랫폼 특화 CPU 명령을 무심코 필수화하지 않는다.
- [x] 앱 빌드마다 FFmpeg를 전부 재컴파일하지 않는다. 고정된 manifest/hash의 의존성 산출물을 재사용하고 필요 시 소스로 재생성할 수 있게 한다.
- [x] 배포 바이너리에 대응하는 소스, 패치, 빌드 방법, 라이선스/저작권 고지를 제공한다. 상위 프로젝트 홈페이지 링크만으로 대응 소스 제공을 대체하지 않는다.

### 최소 기능 목록의 출발점

아래는 allowlist 설계의 출발점이지 검증된 configure 명령이 아니다. 실제 pinned 버전의 의존성 해석과 모든 런타임 명령을 통해 확정한다.

| 구분 | 필요한 경로 |
|---|---|
| 실행 파일 | `ffmpeg`, `ffprobe`와 ffprobe JSON 출력 |
| 임시 영상 | raw BGRA 입력, FFV1 encode/decode, Matroska mux/demux |
| GIF | GIF encode/decode 및 mux/demux, 프레임/길이 검증 |
| WebP | `libwebp_anim`과 WebP mux, 현재 RIFF/타임라인 검증과 normalization |
| 필터 | split, palettegen, paletteuse, settb, setpts, 필요한 format/scale/픽셀 변환 |
| 프로토콜 | file, pipe |
| 기반 라이브러리 | 위 경로에 필요한 avcodec/avformat/avfilter/avutil/swscale 등 실제 의존성 |

- [x] 자동 삽입되는 포맷/스케일 변환도 시험한다. 인코더 이름이 존재한다는 검사만으로 완료하지 않는다.
- [x] 작은 raw 프레임→FFV1→GIF/WebP→검증과 정지 WebP normalization을 실제 명령으로 smoke test한다.
- [x] v0.3.1과 같은 GIF/WebP 품질 설정을 유지한다. 손실 출력은 무조건 byte-identical을 요구하지 말고 타임라인/시각적 품질/크기를 비교한다. 무손실 중간 영상은 디코딩 픽셀 동일성을 검사한다.
- [x] `FfmpegToolchain`, fetch/verify/package 스크립트, csproj 빌드 훅이 같은 신뢰된 manifest/hash를 사용하도록 맞춘다.

### 배포 크기 완료 조건

v0.3.0 ZIP의 조사값은 164,722,577 bytes다. 실제 성능 비교는 완료된 v0.3.1 패키지를 새 기준으로 삼는다. exe, ffmpeg, ffprobe, docs, ZIP 전체와 압축 해제 크기를 각각 기록한다. 첫 최소 빌드 후 감소 목표를 수치화하고 실제 감소를 확인한다. 검증 제거, 외부 설치 요구, 품질 하락으로 줄인 크기는 이 Goal의 성공으로 인정하지 않는다.

## G100-06 — 테스트 도구와 배포 도구 분리

기준 통합 테스트는 lavfi/testsrc2/color/smptebars/geq 등으로 입력을 만들고 정지 WebP 생성에 libwebp를 사용한다. 실패/취소 테스트의 null 출력 등도 조사한다. 최소 빌드에서 이 기능을 없애고 관련 테스트를 skip하는 것은 금지한다.

- [x] fixture 생성용 버전 고정 도구와 앱이 사용하는 runtime 도구를 별도로 식별한다. 또는 C# raw frame 생성/고정 fixture로 바꾼다.
- [x] GIF/WebP 실제 변환, 용량 추정, 취소/프로세스 수명, 최종 검증은 배포 minimal 바이너리로 실행한다.
- [x] GIF 테스트뿐 아니라 정지/고변화 WebP, 단일 프레임 병합, 홀수 영역/회전 처리, 시간 보정도 검사한다.
- [x] 필요하면 테스트 전용 독립 decoder로 WebP 픽셀 재생을 확인한다. RIFF 구조 검사만으로 모든 시각적 오류를 검증했다고 표현하지 않는다.
- [x] 실제 ZIP을 별도 경로에 풀고 repository 밖 CWD에서 실행한다. `SIMPLECAPGIF_FFMPEG_ROOT`, 개발 의존성, PATH의 다른 FFmpeg가 없어도 동작해야 한다.
- [x] 배포 실행에서는 묶인 runtime 경로/해시를 확인한다. 바이너리를 지우거나 변조한 시험은 실패해야 하며 개발 폴더의 도구로 조용히 fallback하면 안 된다.
- [x] 테스트용 범용 FFmpeg는 사용자 ZIP에 포함하지 않는다. 최소 도구에 필요한 fixture 생성 기능을 다시 전부 넣지 않는다.
- [x] 기본 8초 fixture, 30초 고변화 fixture, 기존 60초 soak 및 반복 녹화에서 앱과 자식 프로세스의 메모리/핸들/임시 디스크 사용을 확인한다.

### 완료 조건

성공한 테스트가 실제 배포 도구를 실행했다는 경로/manifest 증거가 있다. 필터 누락 때문에 주요 테스트를 제외하지 않았고, 기존 검증 계약이 유지된다.

## G100-07 — 저장 진행 상태 연결

- [x] 기존 툴바에서 `변환 중 → 파일 확인 중 → 저장 완료`를 구분한다. 새 편집/진행 창을 만들지 않는다.
- [x] `EncodeProgress`를 실제 UI에 연결하고 FFmpeg stdout/stderr를 동시에 소비한다.
- [x] 필요 시 `-progress pipe:1`을 사용한다. 진행 정보가 부정확한 팔레트 준비/최종 마무리 구간은 단계 표시를 사용하고 가짜 퍼센트를 만들지 않는다.
- [x] 검증 및 최종 rename 전에는 100% 저장 성공을 표시하거나 파일을 복사하지 않는다.
- [ ] 안내가 게임 포커스를 가져오지 않게 한다. 기존 캡처 제외와 9개 언어/접근성 레이블을 유지한다.
- [x] Encoding 중 새 녹화를 예약하지 않는다. 완료 후 즉시 재녹화와 이전 세션 콜백 무효화는 v0.3.1 계약을 유지한다.
- [x] 마무리/검증이 멈춘 경우도 timeout/취소 정책에 따라 종료할 수 있게 한다. 실제 slow encode를 근거 없이 실패로 처리하지 않는다.

### 완료 조건

진행 표시가 없어 멈춘 것처럼 보이는 구간을 줄이되 정확하지 않은 성공 상태는 없다. 실패/취소와 진행 콜백이 경쟁해도 성공 문구로 되돌아가지 않는다.

## G100-08 — 정식 출시 검증과 문서

### CI 및 릴리스 연결

- [x] build/test/package를 재사용 가능한 경로로 묶고, release 작업이 동일 커밋 검증 성공에 의존하도록 한다.
- [x] `검증 → 패키징 → 압축 해제한 runtime smoke test → SHA-256/manifest 확인 → 승인된 공개` 순서를 강제한다.
- [x] 검증한 ZIP과 공개할 ZIP이 동일한 artifact/hash인지 확인한다. 테스트 후 새로 빌드한 파일을 검증 없이 공개하지 않는다.
- [x] 버전/태그/파일명 일치를 검사하고 아티팩트 누락은 실패 처리한다. v0.3.1에서 고친 동적 경로를 유지한다.
- [x] `1.0.0-rc.1` 같은 사전 릴리스의 패키지 버전과 숫자형 assembly/file 버전을 구분한다. RC는 prerelease이며 stable latest로 표시하지 않는다.
- [ ] 실제 게임/GPU 수동 검증은 해당 커밋과 패키지 hash에 연결한다. hosted CI만으로 미검증 하드웨어 항목을 통과 처리하지 않는다.
- [x] 변경된 성능·시간·메모리·배포 크기, 제한사항을 README/DEVELOPMENT/architecture/decisions/manual checklist에 반영한다.
- [x] 대응 소스와 고지를 확인하고, 실제 패키지에 필요한 runtime/legal 자료와 사용자 문서만 포함한다.

### 필수 테스트 매트릭스

| 축 | 최소 확인 범위 |
|---|---|
| 기본 출력 | GIF 800×450/10 FPS, WebP 800×450/15 FPS, 각 8초 |
| 높은 부하 | 1280×720/30 FPS와 장비가 허용하는 Original, 8초/30초 |
| 화면 내용 | 정지 UI, 스크롤, 빠른 영상 전환, 재현 가능한 게임 장면 |
| 길이/수명 | 즉시 stop, 1초, 8초, 30초, 60초 soak, 20회 이상 반복 |
| 시간 정확성 | 일정 지연, 불규칙 지연, stall, 마지막 프레임과 stop 경계 |
| 표시 환경 | SDR/HDR, 100%/150%/200% DPI, 회전, 음수 모니터 좌표 |
| 게임 환경 | 창/테두리 없는 전체 화면, 실제 독점 전체 화면은 사용 가능한 게임에서 별도 확인 |
| 장비 | 최소 내장 GPU 1종과 외장 GPU 1종의 실측; 미확보 장비는 미검증 표시 |
| 입력/커서 | 표시/숨김, 이동, shape 변경, 게임 자체 커서, 단축키 충돌 |
| 장애 | 장치 변경, 파이프 오류, 디스크 부족, 파일 잠금, 취소/stop 경합 |
| 배포 | 깨끗한 Windows 환경, repo 밖 실행, runtime 변조/누락, 구버전 설정 |

### 성능 판정 기준

기준선 수집 후 병목별 목표를 먼저 기록한다. 아래는 출시 판정 원칙이며 달성한 실측값이 아니다.

- 지정 기본 profile에서 기능/화질/시간 회귀가 없어야 한다.
- 병목이 확인된 대표 게임 시나리오에서 개선이 반복 측정 편차를 넘어야 한다. 효과가 없으면 구조 복잡화만으로 최적화 완료 처리하지 않는다.
- 개선 항목과 함께 악화 항목도 공개한다. 게임 frame-time, stop→저장 시간, 장시간 메모리를 희생하고 캡처 FPS만 높이지 않는다.
- 세션별 자원이 정리되고 큐/프로세스/임시 파일이 무제한 증가하지 않아야 한다. ffmpeg 내부 메모리도 포함한다.
- 타임라인 허용오차, 출력 품질과 패키지 기능은 기존 검증을 통과해야 한다.
- 배포 크기 감소는 전체 ZIP과 runtime 구성별 실제 수치로 확인한다.

## 4. 검증 명령과 산출물

현재 표준 명령을 출발점으로 사용한다. fixture/runtime 도구 분리 후 필요한 옵션은 DEVELOPMENT에 문서화하고, 테스트 개수를 줄여 성공시키지 않는다.

```powershell
./scripts/verify-text-format.ps1
dotnet restore SimpleCapGIF.sln
dotnet build SimpleCapGIF.sln -c Release --no-restore
dotnet test SimpleCapGIF.sln -c Release --no-build --filter "Category!=Soak"
dotnet test tests/SimpleCapGIF.IntegrationTests/SimpleCapGIF.IntegrationTests.csproj -c Release --no-build --filter "Category=Soak"
./scripts/package.ps1
```

필수 산출물:

- [x] Goal별 구현/검증 기록과 관련 커밋.
- [x] A/B/C 성능 결과, 환경, 원본 로그 경로/해시 및 알려진 한계.
- [x] 큐/버퍼 소유권, 시간격자/드롭, 실패 시 보존 정책의 설계 기록.
- [x] minimal FFmpeg/ffprobe manifest, 소스/패치/빌드 방법과 고지.
- [x] 실제 배포 ZIP 테스트 결과, 구성별 크기와 ZIP SHA-256.
- [x] RC 수동 검증표와 정식 출시에서 남아 있는 차단 사항.

## 5. 완료 정의와 최종 보고

모든 핵심 Goal의 구현과 자동 검증, 실제 게임/GPU 수동 검증, 배포 패키지 검증이 갖춰져야 1.0.0 출시 준비 완료다. 미검증 장비를 지원한다고 새로 주장하지 않고, 광범위한 호환성을 보장하지 않는다.

```text
v0.3.1 기준 커밋 / 최종 후보 커밋:
Goal별 완료·미완료·근거:
A→B 캡처 변경과 실측:
B→C minimal FFmpeg 변경과 실측:
타임라인/커서/HDR/실패 처리 회귀 결과:
자동 테스트 및 실제 ZIP 테스트:
장비별 게임/GPU 수동 검증 / 미실행 항목:
전체·구성별 배포 크기와 ZIP/manifest hash:
알려진 제한, 롤백할 변경, 출시 차단 사항:
태그·Release 공개 여부: 미수행 또는 별도 승인 근거
```

## 6. 기술 참고 자료

API 동작과 배포 의무는 실제 구현에 사용하는 버전의 공식 문서와 함께 재확인한다. 아래 링크는 설계 근거이며 성능 향상의 증거가 아니다.

- [Microsoft: D3D11 multithreading](https://learn.microsoft.com/en-us/windows/win32/direct3d11/overviews-direct3d-11-render-multi-thread-intro) — context 동시 접근과 DXGI 작업 소유권.
- [Microsoft: ID3D11DeviceContext::Map](https://learn.microsoft.com/en-us/windows/win32/api/d3d11/nf-d3d11-id3d11devicecontext-map) — readback 대기/Map 옵션.
- [Microsoft: Desktop Duplication](https://learn.microsoft.com/en-us/windows/win32/direct3ddxgi/desktop-dup-api) — 회전과 포인터 메타데이터. 기존 HDR용 DuplicateOutput1 경로를 이 문서의 구형 BGRA 설명만으로 제거하지 않는다.
- [FFmpeg CLI](https://ffmpeg.org/ffmpeg.html), [Filters](https://ffmpeg.org/ffmpeg-filters.html) — 진행 출력과 실제 필터 의존성.
- [FFmpeg legal guidance](https://ffmpeg.org/legal.html) — 대응 소스, 빌드 옵션, 고지. 라이선스 준수 여부는 실제 배포 구성으로 확인한다.
