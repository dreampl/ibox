/* IBOX website. Product previews use sample data; downloads and identity use the live API. */
const $ = (s, root = document) => root.querySelector(s);
const $$ = (s, root = document) => [...root.querySelectorAll(s)];
document.documentElement.classList.remove('no-js');
let smoother = null;
$$('a[href^="#"]').forEach(link => link.addEventListener('click', event => {
 const hash = link.getAttribute('href');
 const target = hash === '#' ? $('#hero') : document.getElementById(hash.slice(1));
 if (!target) return;
 event.preventDefault();
 if (smoother) smoother.scrollTo(target, true, 'top 88px');
 else target.scrollIntoView({behavior:matchMedia('(prefers-reduced-motion: reduce)').matches?'instant':'smooth',block:'start'});
 history.replaceState(null, '', hash === '#' ? location.pathname : hash);
}));
const english = {
 navExplore:'Experience',navFeatures:'Features',navDownload:'Downloads',signIn:'Sign in with Telegram',getIbox:'Get IBOX',
 heroEye:'A little more freedom. A lot less friction.',hero1:'Your connection.',hero2:'Your world.',heroDesc:'One calm place for all your connections. Connect intelligently, manage your devices, and make the internet your own.',download:'Download IBOX',watch:'Explore the experience',official:'Official builds',preview:'Preview',try:'Tap to try it',connected:'You’re connected.',connectedSmall:'IBOX takes it from here.',scrollStory:'A closer look, one scroll at a time.',
 introEye:'Less configuration. More possibility.',introTitle:'The complexity stays backstage.<br>You just connect.',introDesc:'From the first sign-in to choosing a route, IBOX brings the details together. You stay in control.',experienceEye:'A connection that moves with you',
 scene1Title:'The right route.<br>Without the guesswork.',scene1Desc:'Pick your country. IBOX checks available servers and looks for a suitable connection. Follow each step as it happens.',tagCountry:'Country selection',tagPing:'Latency checks',tagRelay:'Relay priority',
 scene2Title:'More devices.<br>One familiar place.',scene2Desc:'Bring your subscriptions with your Telegram account. See active sessions and manage connected devices in one place.',tagSync:'Device sync',tagSessions:'Active sessions',
 scene3Title:'Your apps.<br>Your rules.',scene3Desc:'Routing rules, data saver, and subscription management. The controls you need, right when you need them.',tagEco:'Data saver',tagSub:'Subscriptions',demoNote:'Feature preview · sample data',
 ecoTitle:'The connection is just the beginning.',ibarTitle:'IBAR. Stay in the loop.',ibarDesc:'Connection status, assistant activity, and music controls in a compact desktop notch.',ibarLink:'Meet IBAR',musicTitle:'Keep the music going.',musicDesc:'Open the original music mini app inside IBOX. Closing its page doesn’t have to end the song.',familyTitle:'A family. A little simpler.',familyDesc:'Create and manage Nex Family accounts within the permissions your family has been given.',
 platformEye:'One design language. Three homes.',platformTitle:'On your desk.<br>In your pocket.<br><span>By your side.</span>',platformDesc:'Windows, Linux, and Android. Lightweight for fewer resources. Enhanced for a little more motion.',interfacePreview:'Conceptual interface preview',ready:'Ready for a fresh start?',downloadTitle:'Take IBOX with you.',downloadDesc:'Choose your device. Sign in with Telegram to download your build.',loading:'Checking available releases…',windowsDesc:'Made for your desktop',androidDesc:'Keep it light. Or add motion.',linuxDesc:'For the desktop and the terminal',retry:'Try again',authNote:'Downloads from this website require Telegram sign-in.',changelog:'Release notes ↗',
 faqTitle:'Before you connect.',faq1:'Does IBOX include an internet subscription?',answer1:'IBOX manages your connections. You need a valid subscription or configuration. Add a link or import subscriptions linked to your Telegram account.',faq2:'Why sign in with Telegram to download?',answer2:'Telegram sign-in verifies your account identity. This site receives your Telegram name and ID for a download session, not your password or messages. It is not legal or government identity verification.',faq3:'Lightweight or Enhanced?',answer3:'Choose Lightweight for lower-powered phones. Enhanced includes more visual effects. Both editions share the same app identity and data. Install over the existing app instead of uninstalling it.',faq4:'Where do releases come from?',answer4:'Files are synced from the official dreampl/ibox GitHub repository to the Jacki relay. The website reads the relay catalog, with GitHub as a fallback if that repository is unavailable.',footerLine:'Connect on your terms.',privacy:'Privacy',authTitle:'One sign-in. Your next connection.',authDesc:'Sign in with your Telegram account to unlock the selected download.',openTelegram:'Continue in Telegram',restartLogin:'Start again',botLogin:'Use the Telegram bot instead',authPrivacy:'Your Telegram password and messages are never requested. Only your account identity is checked for the download session.'
};
Object.assign(english, {
 heroEye:'Keep your connections in one place',hero1:'Get connected.',hero2:'Get on with it.',heroDesc:'Bring your configs, subscriptions and devices into IBOX. For everyday browsing or your company network, choose how your traffic gets there.',watch:'See how it works',scrollStory:'Let’s take a look.',
 introEye:'From your subscription link to a connection.',introTitle:'Add your config.<br>Take it from there.',introDesc:'Refresh your subscriptions, check latency and connect. You don’t have to keep switching apps.',experienceEye:'Three things IBOX makes easier',scene1Title:'Pick a country.<br>We’ll look for a route.',scene1Desc:'IBOX checks the available servers to find a suitable connection. You can see what’s happening at each step.',scene2Title:'Your phone.<br>Your laptop. Together.',scene2Desc:'Sign in with Telegram to bring your account’s subscriptions. See which devices are connected and close sessions you no longer need.',scene3Title:'Choose where<br>each app goes.',scene3Desc:'Your traffic doesn’t all need the same route. Set up direct connections, VPN routes and rules that suit your work.',
 ecoTitle:'There’s a bit more inside.',ibarTitle:'IBAR. Just a glance.',ibarDesc:'Check your connection, assistant activity and music from the desktop notch, without opening another window.',musicTitle:'Close the page. Keep the song.',musicDesc:'The original music mini app runs inside IBOX. Leave the music on while you get back to work.',familyTitle:'Keep your family accounts together.',familyDesc:'If you use Nex Family, create and manage accounts within your family’s permissions.',
 platformEye:'Have a look before you install.',platformTitle:'Where will you<br>use IBOX?',platformDesc:'Take a look at each version. These are interface concepts; download the actual app below.',ready:'Your build is here.',downloadTitle:'Which version do you need?',downloadDesc:'Choose your device and sign in with Telegram. We’ll make a download link just for your session.',faqTitle:'A few things you might ask.',footerLine:'Get connected. Get on with it.',authTitle:'Come in with Telegram.',authDesc:'Once you approve the sign-in, your personal download link will be ready.',authNote:'Your link belongs to your session and expires after the complete file is sent.',
 workTitle:'Your company network<br>can live here too.',workDesc:'Internal apps, file servers and company services need the right routes. Use IBOX routing rules to send work traffic through a defined connection and handle other apps separately.',work1:'Separate routes for internal domains and IP ranges',work2:'Proxy or TUN settings to match your company’s setup',work3:'See the sessions and devices linked to your account',workNote:'Internal access depends on your company’s configuration and permissions. IBOX does not replace a VPN server or organizational security policy.',workDemo:'Example routes · configurable by your network administrator'
});
const persian = Object.fromEntries($$('[data-i]').map(el => [el.dataset.i, el.innerHTML]));
let lang = 'fa', user = null, releases = null, selected = null, pendingFile = null, authRun = 0;
try { lang = localStorage.getItem('ibox.language') || 'fa'; } catch {}
function tr(fa, en) { return lang === 'fa' ? fa : en; }
function setLanguage(next) {
 lang = next; document.documentElement.lang = next; document.documentElement.dir = next === 'fa' ? 'rtl' : 'ltr';
 $$('[data-i]').forEach(el => { el.innerHTML = (next === 'en' ? english : persian)[el.dataset.i] || persian[el.dataset.i]; });
 $('#language').textContent = next === 'fa' ? 'EN' : 'فا';
 $('#language').setAttribute('aria-label', next === 'fa' ? 'English' : 'فارسی');
 document.title = next === 'fa' ? 'IBOX — اینترنت، به انتخاب تو' : 'IBOX — Your connection. Your world.';
 $('#android-abi').options[0].textContent = tr('ARM64 — پیشنهاد بیشتر گوشی‌ها','ARM64 — most phones');
 $('#android-abi').options[1].textContent = tr('ARM32 — گوشی‌های قدیمی','ARM32 — older phones');
 $('#android-abi').options[2].textContent = tr('x86_64 — شبیه‌ساز','x86_64 — emulator');
 try { localStorage.setItem('ibox.language', next); } catch {}
 if (releases) renderReleases(); updateUser();
 requestAnimationFrame(() => window.ScrollTrigger?.refresh());
 if(document.querySelector('[data-preview][aria-selected="true"]'))renderPlatform(document.querySelector('[data-preview][aria-selected="true"]').dataset.preview,false);
}
$('#language').addEventListener('click', () => setLanguage(lang === 'fa' ? 'en' : 'fa'));
// Set language after platform preview elements have been captured below.

