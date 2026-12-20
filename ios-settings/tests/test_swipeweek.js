// 그래프를 옆으로 밀어 지난주/다음 주로 넘기기(슬라이드 애니메이션): node ios-settings/tests/test_swipeweek.js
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
  const st=()=>p.evaluate(()=>{ const pg=document.querySelector('.page:last-child'); return {id:pg.dataset.id, mode:pg._mode||'week', wo:pg._wo||0, dd:pg._dd, cap:(pg.querySelector('.stx .cap2')||{}).textContent, lab:(pg.querySelector('.subbar .dlabel')||{}).textContent}; });
  // 손가락 끌기: card번째 카드 그래프 위에서 dx만큼, 중간에 멈춰서 상태를 봄
  const drag=(card,dx,dy=0,hold=false)=>p.evaluate(async([card,dx,dy,hold])=>{
    const c=document.querySelectorAll('.page:last-child .group.stx')[card];
    const r=c.querySelector('.bc').getBoundingClientRect(), x0=r.left+r.width/2, y0=r.top+30;
    const mk=(x,y)=>new Touch({identifier:1,target:c,clientX:x,clientY:y});
    const ev=(t,x,y)=>c.querySelector('.bc').dispatchEvent(new TouchEvent(t,{bubbles:true,cancelable:true,touches:t==='touchend'?[]:[mk(x,y)],changedTouches:[mk(x,y)]}));
    ev('touchstart',x0,y0);
    for(let i=1;i<=8;i++){ ev('touchmove',x0+dx*i/8,y0+dy*i/8); await new Promise(r=>setTimeout(r,16)); }
    const tr=c.querySelector('.wkt'), mid={tf:tr?getComputedStyle(tr).transform:'', nb:c.querySelectorAll('.wkn .bc').length};
    if(!hold) ev('touchend',x0+dx,y0+dy);
    return mid;
  },[card,dx,dy,hold]);
  await p.evaluate(()=>push('activity')); await p.waitForTimeout(700);
  // 주 모드: 오른쪽으로 밀면 지난주
  let m=await drag(0,160);
  check('끄는 동안 그래프가 손가락을 따라 움직임', m.tf && m.tf!=='none', m.tf);
  check('끄는 동안 옆 주 그래프가 보임', m.nb===1, String(m.nb));
  let s=await st(); check('손 떼는 중에는 아직 제목 그대로(애니메이션 후 바뀜)', s.wo===0, JSON.stringify(s));
  await p.waitForTimeout(500); s=await st();
  check('오른쪽으로 밀기 → 지난주', s.wo===1 && s.lab==='지난주', JSON.stringify(s));
  // 왼쪽으로 밀면 다시 이번 주
  await drag(0,-160); await p.waitForTimeout(500); s=await st();
  check('왼쪽으로 밀기 → 이번 주', s.wo===0 && s.lab==='이번 주', JSON.stringify(s));
  // 이번 주에서 왼쪽으로: 다음 주 없음 → 제자리로 돌아옴
  await drag(0,-160); await p.waitForTimeout(500); s=await st();
  const tf=await p.evaluate(()=>{ const t=document.querySelector('.page:last-child .wkt'); return t.style.transform||'none'; });
  check('이번 주에서 왼쪽 밀기 → 그대로', s.wo===0 && /none|translateX\(0px\)/.test(tf), JSON.stringify(s)+tf);
  // 조금만 밀면 제자리
  await drag(0,30); await p.waitForTimeout(500); s=await st();
  check('조금만 밀면 안 넘어감', s.wo===0, JSON.stringify(s));
  // 세로로 끌면 넘기지 않음
  await drag(0,20,200); await p.waitForTimeout(500); s=await st();
  check('세로 스크롤은 넘기지 않음', s.wo===0, JSON.stringify(s));
  // 일 모드: 어제(화 12/15)에서 오른쪽으로 → 지난주 화요일 12/8
  await p.click('.page:last-child .stx .bc .col[data-i="2"]'); await p.waitForTimeout(300);
  await drag(0,160); await p.waitForTimeout(500); s=await st();
  check('일 모드 밀기 → 지난주 같은 요일(12/8)', s.mode==='day' && s.wo===1 && s.dd===2 && /12월 8일/.test(s.cap), JSON.stringify(s));
  // 지난주 금요일에서 왼쪽으로 → 이번 주는 금요일이 아직 안 와서 오늘(수)
  await p.click('.page:last-child .stx .bc .col[data-i="5"]'); await p.waitForTimeout(300);
  await drag(0,-160); await p.waitForTimeout(500); s=await st();
  check('미래 요일이면 오늘로', s.wo===0 && s.dd===3, JSON.stringify(s));
  // 화면 깨우기 카드 그래프도 밀어서 넘김
  await drag(1,160); await p.waitForTimeout(500); s=await st();
  check('화면 깨우기 그래프 밀기 → 지난주', s.wo===1, JSON.stringify(s));
  // 밀고 난 뒤 막대 누르기 동작은 그대로
  await p.click('.page:last-child .stx .bc .col[data-i="0"]'); await p.waitForTimeout(300); s=await st();
  check('넘긴 뒤 막대 누르기 동작', s.dd===0 && /12월 6일/.test(s.cap), JSON.stringify(s));
  check('오류 없음', errs.length===0, errs.join('|'));
  await b.close(); console.log(fails?`${fails} failed`:'all passed'); process.exit(fails?1:0);
})();
