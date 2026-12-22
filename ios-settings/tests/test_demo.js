// 예시 기록 스위치: 켜면 모든 주·앞으로 올 주에 예시 기록: node ios-settings/tests/test_demo.js [URL]
const { chromium } = require('playwright');
const path = require('path');
const URL = process.argv[2] || 'file://' + path.resolve(__dirname, '../index.html');
let fails=0; const check=(n,ok,i='')=>{ console.log(`${ok?'PASS':'FAIL'} ${n} ${i}`); if(!ok) fails++; };
(async()=>{
  const b=await chromium.launch();
  const p=await b.newPage({viewport:{width:390,height:844},hasTouch:true});
  const errs=[]; p.on('pageerror',e=>errs.push(e.message)); p.on('dialog',d=>d.accept());
  const tot=()=>p.evaluate(()=>[0,1,2,3].map(o=>wkDays(o).map(d=>d.total)));
  const cap=()=>p.evaluate(()=>{ const c=document.querySelector('.page:last-child .stx'); return c.querySelector('.cap2').textContent+' '+c.querySelector('.big2').textContent; });
  const sw='.page:last-child .row:has-text("예시 기록 켜기") .sw';
  await p.clock.setFixedTime(new Date('2026-12-16T17:15:00'));
  await p.goto(URL); await p.evaluate(()=>localStorage.clear()); await p.reload();
  await p.clock.setFixedTime(new Date('2026-12-22T12:00:00')); await p.reload();
  const before=await tot(), rec=before[1];
  check('끄면 이번 주는 자동 채움 값', before[0][1]<=900 && before[0][1]>=480, before[0].join());
  // 활동 화면 → 편집 화면에서 켜고 → 뒤로
  await p.evaluate(()=>push('activity')); await p.waitForTimeout(1500);
  await p.evaluate(()=>push('stdata')); await p.waitForTimeout(700);
  await p.click(sw); await p.waitForTimeout(500);
  await p.click('.page:last-child .back'); await p.waitForTimeout(800);
  let t=await tot();
  check('모든 주가 같음', t.every(w=>w.join()===t[0].join()));
  check('일~수는 영상 예시 그대로', t[0].slice(0,4).join()===rec.slice(0,4).join(), t[0].join());
  check('목~토도 비어 있지 않음', t[0].slice(4).every(v=>v>0));
  await p.click('.page:last-child .sb[data-m="day"]'); await p.waitForTimeout(300);
  check('뒤로 오면 화면에도 바로 반영(화 26분)', /오늘.*26분/.test(await cap()), await cap());
  // 앞으로 오는 날
  for(const [d,txt] of [['2026-12-23','6시간 31분'],['2026-12-26',null],['2027-03-10','6시간 31분']]){
    await p.clock.setFixedTime(new Date(d+'T12:00:00')); await p.reload();
    const u=await tot(); check(d+' 에도 예시 기록', u.every(w=>w.join()===t[0].join()));
    await p.evaluate(()=>{ ACT_OPEN={mode:'day',dd:todayIdx()}; push('activity'); }); await p.waitForTimeout(1500);
    const c=await cap(); check(d+' 화면', txt?c.includes(txt):!/ 0초/.test(c), c);
  }
  // 켠 상태에서 고치면 모든 주에 반영되고 저장됨
  await p.evaluate(()=>{ setAppDay(wk(2,true),1,0,600); save(); }); await p.reload();
  t=await tot(); check('고친 값이 모든 주에', t.every(w=>w[0]===t[0][0]) && t[0][0]===rec[0]+600, String(t[0][0]));
  await p.evaluate(()=>push('stdata')); await p.waitForTimeout(700);
  await p.click('.page:last-child >> text="예시 기록 처음 값으로"'); await p.waitForTimeout(300);
  t=await tot(); check('처음 값으로', t[0][0]===rec[0]);
  // 끄면 원래 기록이 그대로
  await p.clock.setFixedTime(new Date('2026-12-22T12:00:00')); await p.reload();
  await p.evaluate(()=>push('stdata')); await p.waitForTimeout(700);
  await p.click(sw); await p.waitForTimeout(500);
  check('끄면 원래 기록으로', JSON.stringify(await tot())===JSON.stringify(before));
  check('오류 없음', errs.length===0, errs.join('|'));
  await b.close(); console.log(fails?`${fails} failed`:'all passed'); process.exit(fails?1:0);
})();