async function api(path, body, signal) {
 const response = await fetch('/api/' + path, {method:body === undefined ? 'GET' : 'POST',credentials:'same-origin',
   headers:body === undefined ? {} : {'Content-Type':'application/json','X-IBOX':'1'},body:body === undefined ? undefined : JSON.stringify(body),signal});
 const result = await response.json();
 if (!response.ok && response.status !== 202) throw Object.assign(new Error(result.error || 'unavailable'), {status:response.status});
 return {...result, status:response.status};
}
function updateUser() {
 const label = user ? (user.first_name || user.username || 'Telegram') + ' ✓' : tr('ورود با تلگرام','Sign in with Telegram');
 $('#account').textContent = label; $('#footer-login').textContent = user ? tr('حساب و خروج','Account / sign out') : label;
}
function chooseFile(platform) {
 if (!selected) return null;
 return selected.files.find(file => {
  if(platform === 'windows') return /^IBOX-.*-win-x64\.msi$/.test(file.name);
  if(platform === 'android') return file.name.endsWith(`-android-${$('#android-abi').value}${$('#android-profile').value}.apk`);
  return file.name.endsWith($('#linux-format').value === 'deb' ? '_amd64.deb' : '-linux-x64.tar.gz');
 });
}
function renderReleases() {
 selected = releases.versions.find(v => v.version === releases.active) || releases.versions[0];
 $('#release-version').textContent = selected ? tr('نسخهٔ ','Version ') + selected.version : tr('فایل نصبی موجود نیست','No installer available');
 $('#release-source').textContent = releases.source === 'github' ? 'GITHUB · FALLBACK' : 'GITHUB ↔ JACKI RELAY';
 $$('.download-btn').forEach(button => {
  const file = chooseFile(button.dataset.platform); button.disabled = !file;
  button.title = file ? `${file.name} · ${(file.size/1048576).toFixed(1)} MB` : tr('این خروجی فعلاً موجود نیست','This build is not available');
 });
 $('#release-status').textContent = ''; $('#release-retry').hidden = true;
}
async function loadReleases() {
 try { releases = await api('releases'); renderReleases(); }
 catch { $('#release-status').textContent = tr('دریافت نسخه‌ها ممکن نشد. دوباره تلاش کن.','Could not load releases. Please try again.'); $('#release-retry').hidden=false; }
}
$$('select').forEach(select => select.addEventListener('change', () => releases && renderReleases()));
$('#release-retry').addEventListener('click',loadReleases); loadReleases();
setInterval(()=>{if(!document.hidden)loadReleases();},30000);
document.addEventListener('visibilitychange',()=>{if(!document.hidden)loadReleases();});
api('session').then(result => {user=result.user;updateUser();}).catch(() => {});

