/**
 * 皓石传奇三 H5 游戏客户端
 * WebSocket 连接到 :7100/ws?type=h5
 * 使用二进制协议与服务器通信
 */

const WS_URL = `ws://${location.hostname}:7100/ws?type=h5`;
let ws = null;
let connected = false;
let gameState = {
  account: null,
  character: null,
  characters: [],
  hp: 100, maxHp: 100,
  mp: 50, maxMp: 50,
  level: 1,
  className: '',
  map: '',
  x: 0, y: 0,
  gold: 0
};

// ==================== WebSocket ====================

function connectWS() {
  showScreen('login-screen');
  document.getElementById('login-error').textContent = '';

  ws = new WebSocket(WS_URL);
  ws.binaryType = 'arraybuffer';

  ws.onopen = () => {
    console.log('WebSocket 已连接');
    connected = true;
    addChat('系统', '已连接到服务器');
  };

  ws.onmessage = (event) => {
    const data = event.data;
    if (typeof data === 'string') {
      try {
        handleJsonMessage(JSON.parse(data));
      } catch (e) {
        addChat('系统', data);
      }
    } else {
      handleBinaryMessage(new Uint8Array(data));
    }
  };

  ws.onclose = () => {
    connected = false;
    addChat('系统', '与服务器断开连接');
    showScreen('login-screen');
    document.getElementById('login-error').textContent = '连接断开，请重新登录';
  };

  ws.onerror = (e) => {
    console.error('WebSocket 错误:', e);
    document.getElementById('login-error').textContent = '无法连接到游戏服务器';
  };
}

function handleJsonMessage(msg) {
  switch (msg.t) {
    case 'login_result':
      if (msg.d?.success) {
        gameState.account = msg.d;
        addChat('系统', '登录成功，加载角色列表...');
        loadCharList(msg.d.characters || []);
      } else {
        document.getElementById('login-error').textContent = msg.d?.message || '登录失败';
      }
      break;

    case 'char_list':
      loadCharList(msg.d || []);
      break;

    case 'chat':
      addChat(msg.d?.name || '系统', msg.d?.message || msg.d?.text || '');
      break;

    case 'spawn':
    case 'move':
    case 'stats':
    case 'hp':
      updateGameState(msg.d);
      break;

    case 'mapChange':
      gameState.map = msg.d?.mapName || '';
      updateUI();
      break;

    case 'lvl':
      gameState.level = msg.d?.level || gameState.level;
      updateUI();
      break;

    default:
      console.log('未处理消息:', msg);
  }
}

function handleBinaryMessage(data) {
  // 简化处理：将二进制数据转为hex用于调试
  console.log('二进制数据:', data.length, 'bytes');
  if (data.length < 4) return;

  // 尝试读取简单包头
  const view = new DataView(data.buffer);
  const pktLen = view.getUint16(0, true);
  const pktType = view.getUint16(2, true);
  console.log('包长度:', pktLen, '类型:', pktType);
}

function send(data) {
  if (!ws || ws.readyState !== WebSocket.OPEN) return;
  if (typeof data === 'string') {
    ws.send(data);
  } else {
    ws.send(data);
  }
}

function sendJson(obj) {
  send(JSON.stringify(obj));
}

function sendBinary(buffer) {
  send(buffer);
}

// ==================== 登录 ====================

function doLogin() {
  const email = document.getElementById('login-email').value.trim();
  const pass = document.getElementById('login-pass').value.trim();
  if (!email || !pass) {
    document.getElementById('login-error').textContent = '请输入邮箱和密码';
    return;
  }

  document.getElementById('login-error').textContent = '连接中...';

  if (!connected) {
    connectWS();
    // 等待连接
    const check = setInterval(() => {
      if (connected) {
        clearInterval(check);
        sendLogin(email, pass);
      }
    }, 200);
    setTimeout(() => clearInterval(check), 10000);
  } else {
    sendLogin(email, pass);
  }
}

function sendLogin(email, password) {
  // 发送登录请求（JSON格式，适配WebSocket的文本消息协议）
  sendJson({ t: 'login', d: { email, password } });
  document.getElementById('login-error').textContent = '登录中...';
}

// ==================== 角色 ====================

function loadCharList(chars) {
  gameState.characters = chars;
  showScreen('char-screen');
  const list = document.getElementById('char-list');
  const icons = ['⚔️', '🔮', '✨', '🗡️'];
  const classNames = ['战士', '法师', '道士', '刺客'];

  list.innerHTML = chars.map(c => `
    <div class="char-card" onclick="selectChar(${c.index})">
      <div class="class-icon">${icons[c.class] || '👤'}</div>
      <h3>${c.name}</h3>
      <p>${classNames[c.class] || '未知'} Lv.${c.level}</p>
      <p>${c.map || '比奇城'}</p>
    </div>
  `).join('');

  if (chars.length === 0) {
    document.getElementById('create-form').style.display = 'block';
  }
}

function selectChar(index) {
  sendJson({ t: 'select_char', d: { index } });
}

function createChar() {
  document.getElementById('create-form').style.display = 'block';
}

function cancelCreate() {
  document.getElementById('create-form').style.display = 'none';
}

