// 그래프 막대를 눌러 날짜 보기: node ios-settings/tests/test_tapdays.js
const { chromium } = require('playwright');
const path = require('path');
const URL = process.argv[2] || 'file://' + path.resolve(__dirname, '../index.html');
let fails=0; const check=(n,ok,i='')=>{ console.log(`${ok?'PASS':'FAIL'} ${n} ${i}`); if(!ok) fails++; };
(async()=>{
  const b=await chromium.launch();
  const p=await b.newPage({viewport:{width:390,height:844},hasTouch:true});
  const errs=[]; p.on('pageerror',e=>errs.push(e.message));
  await p.clock.setFixedTime(new Date('2026-12-16T17:15:00'));
  await p.goto(URL); await p.evaluate(()=>localStorage.clear()); await p.reload();
  const st=()=>p.evaluate(()=>{ const pg=document.querySelector('.page:last-child'); return {id:pg.dataset.id, mode:pg._mode||'week', dd:pg._dd, cap:(pg.querySelector('.stx .cap2')||{}).textContent}; });
  // 메인 스크린 타임 카드의 월요일 막대를 누르면 활동 화면이 일 모드(12/14)로 열림
  await p.evaluate(()=>push('screentime')); await p.waitForTimeout(700);
  await p.click('.page:last-child .stmain .bc .col[data-i="1"]'); await p.waitForTimeout(700);
  let s=await st(); check('메인 카드 월요일 → 활동 일 모드 12/14', s.id==='activity' && s.mode==='day' && s.dd===1, JSON.stringify(s));
  await p.click('.page:last-child .back'); await p.waitForTimeout(700);
  // 메인 카드의 막대 아닌 곳을 누르면 오늘(일 모드)
  await p.click('.page:last-child .stmain .cap2'); await p.waitForTimeout(700);
  s=await st(); check('메인 카드 빈 곳 → 오늘 일 모드', s.mode==='day' && s.dd===3, JSON.stringify(s));
  await p.click('.page:last-child .back'); await p.waitForTimeout(700);
  // "모두 보기" 줄은 주 모드
  await p.click('.page:last-child >> text="앱 및 웹사이트 활동 모두 보기"'); await p.waitForTimeout(700);
  s=await st(); check('"모두 보기" → 주 모드', s.mode==='week', JSON.stringify(s));
  // 주 모드에서 화요일 막대 → 일 모드 12/15
  await p.click('.page:last-child .stx .bc .col[data-i="2"]'); await p.waitForTimeout(300);
  s=await st(); check('주 모드 화요일 막대 → 일 모드 어제(12/15)', s.mode==='day' && s.dd===2 && /12월 15일/.test(s.cap), JSON.stringify(s));
  // 일 모드에서 일요일 막대 → 12/13
  await p.click('.page:last-child .stx .bc .col[data-i="0"]'); await p.waitForTimeout(300);
  s=await st(); check('일 모드 일요일 막대 → 12/13', s.mode==='day' && s.dd===0 && /12월 13일/.test(s.cap), JSON.stringify(s));
  // 아직 오지 않은 목요일은 눌러도 안 바뀜
  const fut=await p.$('.page:last-child .stx .bc .col[data-i="4"]');
  check('미래 요일은 누를 칸이 없음', !fut);
  // 화면 깨우기 그래프 막대도 같은 동작
  await p.click('.page:last-child .stx:nth-of-type(2) .bc .col[data-i="3"], .page:last-child .group.stx >> nth=1 >> .bc .col[data-i="3"]').catch(()=>{});
  await p.evaluate(()=>{ const cards=document.querySelectorAll('.page:last-child .group.stx'); cards[1].querySelector('.bc .col[data-i="3"]').dispatchEvent(new MouseEvent('click',{bubbles:true})); });
  await p.waitForTimeout(300);
  s=await st(); check('화면 깨우기 수요일 막대 → 오늘', s.dd===3, JSON.stringify(s));
  // 막대 세 번 눌러도 숨은 편집 화면이 열리지 않음(막대는 날짜 선택용)
  for(let i=0;i<3;i++){ await p.click('.page:last-child .stx .bc .col[data-i="1"]'); await p.waitForTimeout(80); }
  await p.waitForTimeout(500); s=await st();
  check('막대 3번은 편집 화면 아님', s.id==='activity', s.id);
  for(let i=0;i<3;i++){ await p.click('.page:last-child .stx .cap2'); await p.waitForTimeout(80); }
  await p.waitForTimeout(600); s=await st();
  check('막대 아닌 곳 3번은 숨은 편집 화면', s.id==='stdata', s.id);
  check('오류 없음', errs.length===0, errs.join('|'));
  await b.close(); console.log(fails?`${fails} failed`:'all passed'); process.exit(fails?1:0);
})();