const dialog = $('#auth-dialog');
function closeDialog(el) { el.close(); }
$$('.dialog-close').forEach(button => button.addEventListener('click',() => closeDialog(button.closest('dialog'))));
$$('dialog').forEach(el => el.addEventListener('click',event => {if(event.target === el){const r=el.getBoundingClientRect();if(event.clientX<r.left||event.clientX>r.right||event.clientY<r.top||event.clientY>r.bottom)el.close();}}));
dialog.addEventListener('close', () => {authRun++;});
async function download(file) {
 try {
  $('#release-status').textContent=tr('داریم لینک مخصوصت رو آماده می‌کنیم…','Making your personal download link…');
  const ticket = await api('download/ticket',{version:file.version,name:file.name});
  if(!/^\/get\/[A-Za-z0-9_-]+$/.test(ticket.path))throw new Error('ticket');
  window.location.assign(ticket.path); pendingFile=null;
  $('#release-status').textContent=tr('دانلود شروع شد. لینک بعد از ارسال کامل فایل از کار می‌افته.','Your download is starting. The link expires after the complete file is sent.');
 } catch(error) {if(error.status===401){user=null;updateUser();startLogin();return;}$('#release-status').textContent=tr('فایل هنوز روی مخزن آماده نیست یا دانلود الان در دسترس نیست. کمی بعد دوباره بزن.','This file is still syncing or temporarily unavailable. Please try again shortly.');}
}
$$('.download-btn').forEach(button => button.addEventListener('click',() => {
 const file=chooseFile(button.dataset.platform);if(!file)return;pendingFile=file;
 if(user) download(file); else startLogin();
}));
function account() {
 if(!user){pendingFile=null;startLogin();return;}
 $('#info-title').textContent=tr('حساب تلگرام','Telegram account');
 const content=$('#info-content');content.replaceChildren();
 const p=document.createElement('p');p.textContent=(user.first_name||'Telegram')+(user.username?' · @'+user.username:'');content.append(p);
 const button=document.createElement('button');button.className='button';button.textContent=tr('خروج از حساب','Sign out');
 button.addEventListener('click',async()=>{button.disabled=true;try{await api('auth/logout',{});user=null;updateUser();$('#info-dialog').close();}catch{button.disabled=false;}});content.append(button);$('#info-dialog').showModal();
}
$('#account').addEventListener('click',account);$('#footer-login').addEventListener('click',account);
async function startLogin(method='official') {
 if(!dialog.open)dialog.showModal();
 const run=++authRun;$('#telegram-open').hidden=true;$('#auth-retry').hidden=true;$('#auth-code').hidden=true;
 $('#auth-status').textContent=tr('در حال آماده‌کردن ورود امن…','Preparing your secure sign-in…');
 try {
  const result=await api('auth/start',{method});if(run!==authRun)return;
  const url=new URL(result.url);if(!['t.me','oauth.telegram.org'].includes(url.hostname))throw new Error('url');
  $('#telegram-open').href=url.href;$('#telegram-open').hidden=false;
  $('#auth-status').textContent=tr('تلگرام را باز کن و ورود را تأیید کن. این صفحه منتظر می‌ماند.','Open Telegram and approve the sign-in. This page will wait for you.');
  if(result.code){$('#auth-code').textContent=result.code;$('#auth-code').hidden=false;$('#auth-code').title=tr('کد را با پیام ربات مقایسه کن','Compare this code with the bot message');}
  let failures=0;
  while(run===authRun && dialog.open){
   try{
    const poll=await api('auth/poll',{});if(run!==authRun)return;
    failures=0;
    if(poll.user){user=poll.user;updateUser();dialog.close();if(pendingFile)await download(pendingFile);return;}
    $('#auth-status').textContent=poll.state==='seen'?tr('حساب دیده شد؛ تأیید نهایی را در تلگرام بزن.','Account found. Confirm the sign-in in Telegram.'):tr('منتظر تأیید تو در تلگرام…','Waiting for your approval in Telegram…');
   }catch(error){if(error.status===410||error.status===403)throw error;if(++failures>=3)throw error;}
   await new Promise(resolve=>setTimeout(resolve,1500));
  }
 }catch(error){if(run!==authRun)return;$('#auth-status').textContent=error.status===429?tr('تلاش‌های زیاد؛ چند دقیقه بعد دوباره امتحان کن.','Too many attempts. Please wait a few minutes.'):tr('ورود کامل نشد یا زمانش تمام شد. دوباره شروع کن.','Sign-in did not complete or has expired. Please start again.');$('#auth-retry').hidden=false;}
}
$('#auth-retry').addEventListener('click',()=>startLogin());$('#bot-login').addEventListener('click',()=>startLogin('bot'));
$('#privacy').addEventListener('click',()=>{
 $('#info-title').textContent=tr('حریم خصوصی','Privacy');
 $('#info-content').textContent=tr('این سایت برای دانلود از ورود تلگرام استفاده می‌کند. نام، نام کاربری و شناسهٔ تلگرام از سرویس ورود موجود Jacki دریافت می‌شود. رمز، پیام‌ها و مخاطبان تلگرام درخواست نمی‌شوند.\n\nنشست سایت در کوکی HttpOnly و Secure نگه‌داری می‌شود و حداکثر ۱۲ ساعت اعتبار دارد. توکن سرویس تلگرام فقط در حافظهٔ سرور است. هویت ورود طبق سیاست سرویس فعلی IBOX در پنل Jacki ثبت می‌شود.\n\nزبان انتخابی فقط در مرورگر ذخیره می‌شود. سایت ابزار تحلیل رفتار یا ردیاب تبلیغاتی نصب نمی‌کند. دانلودهای گیت‌هاب تابع سیاست حریم خصوصی گیت‌هاب هستند.\n\nبرای پایان نشست، از گزینهٔ خروج حساب استفاده کن. ورود تلگرام تأیید هویت حساب است و جایگزین احراز هویت رسمی شخص نیست.',
 'This site uses Telegram sign-in for downloads. Your Telegram name, username and account ID are received through the existing Jacki identity service. Your password, messages and contacts are not requested.\n\nThe website uses an HttpOnly, Secure session cookie valid for up to 12 hours. The upstream session token stays in server memory. The existing IBOX service records the sign-in identity in the Jacki panel under its current policy.\n\nYour language preference is stored only in your browser. This site installs no behavioral analytics or advertising trackers. GitHub downloads are subject to GitHub’s privacy policy.\n\nUse account sign-out to end your session. Telegram verifies the account identity, not the legal identity of a person.');$('#info-dialog').showModal();
});
$('#changelog').addEventListener('click',async()=>{
 $('#info-title').textContent=tr('تغییرات نسخه','Release notes')+(selected?' '+selected.version:'');$('#info-content').textContent=tr('در حال دریافت…','Loading…');$('#info-dialog').showModal();
 try{const notes=await api('changelog?lang='+lang);$('#info-content').textContent=notes.text;}catch{$('#info-content').textContent=tr('یادداشت این نسخه فعلاً در دسترس نیست.','Release notes are temporarily unavailable.');}
});
$('#year').textContent=new Date().getFullYear();

