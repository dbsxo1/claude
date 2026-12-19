// 스크린 타임 크기 테스트(녹화 화면 측정값): node ios-settings/tests/test_sizes.js
const { chromium } = require('playwright');
const path = require('path');
const URL = process.argv[2] || 'file://' + path.resolve(__dirname, '../index.html');
let fails=0; const check=(n,ok,i='')=>{ console.log(`${ok?'PASS':'FAIL'} ${n} ${i}`); if(!ok) fails++; };
(async()=>{
  const b=await chromium.launch();
  const p=await b.newPage({viewport:{width:390,height:844}});
  await p.clock.setFixedTime(new Date('2026-12-16T17:15:00'));
  await p.goto(URL); await p.evaluate(()=>localStorage.clear()); await p.reload();
  await p.evaluate(()=>push('screentime')); await p.waitForTimeout(700);
  const main=await p.evaluate(()=>{ const pg=document.querySelector('.page:last-child');
    const h=pg.querySelector('.group-h').getBoundingClientRect().top;
    const sub=pg.querySelector('.row.subrow').getBoundingClientRect().height;
    const st=pg.querySelector('.stamp'); const c=e=>{const r=e.getBoundingClientRect(); return (r.top+r.bottom)/2;}; const gap=c(st.nextElementSibling)-c(st);
    const card=pg.querySelector('.stmain'), cr=card.getBoundingClientRect();
    return {h, sub, gap, stamp:parseFloat(getComputedStyle(st).fontSize),
      cardRow:card.querySelector('.row').getBoundingClientRect().height,
      capTop:card.querySelector('.cap2').getBoundingClientRect().top-cr.top}; });
  check('메인: 첫 섹션 제목이 상단에서 80px 이상(기존 +24)', main.h>=80, main.h);
  check('메인: 부제 있는 행 62px', Math.abs(main.sub-62)<0.6, main.sub);
  check('메인: 업데이트 문구 13px', main.stamp===13, main.stamp);
  check('메인 카드: "모두 보기" 줄 52px', Math.abs(main.cardRow-52)<0.6, main.cardRow);
  check('메인 카드: 위 여백 12px(±1)', Math.abs(main.capTop-12)<=1, main.capTop);
  check('메인: 업데이트 문구→다음 제목 가운데 간 36px(±4)', Math.abs(main.gap-36)<=4, main.gap.toFixed(1));
  await p.evaluate(()=>push('activity')); await p.waitForTimeout(700);
  await p.evaluate(()=>{ const pg=document.querySelector('.page:last-child'); pg._mode='day'; refresh(pg); });
  const a=await p.evaluate(()=>{ const pg=document.querySelector('.page:last-child'); const q=s=>pg.querySelector(s);
    const fs=s=>parseFloat(getComputedStyle(q(s)).fontSize);
    return { cap:fs('.cap2'), big:fs('.big2'), cn:fs('.cats .cn'), cv:fs('.cats .cv'), yl:fs('.bc .yl'), xl:fs('.bc .xl'), stamp:fs('.stamp2'),
      row:q('.row.app').getBoundingClientRect().height, ulab:fs('.ubar span'), seg:q('.seg').getBoundingClientRect().height,
      segTop:q('.seg').getBoundingClientRect().top,
      cardBottomPad:(()=>{const c=q('.stx'), cats=c.querySelector('.cats'); return c.getBoundingClientRect().bottom-cats.getBoundingClientRect().bottom;})(),
      gap:(()=>{const c=e=>{const r=e.getBoundingClientRect(); return (r.top+r.bottom)/2;}; return c(q('.stamp2 + .group-h'))-c(q('.stamp2'));})() }; });
  check('캡션 15px', a.cap===15, a.cap); check('큰 숫자 32px', a.big===32, a.big);
  check('카테고리 이름 15px', a.cn===15, a.cn); check('카테고리 시간 15px', a.cv===15, a.cv);
  check('눈금 12px', a.yl===12 && a.xl===12, a.yl+'/'+a.xl); check('업데이트 문구 13px', a.stamp===13, a.stamp);
  check('업데이트 문구→다음 제목 가운데 간 36px(±4)', Math.abs(a.gap-36)<=4, a.gap.toFixed(1));
  check('앱 행 52px', Math.abs(a.row-52)<0.6, a.row); check('사용시간 라벨 13px', a.ulab===13, a.ulab);
  check('일 모드 카드: 카테고리 아래 여백 16px(±2)', Math.abs(a.cardBottomPad-16)<=2, a.cardBottomPad);
  check('주/일 버튼 30px', Math.abs(a.seg-30)<0.6, a.seg); check('활동 화면 주/일 버튼 위치는 그대로(<70px)', a.segTop<70, a.segTop);
  await b.close(); console.log(fails?`${fails} failed`:'all passed'); process.exit(fails?1:0);
})();
