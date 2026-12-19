# 스크린 타임 다듬기 + 자동 채우기 Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** 스크린 타임 화면의 글씨·간격을 실제 iOS 측정값에 맞추고, 기록 없는 날을 하루 8~15분 무작위 기록으로 자동 채운다.

**Architecture:** 단일 파일 웹앱 `ios-settings/index.html` 안의 스크린 타임 모듈에 `autoFill()`을 추가해 로드 시 실행·저장하고, CSS 값만 조정한다. 배포본 `settings-single.html`은 기존 빌드 스크립트(아이콘 base64 삽입)로 다시 만든다.

**Tech Stack:** 바닐라 HTML/CSS/JS, 검증은 Node + Playwright(헤드리스 Chromium) 스크립트.

**Spec:** `docs/superpowers/specs/2026-12-19-screen-time-polish-design.md`

## Global Constraints
- 하루 채우기 양: 8~15분(480~900초), 앱: 카카오톡(최다)·쿠팡(5)·N+스토어(21)·생산성 2~3개(토스 19, 카카오페이 24, 네이버페이 23, 카카오뱅크 22, Claude 7)
- 깨우기 5~15번, 알림 10~25개(카카오톡이 절반 이상)
- 대상: 마지막 기록 다음 날 ~ 오늘, 사용·깨우기·알림이 모두 0인 날만. 오늘은 하루 전체 양.
- 직접 입력한 날 절대 덮어쓰지 않음. 날짜 시드 고정 + 저장.
- 크기: 캡션 15px, 큰 숫자 32px, 카테고리 15px, 눈금 12px, 업데이트 문구 13px(다음 제목까지 36px), 앱 행 52px, 사용시간 라벨 13px, 부제 행 62px, 주/일 버튼 30px, 일반 하위 화면 상단 +24px(활동 화면 제외)

## Review Focus
1. 기존 기록이 하나도 없는 첫 실행 → 기본 데이터 다음 날(12/17)부터 오늘까지 채워져야 함.
2. 일부 앱만 기록된 날(사용자가 하나 입력) → 그날은 채우지 않아야 함.
3. 같은 날 두 번 열기 → 값이 같아야 함(저장된 값 재사용).
4. "자동 채우기" 끔 → 새로 채우지 않음(이미 채운 값은 유지).
5. 4주보다 오래 비어 있던 경우 → 최근 4주 범위만 채움(무한 루프 없음).

---

### Task 1: 자동 채우기

**Files:**
- Modify: `ios-settings/index.html` (스크린 타임 모듈: `defaultSD` 아래)
- Test: `/tmp/.../scratchpad/test_autofill.js` (Playwright, 저장소 밖 임시 스크립트)

**Interfaces:**
- Produces: `autoFill(): number` — 채운 날 수 반환. `S.sd.auto`(bool, 기본 true). `S.sd.filled`({날짜키:true}).
- Consumes: `wk(off,true)`, `setAppDay(w,id,di,sec,weights)`, `emptyStat()`, `dkey`, `weekStart`, `todayIdx`, `MAX_WEEKS`.

- [ ] **Step 1: 실패 테스트** — 시계를 2026-12-19 15:00로 두고 빈 저장소로 로드한 뒤:
  - 12/17·12/18·12/19 각각 `480 ≤ total ≤ 900`, `5 ≤ p ≤ 15`, `10 ≤ a ≤ 25`, 카카오톡 사용이 그날 최다
  - 12/16 total == 6시간 31분 그대로
  - 새로고침 후 같은 값
  - 12/18에 사용자가 쿠팡 60초만 입력된 저장소 → 12/18 total == 60
  - `S.sd.auto=false` 저장소 → 12/17 total == 0
- [ ] **Step 2:** 실행해 실패 확인 (`node test_autofill.js` → FAIL)
- [ ] **Step 3:** `autoFill()` 구현 — 날짜키 기반 시드 난수(mulberry32), 오늘부터 과거로 최대 `MAX_WEEKS*7`일 훑어 마지막 기록 이후 빈 날만 생성, 시간대 가중치 10~22시, 로드 시 호출 후 저장. 편집 화면에 "자동 채우기" 스위치 추가.
- [ ] **Step 4:** 테스트 통과 확인 (PASS)
- [ ] **Step 5:** 커밋

### Task 2: 크기 보정

**Files:**
- Modify: `ios-settings/index.html` (CSS)
- Test: `/tmp/.../scratchpad/test_sizes.js`

- [ ] **Step 1: 실패 테스트** — 계산된 스타일: `.cap2` 15px, `.big2` 32px, `.cats .cn` 15px, `.bc .yl` 12px, `.stamp2` 13px, `.row.app` 높이 52, `.ubar span` 13px, `.row.subrow` 높이 62, `.seg` 높이 30, 스크린 타임 메인 첫 제목 top이 기존보다 24px 아래
- [ ] **Step 2:** 실패 확인
- [ ] **Step 3:** CSS 값 수정
- [ ] **Step 4:** 통과 + 녹화 화면과 겹쳐 보기로 육안 확인
- [ ] **Step 5:** `settings-single.html` 재생성, 커밋, 푸시, 실제 사이트에서 두 테스트 재실행