const desktopTemplate=$('.desktop-preview').cloneNode(true);
const phoneTemplate=$('.device').cloneNode(true);
$$('[id]',phoneTemplate).forEach(el=>el.removeAttribute('id'));
phoneTemplate.querySelector('button').disabled=true;
function renderPlatform(platform,animate=true){
 const panel=$('#preview-panel');panel.replaceChildren();
 if(platform==='android'){
  const wrapper=document.createElement('div');wrapper.className='preview-android-device';wrapper.dir='ltr';wrapper.append(phoneTemplate.cloneNode(true));panel.append(wrapper);
 }else{
  const demo=desktopTemplate.cloneNode(true);
  $('.desktop-toolbar>span:last-child',demo).textContent=platform==='linux'?'Linux':'Windows 10 / 11';
  if(platform==='linux'){
   demo.classList.add('preview-linux');
   $('.desktop-main>div:first-child>b',demo).textContent='Workplace';
   $('.desktop-connect>div:nth-child(2)>b',demo).textContent='Company network';
   const terminal=document.createElement('div');terminal.className='linux-terminal';terminal.textContent='$ jackivpn ctl status\nConnected · TUN · company route';$('.desktop-main',demo).append(terminal);
  }
  panel.append(demo);
 }
 $$('[data-preview]').forEach(button=>{const active=button.dataset.preview===platform;button.setAttribute('aria-selected',String(active));button.tabIndex=active?0:-1;});
 panel.setAttribute('aria-labelledby','preview-'+platform);
 $('#platform-demo-note').textContent=({windows:'Windows',linux:'Linux',android:'Android'})[platform]+tr(' · پیش‌نمایش مفهومی',' · interface concept');
 if(animate&&window.gsap&&!matchMedia('(prefers-reduced-motion: reduce)').matches)gsap.fromTo(panel,{opacity:.2,y:12},{opacity:1,y:0,duration:.4,clearProps:'opacity,transform'});
 window.ScrollTrigger?.refresh();
}
$$('[data-preview]').forEach((button,index,buttons)=>{
 button.addEventListener('click',()=>renderPlatform(button.dataset.preview));
 button.addEventListener('keydown',event=>{if(['ArrowRight','ArrowLeft','Home','End'].includes(event.key)){event.preventDefault();const next=event.key==='Home'?0:event.key==='End'?2:(index+(event.key==='ArrowRight'?1:2))%3;buttons[next].focus();renderPlatform(buttons[next].dataset.preview);}});
});
setLanguage(lang);

