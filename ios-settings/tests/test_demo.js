// 예시 기록 스위치: 켜면 모든 날이 3~15분(80%는 4~10분): node ios-settings/tests/test_demo.js [URL]
const { chromium } = require('playwright');
const path = require('path');
const URL = process.argv[2] || 'file://' + path.resolve(__dirname, '../index.html');
let fails=0; const check=(n,ok,i='')=>{ console.log(`${ok?'PASS':'FAIL'} ${n} ${i}`); if(!ok) fails++; };
(async()=>{
  const b=await chromium.launch();
  const p=await b.newPage({viewport:{width:390,height:844},hasTouch:true});
  const errs=[]; p.on('pageerror',e=>errs.push(e.message)); p.on('dialog',d=>d.accept());
  const tot=()=>p.evaluate(()=>[0,1,2,3].map(o=>wkDays(o).map(d=>d.total)));
  const inRange=v=>v>=180&&v<=900;
  const sw='.page:last-child .row:has-text("예시 기록 켜기") .sw';
  const at=async d=>{ await p.clock.setFixedTime(new Date(d)); await p.reload(); };
  await p.clock.setFixedTime(new Date('2026-12-16T17:15:00'));
  await p.goto(URL); await p.evaluate(()=>localStorage.clear()); await p.reload();
  await at('2026-12-22T12:00:00');
  const before=await tot();
  await p.evaluate(()=>push('activity')); await p.waitForTimeout(1500);
  await p.evaluate(()=>push('stdata')); await p.waitForTimeout(700);
  await p.click(sw); await p.waitForTimeout(500);
  await p.click('.page:last-child .back'); await p.waitForTimeout(800);
  let t=await tot();
  const past=[...t[0].slice(0,3),...t[1],...t[2],...t[3]];
  check('오늘까지 모든 날이 3~15분(6시간 31분 날 포함)', past.every(inRange), past.join());
  check('날마다 다름', new Set(past).size>15, String(new Set(past).size));
  check('아직 안 온 요일은 비어 있음', t[0].slice(3).every(v=>v===0), t[0].join());
  const share=await p.evaluate(()=>{ let n=0,lo=1e9,hi=0; for(let i=0;i<4000;i++){ const v=demoTotal('k'+i); if(v>=240&&v<=600) n++; lo=Math.min(lo,v); hi=Math.max(hi,v); } return [n/4000,lo,hi]; });
  check('4~10분이 약 80%, 범위 3~15분', share[0]>0.77&&share[0]<0.83&&share[1]>=180&&share[2]<=900, share.join());
  const big=await p.evaluate(()=>document.querySelector('.page:last-child .stx .big2').textContent);
  check('뒤로 오면 화면에도 바로 반영', !/시간/.test(big), big);
  // 날이 지나면 그날이 채워지고, 지난 날 값은 그대로
  const day2=t[0][2];
  await at('2026-12-23T12:00:00'); let u=await tot();
  check('다음 날 오늘도 3~15분', inRange(u[0][3]), String(u[0][3]));
  check('지난 날 값은 그대로', u[0][2]===day2);
  await at('2027-03-10T12:00:00'); u=await tot();
  check('몇 달 뒤에도 모든 날 3~15분', [...u[0].slice(0,4),...u[1],...u[3]].every(inRange), u[0].join());
  // 홈 화면 앱을 이어서 열면 새 날이 화면에 반영됨
  await p.evaluate(()=>{ ACT_OPEN={mode:'day',dd:todayIdx()}; push('activity'); }); await p.waitForTimeout(1500);
  await p.clock.setFixedTime(new Date('2027-03-11T12:00:00'));
  await p.evaluate(()=>document.dispatchEvent(new Event('visibilitychange'))); await p.waitForTimeout(300);
  const lab=await p.evaluate(()=>document.querySelector('.page:last-child .subbar .dlabel').textContent);
  check('이어서 열면 화면 갱신', /3월 1[01]일/.test(lab) && !/^오늘, 3월 10일/.test(lab), lab);
  // 고친 값 저장, 처음 값으로
  await at('2026-12-22T12:00:00'); t=await tot();
  await p.evaluate(()=>{ setAppDay(wk(1,true),1,0,600); save(); }); await p.reload();
  u=await tot(); check('고친 값은 그 날에만 저장', u[1][0]===t[1][0]+600 && u[2][0]===t[2][0]);
  await p.evaluate(()=>push('stdata')); await p.waitForTimeout(700);
  await p.click('.page:last-child >> text="예시 기록 처음 값으로"'); await p.waitForTimeout(300);
  u=await tot(); check('처음 값으로', u[1][0]===t[1][0]);
  await p.click(sw); await p.waitForTimeout(500);
  check('끄면 원래 기록으로', JSON.stringify(await tot())===JSON.stringify(before));
  check('오류 없음', errs.length===0, errs.join('|'));
  await b.close(); console.log(fails?`${fails} failed`:'all passed'); process.exit(fails?1:0);
})();
