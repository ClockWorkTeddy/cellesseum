const { spawn } = require('node:child_process');
const browser = spawn('C:\\Program Files\\Google\\Chrome\\Application\\chrome.exe', [
  '--headless=new', '--disable-gpu', '--no-first-run', '--remote-debugging-port=18544',
  '--user-data-dir=D:\\Work\\Celleseum\\session-state\\files\\browser-benchmark\\chrome-profile', 'about:blank'
], { stdio: 'ignore' });
const sleep = ms => new Promise(resolve => setTimeout(resolve, ms));
(async () => {
  let targets;
  for (let i = 0; i < 100; i++) {
    try { targets = await (await fetch('http://127.0.0.1:18544/json/list')).json(); break; } catch { await sleep(200); }
  }
  if (!targets) throw new Error('Chrome debugging endpoint did not start');
  const ws = new WebSocket(targets.find(t => t.type === 'page').webSocketDebuggerUrl);
  await new Promise((resolve, reject) => { ws.onopen = resolve; ws.onerror = reject; });
  let id = 0;
  const pending = new Map();
  ws.onmessage = event => {
    const message = JSON.parse(event.data);
    if (pending.has(message.id)) {
      const {resolve, reject} = pending.get(message.id); pending.delete(message.id);
      if (message.error) reject(new Error(JSON.stringify(message.error))); else resolve(message.result);
    }
  };
  const call = (method, params = {}) => new Promise((resolve, reject) => {
    const n = ++id; pending.set(n, {resolve, reject}); ws.send(JSON.stringify({id:n, method, params}));
  });
  for (let run = 1; run <= 4; run++) {
    await call('Page.navigate', {url:'http://127.0.0.1:18543/?compressed=' + (run % 2)});
    await sleep(1000);
    const start = Date.now();
    let value = '';
    while (Date.now() - start < 180000) {
      const result = await call('Runtime.evaluate', {expression:'document.getElementById("status")?.textContent || ""', returnByValue:true});
      value = result.result.value || '';
      if (value.startsWith('DONE') || value.startsWith('ERROR')) break;
      await sleep(250);
    }
    console.log(`run=${run} ${value || 'TIMEOUT'} wall_s=${((Date.now() - start)/1000).toFixed(3)}`);
    if (!value.startsWith('DONE')) throw new Error('Benchmark did not complete');
  }
  await call('Browser.close').catch(() => {});
  ws.close();
})().catch(err => { console.error(err); browser.kill(); process.exitCode = 1; });