const intro=$('.site-intro');
const introReduced=matchMedia('(prefers-reduced-motion: reduce)').matches;
if(window.gsap&&!introReduced){
 const introTween=gsap.timeline();
 introTween.from('.intro-bars rect',{scaleY:.12,transformOrigin:'50% 50%',opacity:.1,stagger:.09,duration:.7,ease:'power3.out'})
  .from('.site-intro>b,.intro-caption',{opacity:0,y:10,duration:.5,stagger:.1},.25)
  .to('.intro-line>span',{scaleX:1,duration:1,ease:'power2.inOut'},0);
 Promise.race([document.fonts.ready,new Promise(resolve=>setTimeout(resolve,1200))]).then(()=>{
  introTween.to(intro,{opacity:0,scale:1.035,duration:.65,ease:'power2.inOut',onComplete:()=>intro.remove()},Math.max(introTween.duration(),.9));
 });
}else intro.remove();

// Scroll-linked scenes remain readable when motion is disabled or the library cannot load.
const reduce=matchMedia('(prefers-reduced-motion: reduce)');
if(window.gsap && window.ScrollTrigger){
 gsap.registerPlugin(ScrollTrigger);
 const media=gsap.matchMedia();
 media.add({desktop:'(min-width: 761px)',mobile:'(max-width: 760px)',motion:'(prefers-reduced-motion: no-preference)'},context=>{
  if(!context.conditions.motion)return;
  if(context.conditions.desktop && window.ScrollSmoother){gsap.registerPlugin(ScrollSmoother);smoother=ScrollSmoother.create({wrapper:'#smooth-wrapper',content:'#smooth-content',smooth:1.1,effects:false,normalizeScroll:false});}
  gsap.from('.hero-copy > *',{y:28,opacity:0,duration:1,stagger:.12,ease:'power3.out',clearProps:'opacity,transform'});
  gsap.from('.hero-art',{y:65,opacity:0,duration:1.5,ease:'power3.out',clearProps:'opacity,transform'});
  $$('.reveal').forEach(el=>gsap.from(el,{y:35,opacity:0,duration:.9,ease:'power2.out',scrollTrigger:{trigger:el,start:'top 91%',once:true},clearProps:'opacity,transform'}));
  gsap.to('.device',{rotationZ:-3,rotationY:8,y:-35,ease:'none',scrollTrigger:{trigger:'.hero',start:'top top',end:'bottom top',scrub:1}});
  gsap.to('.globe-wrap',{rotation:24,y:50,ease:'none',scrollTrigger:{trigger:'.hero',start:'top top',end:'bottom top',scrub:1}});
  const stories=$$('.story');let current=0;
  function scene(index){if(index===current)return;current=index;
   stories.forEach((el,i)=>gsap.to(el,{autoAlpha:i===index?1:0,y:i===index?0:-16,duration:.45,overwrite:true}));
   gsap.to('.route-node',{autoAlpha:index===0?1:0,scale:index===0?1:.92,duration:.5,stagger:.06,overwrite:true});
   gsap.to('.mesh-node',{autoAlpha:index===1?1:0,scale:index===1?1:.9,duration:.5,stagger:.06,overwrite:true});
   gsap.to('.rules-demo',{autoAlpha:index===2?1:0,y:index===2?0:20,duration:.5,overwrite:true});
   gsap.to('.core-mark',{autoAlpha:index===2?0:1,scale:index===1?.8:1,duration:.5,overwrite:true});
   $('.scene-index').textContent=`0${index+1} / 03`;$$('.scene-track>span').forEach((el,i)=>el.style.background=i===index?'#5a9fff':'#304053');
  }
  ScrollTrigger.create({trigger:'.experience',start:context.conditions.desktop?'top 88px':'top 72px',end:()=>'+='+innerHeight*(context.conditions.desktop?1.25:.95),pin:'.experience-pin',anticipatePin:1,scrub:.5,onUpdate:self=>scene(Math.min(2,Math.floor(self.progress*3)))});
  gsap.to('.page-progress',{scaleX:1,ease:'none',scrollTrigger:{start:0,end:'max',scrub:.2}});
  gsap.to('.sound-bars i',{scaleY:.35,stagger:{each:.12,repeat:-1,yoyo:true},duration:.65,ease:'sine.inOut',scrollTrigger:{trigger:'.feature-grid',start:'top bottom',end:'bottom top',toggleActions:'play pause resume pause'}});
  return()=>{smoother=null;gsap.set('.story',{clearProps:'all'});};
 });
}else{document.documentElement.classList.add('no-motion');}
document.fonts?.ready.then(()=>window.ScrollTrigger?.refresh());