function submitCreateChar() {
  const name = document.getElementById('char-name').value.trim();
  const cls = parseInt(document.getElementById('char-class').value);
  const gender = parseInt(document.getElementById('char-gender').value);
  if (!name) { alert('请输入角色名'); return; }
  sendJson({ t: 'create_char', d: { name, class: cls, gender } });
}

// ==================== 游戏 ====================

function enterGame(charData) {
  gameState.character = charData;
  gameState.level = charData.level || 1;
  gameState.className = charData.className || '';
  gameState.hp = charData.hp || charData.maxHp || 100;
  gameState.maxHp = charData.maxHp || 100;
  gameState.mp = charData.mp || charData.maxMp || 50;
  gameState.maxMp = charData.maxMp || 50;

  showScreen('game-screen');
  document.getElementById('connecting').style.display = 'none';
  updateUI();
  startGameLoop();
}

function showScreen(id) {
  document.querySelectorAll('.screen').forEach(s => s.classList.remove('active'));
  const screen = document.getElementById(id);
  if (screen) screen.classList.add('active');
}

function updateUI() {
  document.getElementById('char-name-display').textContent = gameState.character?.name || '--';
  document.getElementById('char-level').textContent = gameState.level;
  document.getElementById('char-class-display').textContent = gameState.className;
  document.getElementById('location-display').textContent = gameState.map || '未知';

  const hpPct = Math.max(0, gameState.hp / gameState.maxHp * 100);
  const mpPct = Math.max(0, gameState.mp / gameState.maxMp * 100);
  document.getElementById('hp-fill').style.width = hpPct + '%';
  document.getElementById('mp-fill').style.width = mpPct + '%';
  document.getElementById('hp-text').textContent = `${gameState.hp}/${gameState.maxHp}`;
  document.getElementById('mp-text').textContent = `${gameState.mp}/${gameState.maxMp}`;
}

function updateGameState(data) {
  if (!data) return;
  if (data.name) gameState.character = { ...gameState.character, name: data.name };
  if (data.level) gameState.level = data.level;
  if (data.hp !== undefined) gameState.hp = data.hp;
  if (data.maxHp) gameState.maxHp = data.maxHp;
  if (data.mp !== undefined) gameState.mp = data.mp;
  if (data.maxMp) gameState.maxMp = data.maxMp;
  if (data.mapName) gameState.map = data.mapName;
  if (data.x) gameState.x = data.x;
  if (data.y) gameState.y = data.y;
  updateUI();
}

// ==================== 聊天 ====================

function addChat(name, msg) {
  const box = document.getElementById('chat-box');
  const div = document.createElement('div');
  div.innerHTML = `<span style="color:#f0c040;">[${name}]</span> ${msg}`;
  box.appendChild(div);
  box.scrollTop = box.scrollHeight;
  if (box.children.length > 50) box.removeChild(box.firstChild);
}

function sendChat() {
  const input = document.getElementById('chat-input');
  const text = input.value.trim();
  if (!text) return;
  sendJson({ t: 'chat', d: { message: text } });
  input.value = '';
}

// ==================== 命令 ====================

function sendPacket(type) {
  switch (type) {
    case 'attack':
      sendJson({ t: 'attack' });
      break;
    case 'pickup':
      sendJson({ t: 'pickup' });
      break;
    case 'logout':
      sendJson({ t: 'logout' });
      ws?.close();
      showScreen('login-screen');
      break;
  }
}

// ==================== 游戏循环 / 简易渲染 ====================

function startGameLoop() {
  const canvas = document.getElementById('game-canvas');
  const ctx = canvas.getContext('2d');
  canvas.width = window.innerWidth;
  canvas.height = window.innerHeight;

  function draw() {
    ctx.clearRect(0, 0, canvas.width, canvas.height);

    // 简易地图背景
    ctx.fillStyle = '#1a2a1a';
    ctx.fillRect(0, 0, canvas.width, canvas.height);

    // 网格
    ctx.strokeStyle = 'rgba(255,255,255,0.03)';
    ctx.lineWidth = 1;
    const gridSize = 32;
    for (let x = 0; x < canvas.width; x += gridSize) {
      ctx.beginPath(); ctx.moveTo(x, 0); ctx.lineTo(x, canvas.height); ctx.stroke();
    }
    for (let y = 0; y < canvas.height; y += gridSize) {
      ctx.beginPath(); ctx.moveTo(0, y); ctx.lineTo(canvas.width, y); ctx.stroke();
    }

    // 玩家（中心点）
    const cx = canvas.width / 2;
    const cy = canvas.height / 2;
    ctx.fillStyle = '#f0c040';
    ctx.beginPath();
    ctx.arc(cx, cy, 12, 0, Math.PI * 2);
    ctx.fill();
    ctx.fillStyle = '#000';
    ctx.font = '12px Microsoft YaHei';
    ctx.textAlign = 'center';
    ctx.fillText(gameState.character?.name || '玩家', cx, cy - 18);

    requestAnimationFrame(draw);
  }

  draw();
}

// ==================== 初始化 ====================

window.addEventListener('load', () => {
  connectWS();
});

window.addEventListener('resize', () => {
  const canvas = document.getElementById('game-canvas');
  if (canvas) { canvas.width = window.innerWidth; canvas.height = window.innerHeight; }
});
