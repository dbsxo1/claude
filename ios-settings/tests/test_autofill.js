// 자동 채우기 테스트: node ios-settings/tests/test_autofill.js
const { chromium } = require('playwright');
const path = require('path');
const URL = process.argv[2] || 'file://' + path.resolve(__dirname, '../index.html');
let fails = 0;
const check = (name, ok, info='') => { console.log(`${ok?'PASS':'FAIL'} ${name} ${info}`); if(!ok) fails++; };

async function openAt(b, when, prepare){
  const p = await b.newPage(); const errs=[]; p.on('pageerror',e=>errs.push(e.message));
  await p.clock.setFixedTime(new Date(when));
  await p.goto(URL);
  if(prepare){ await p.evaluate(prepare); await p.reload(); }
  p._errs = errs; return p;
}
// 12/16에 처음 열어서 기본 데이터를 고정한 저장 상태를 만든다
async function baseStore(b){
  const p = await openAt(b, '2026-12-16T17:15:00', ()=>{ localStorage.clear(); });
  const s = await p.evaluate(()=>localStorage.getItem('iosSettings')); await p.close(); return s;
}
const dayInfo = () => [4,5,6].map(di=>{ const d=wkDays(0)[di], w=wk(0);
  const mins = S.sd.apps.filter(a=>!a.hide).map(a=>[a.n, sum(appStat(w,a.id).h[di])]).sort((x,y)=>y[1]-x[1]);
  return {total:d.total, p:d.p, a:d.a, top:mins[0][0]}; });

(async()=>{
  const b = await chromium.launch();
  const base = await baseStore(b);

  // 1) 기록 없는 12/17~12/19가 8~15분으로 채워짐, 12/16은 그대로
  let p = await openAt(b, '2026-12-19T15:00:00', s=>localStorage.setItem('iosSettings', s));
  await p.evaluate(s=>localStorage.setItem('iosSettings', s), base); await p.reload();
  const r1 = await p.evaluate(dayInfo);
  r1.forEach((d,i)=>{
    check(`12/${17+i} 사용 8~15분`, d.total>=480 && d.total<=900, d.total);
    check(`12/${17+i} 깨우기 5~15`, d.p>=5 && d.p<=15, d.p);
    check(`12/${17+i} 알림 10~25`, d.a>=10 && d.a<=25, d.a);
    check(`12/${17+i} 카카오톡 최다`, d.top==='카카오톡', d.top);
  });
  const wed = await p.evaluate(()=>hms(wkDays(0)[3].total));
  check('12/16 그대로 6시간 31분', wed==='6시간 31분', wed);
  // 2) 다시 열어도 같은 값
  await p.reload(); const r2 = await p.evaluate(dayInfo);
  check('다시 열어도 같음', JSON.stringify(r1)===JSON.stringify(r2));
  check('오류 없음', p._errs.length===0, p._errs.join('|'));
  await p.close();

  // 3) 사용자가 12/18에 쿠팡 60초만 입력한 날은 건드리지 않음
  const edited = await (async()=>{ const q=await openAt(b,'2026-12-18T09:00:00'); await q.evaluate(s=>localStorage.setItem('iosSettings', s), base);
    await q.evaluate(()=>{ const st=JSON.parse(localStorage.getItem('iosSettings')); st.sd.auto=false; localStorage.setItem('iosSettings',JSON.stringify(st)); });
    await q.reload();
    await q.evaluate(()=>{ S.sd.auto=true; const w=wk(0,true); setAppDay(w,5,5,60); save(); });
    const s=await q.evaluate(()=>localStorage.getItem('iosSettings')); await q.close(); return s; })();
  p = await openAt(b, '2026-12-19T15:00:00'); await p.evaluate(s=>localStorage.setItem('iosSettings', s), edited); await p.reload();
  const t18 = await p.evaluate(()=>wkDays(0)[5].total);
  check('직접 입력한 12/18은 60초 그대로', t18===60, t18);
  await p.close();

  // 4) 자동 채우기 끄면 채우지 않음
  p = await openAt(b, '2026-12-19T15:00:00'); await p.evaluate(s=>{ const st=JSON.parse(s); st.sd.auto=false; localStorage.setItem('iosSettings', JSON.stringify(st)); }, base); await p.reload();
  const off = await p.evaluate(()=>wkDays(0)[4].total);
  check('자동 채우기 끄면 12/17은 0', off===0, off);
  await p.close();

  // 5) 아주 오래 비어 있어도 최근 4주만, 멈추지 않음
  p = await openAt(b, '2027-03-01T10:00:00'); await p.evaluate(s=>localStorage.setItem('iosSettings', s), base); await p.reload();
  const r5 = await p.evaluate(()=>({n:Object.keys(S.sd.filled||{}).length, today:wkDays(0)[todayIdx()].total}));
  check('오래 비면 최근 4주(최대 28일)만', r5.n>0 && r5.n<=28, r5.n);
  check('그때 오늘도 채워짐', r5.today>=480, r5.today);
  await p.close();

  // 6) 홈 화면 앱처럼 새로 불러오지 않고 다음 날 다시 보이면(visibilitychange) 그날도 채워짐
  p = await openAt(b, '2026-12-19T15:00:00'); await p.evaluate(s=>localStorage.setItem('iosSettings', s), base); await p.reload();
  await p.clock.setFixedTime(new Date('2026-12-20T09:00:00'));
  await p.evaluate(()=>document.dispatchEvent(new Event('visibilitychange')));
  const r6 = await p.evaluate(()=>({t:wkDays(0)[0].total, saved:JSON.parse(localStorage.getItem('iosSettings')).sd.filled['2026-12-20']===true}));
  check('다음 날 다시 보이면 12/20 채워짐', r6.t>=480 && r6.t<=900, r6.t);
  check('그 값이 저장됨', r6.saved);
  await p.close();

  await b.close();
  console.log(fails ? `${fails} failed` : 'all passed');
  process.exit(fails?1:0);
})();