let demoBusy=false;
$('#demo-power').addEventListener('click',()=>{
 if(demoBusy)return;demoBusy=true;const button=$('#demo-power');button.classList.add('loading');
 $('#demo-state').textContent=tr('در حال پیدا کردن بهترین اتصال','Finding the best connection');$('#demo-time').textContent='•••';
 setTimeout(()=>{$('#demo-state').textContent=tr('در حال اتصال','Connecting');},1000);
 setTimeout(()=>{button.classList.remove('loading');$('#demo-state').textContent=tr('متصل شدی · نمایش نمونه','Connected · demo');$('#demo-time').textContent='00:00:01';demoBusy=false;},2300);
});

const canvas=$('#globe'), ctx=canvas.getContext('2d');let globeVisible=true, angle=-.4, last=0;
const dots=[];
for(let lat=-75;lat<=80;lat+=5){for(let lon=-180;lon<180;lon+=5){dots.push({lat:lat*Math.PI/180,lon:lon*Math.PI/180});}}
let landMask=null;
fetch('/assets/world.json').then(r=>r.json()).then(data=>{landMask=data;drawGlobe();}).catch(()=>{});
function drawGlobe(){
 const size=canvas.clientWidth;if(!size)return;const ratio=Math.min(devicePixelRatio||1,1.5);if(canvas.width!==Math.round(size*ratio)){canvas.width=Math.round(size*ratio);canvas.height=Math.round(size*ratio);}
 ctx.setTransform(ratio,0,0,ratio,0,0);ctx.clearRect(0,0,size,size);const radius=size*.43,cx=size/2,cy=size/2;
 const g=ctx.createRadialGradient(cx-radius*.3,cy-radius*.3,0,cx,cy,radius);g.addColorStop(0,'rgba(215,233,251,.28)');g.addColorStop(1,'rgba(117,168,225,.06)');ctx.fillStyle=g;ctx.beginPath();ctx.arc(cx,cy,radius,0,Math.PI*2);ctx.fill();
 const points=landMask||dots;
 for(const p of points){const lat=p.lat,lon=p.lon+angle;const z=Math.cos(lat)*Math.cos(lon);if(z<0)continue;
  const x=cx+Math.cos(lat)*Math.sin(lon)*radius,y=cy-Math.sin(lat)*radius;ctx.fillStyle=`rgba(66,121,183,${.1+z*.4})`;ctx.beginPath();ctx.arc(x,y,(landMask?1.4:.65)*(.5+z*.5),0,Math.PI*2);ctx.fill();
 }
 ctx.strokeStyle='#aac8e52b';ctx.lineWidth=1;ctx.beginPath();ctx.arc(cx,cy,radius,0,Math.PI*2);ctx.stroke();
}
new IntersectionObserver(entries=>{globeVisible=entries[0].isIntersecting;if(globeVisible)drawGlobe();},{threshold:0}).observe(canvas);
function globeFrame(t){if(globeVisible&&!document.hidden&&t-last>50){if(!reduce.matches)angle+=.002;drawGlobe();last=t;}requestAnimationFrame(globeFrame);}requestAnimationFrame(globeFrame);
window.addEventListener('resize',drawGlobe,{passive:true});
