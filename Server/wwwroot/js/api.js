/**
 * 皓石传奇三 - API 请求封装
 * Zircon Mir3 Server Admin API Client
 */

const API_BASE_URL = window.location.origin;

/**
 * API 请求封装
 */
const api = {
  /**
   * 获取请求头
   * @returns {Headers}
   */
  getHeaders() {
    const headers = new Headers({
      'Content-Type': 'application/json',
    });

    const token = this.getToken();
    if (token) {
      headers.append('Authorization', `Bearer ${token}`);
    }

    return headers;
  },

  /**
   * 获取存储的 Token
   * @returns {string|null}
   */
  getToken() {
    return localStorage.getItem('token') || sessionStorage.getItem('token');
  },

  /**
   * 处理响应
   * @param {Response} response
   * @returns {Promise<any>}
   */
  async handleResponse(response) {
    const contentType = response.headers.get('content-type');
    const isJson = contentType && contentType.includes('application/json');

    if (!response.ok) {
      if (response.status === 401) {
        // Token 过期，尝试刷新
        const refreshed = await this.tryRefreshToken();
        if (!refreshed) {
          // 刷新失败，跳转登录
          this.clearAuth();
          window.location.href = 'index.html';
          throw new Error('登录已过期，请重新登录');
        }
        throw new Error('RETRY'); // 标记需要重试
      }

      const error = isJson ? await response.json() : await response.text();
      throw new Error(error.message || error || `请求失败: ${response.status}`);
    }

    if (isJson) {
      const json = await response.json();
      // 自动解包 AdminApiResponse: {success:true, data:{...}} → data内容
      if (json && json.success && json.data !== undefined) {
        return json.data;
      }
      return json;
    }

    return response.text();
  },

  /**
   * 尝试刷新 Token
   * @returns {Promise<boolean>}
   */
  async tryRefreshToken() {
    const refreshToken = localStorage.getItem('refreshToken') || sessionStorage.getItem('refreshToken');
    if (!refreshToken) {
      return false;
    }

    try {
      const response = await fetch(`${API_BASE_URL}/api/auth/refresh`, {
        method: 'POST',
        headers: { 'Content-Type': 'application/json' },
        body: JSON.stringify({ refreshToken }),
      });

      if (!response.ok) {
        return false;
      }

      const data = await response.json();
      const storage = localStorage.getItem('token') ? localStorage : sessionStorage;
      storage.setItem('token', data.token);
      storage.setItem('refreshToken', data.refreshToken);

      return true;
    } catch {
      return false;
    }
  },

  // ====================================
  // 商城管理
  // ====================================

  /**
   * 获取商店物品列表
   * @returns {Promise<Array>}
   */
  async getStoreItems() {
    return this.get('/api/admin/store');
  },

  /**
   * 添加商店物品
   * @param {object} data - {itemIndex, price, category, stock}
   * @returns {Promise<any>}
   */
  async addStoreItem(data) {
    return this.post('/api/admin/store', data);
  },

  /**
   * 更新商店物品
   * @param {number} id - 商店物品ID
   * @param {object} data - 更新数据
   * @returns {Promise<any>}
   */
  async updateStoreItem(id, data) {
    return this.put(`/api/admin/store/${id}`, data);
  },

  /**
   * 删除商店物品
   * @param {number} id - 商店物品ID
   * @returns {Promise<any>}
   */
  async deleteStoreItem(id) {
    return this.delete(`/api/admin/store/${id}`);
  },

  /**
   * 获取销售记录
   * @param {object} params - {page, pageSize}
   * @returns {Promise<object>}
   */
  async getStoreSales(params = {}) {
    return this.get('/api/admin/store/sales', params);
  },

  // ====================================
  // 元宝管理
  // ====================================

  /**
   * 获取充值记录列表
   * @param {object} params - {page, pageSize}
   * @returns {Promise<object>}
   */
  async getGameGoldPayments(params = {}) {
    return this.get('/api/admin/gamegold', params);
  },

  /**
   * 手动发放元宝
   * @param {object} data - {accountEmail, amount, reason}
   * @returns {Promise<any>}
   */
  async giveGameGold(data) {
    return this.post('/api/admin/gamegold/give', data);
  },

  /**
   * 退款
   * @param {object} data - {paymentId}
   * @returns {Promise<any>}
   */
  async refundGameGold(data) {
    return this.post('/api/admin/gamegold/refund', data);
  },

  /**
   * 获取充值统计
   * @returns {Promise<object>}
   */
  async getGameGoldStats() {
    return this.get('/api/admin/gamegold/stats');
  },

  /**
   * 清除认证信息
   */
  clearAuth() {
    localStorage.removeItem('token');
    localStorage.removeItem('refreshToken');
    localStorage.removeItem('user');
    sessionStorage.removeItem('token');
    sessionStorage.removeItem('refreshToken');
    sessionStorage.removeItem('user');
  },

  /**
   * GET 请求
   * @param {string} endpoint - API 端点
   * @param {object} params - 查询参数
   * @returns {Promise<any>}
   */
  async get(endpoint, params = {}) {
    const url = new URL(`${API_BASE_URL}${endpoint}`);
    Object.keys(params).forEach(key => {
      if (params[key] !== undefined && params[key] !== null) {
        url.searchParams.append(key, params[key]);
      }
    });

    const response = await fetch(url.toString(), {
      method: 'GET',
      headers: this.getHeaders(),
    });

    return this.handleResponse(response);
  },

  /**
   * POST 请求
   * @param {string} endpoint - API 端点
   * @param {object} data - 请求体数据
   * @returns {Promise<any>}
   */
  async post(endpoint, data = {}) {
    const response = await fetch(`${API_BASE_URL}${endpoint}`, {
      method: 'POST',
      headers: this.getHeaders(),
      body: JSON.stringify(data),
    });

    return this.handleResponse(response);
  },

  /**
   * PUT 请求
   * @param {string} endpoint - API 端点
   * @param {object} data - 请求体数据
   * @returns {Promise<any>}
   */
  async put(endpoint, data = {}) {
    const response = await fetch(`${API_BASE_URL}${endpoint}`, {
      method: 'PUT',
      headers: this.getHeaders(),
      body: JSON.stringify(data),
    });

    return this.handleResponse(response);
  },

  /**
   * DELETE 请求
   * @param {string} endpoint - API 端点
   * @returns {Promise<any>}
   */
  async delete(endpoint) {
    const response = await fetch(`${API_BASE_URL}${endpoint}`, {
      method: 'DELETE',
      headers: this.getHeaders(),
    });

    return this.handleResponse(response);
  },

  // ====================================
  // 阵营管理
  // ====================================

  /**
   * 获取阵营列表
   * @returns {Promise<Array>}
   */
  async getFactions() {
    return this.get('/api/admin/factions');
  },

  /**
   * 更新阵营信息
   * @param {string} id - 阵营ID
   * @param {object} data - 阵营数据
   * @returns {Promise<any>}
   */
  async updateFaction(id, data) {
    return this.put(`/api/admin/factions/${id}`, data);
  },

  // ====================================
  // 城堡攻城
  // ====================================

  /**
   * 获取城堡列表
   * @returns {Promise<Array>}
   */
  async getCastles() {
    return this.get('/api/admin/castles');
  },

  /**
   * 获取攻城日程
   * @returns {Promise<Array>}
   */
  async getCastleSieges() {
    return this.get('/api/admin/castles/sieges');
  },

  // ====================================
  // 英雄管理
  // ====================================

  /**
   * 获取英雄模板列表
   * @returns {Promise<Array>}
   */
  async getHeroes() {
    return this.get('/api/admin/heroes');
  },

  /**
   * 更新英雄模板
   * @param {string} id - 英雄模板ID
   * @param {object} data - 模板数据
   * @returns {Promise<any>}
   */
  async updateHero(id, data) {
    return this.put(`/api/admin/heroes/${id}`, data);
  },

  // ====================================
  // 假人管理
  // ====================================

  /**
   * 获取假人状态
   * @returns {Promise<object>}
   */
  async getBotStatus() {
    return this.get('/api/admin/bots/status');
  },

  /**
   * 设置假人数量
   * @param {number} count - 假人数量
   * @returns {Promise<any>}
   */
  async setBotCount(count) {
    return this.post('/api/admin/bots/count', { count });
  },

  /**
   * 切换自动增减
   * @param {boolean} enabled - 是否启用
   * @returns {Promise<any>}
   */
  async toggleBotAuto(enabled) {
    return this.post('/api/admin/bots/auto', { enabled });
  },

  // ====================================
  // 脚本管理
  // ====================================

  /**
   * 获取脚本列表（文件树）
   * @returns {Promise<Array>}
   */
  async getScripts() {
    return this.get('/api/admin/scripts');
  },

  /**
   * 获取单个脚本内容
   * @param {string} path - 脚本文件路径
   * @returns {Promise<string>}
   */
  async getScript(path) {
    return this.get(`/api/admin/scripts/${encodeURIComponent(path)}`);
  },

  /**
   * 保存脚本
   * @param {string} path - 脚本文件路径
   * @param {string} content - 脚本内容
   * @returns {Promise<any>}
   */
  async saveScript(path, content) {
    return this.put(`/api/admin/scripts/${encodeURIComponent(path)}`, { content });
  },

  /**
   * 检查脚本语法
   * @param {string} content - 脚本内容
   * @returns {Promise<object>}
   */
  async checkSyntax(content) {
    return this.post('/api/admin/scripts/check', { content });
  },

  // ====================================
  // 数据库管理
  // ====================================

  /**
   * 获取数据库状态
   * @returns {Promise<object>}
   */
  async getDbStatus() {
    return this.get('/api/admin/database');
  },

  /**
   * 切换数据库
   * @param {number} index - 数据库索引
   * @returns {Promise<any>}
   */
  async switchDb(index = null) {
    if (index !== null) {
      return this.post('/api/admin/database/switch', { index });
    }
    return this.post('/api/admin/database/switch');
  },

  /**
   * 备份数据库
   * @returns {Promise<any>}
   */
  async backupDb(label) {
    const body = label ? { label } : {};
    return this.post('/api/admin/database/backup', body);
  },

  /**
   * 设置写入模式
   * @param {string} mode - 写入模式
   * @returns {Promise<any>}
   */
  async setDbMode(mode) {
    return this.post('/api/admin/database/mode', { mode });
  },

  // ====================================
  // GM 命令管理
  // ====================================

  /**
   * 获取GM命令列表
   * @returns {Promise<Array>}
   */
  async getCommands() {
    return this.get('/api/admin/commands');
  },

  /**
   * 启用/禁用GM命令
   * @param {string} id - 命令ID
   * @param {boolean} enabled - 是否启用
   * @returns {Promise<any>}
   */
  async toggleCommand(id, enabled) {
    return this.post(`/api/admin/commands/${id}/toggle`, { enabled });
  },

  /**
   * 更新GM命令权限等级
   * @param {string} id - 命令ID
   * @param {string} permission - 权限等级
   * @returns {Promise<any>}
   */
  async updateCommandPerm(id, permission) {
    return this.post(`/api/admin/commands/${id}/permission`, { permission });
  },

  /**
   * 获取GM命令审计日志
   * @returns {Promise<Array>}
   */
  async getAuditLog() {
    return this.get('/api/admin/commands/audit');
  },

  // ====================================
  // 配置管理
  // ====================================

  /**
   * 获取配置
   * @param {string} key - 配置键（可选，不传则获取全部）
   * @returns {Promise<object>}
   */
  async getConfig(key) {
    const params = key ? { key } : {};
    return this.get('/api/admin/config', params);
  },

  /**
   * 更新配置
   * @param {string} key - 配置键
   * @param {any} value - 配置值
   * @returns {Promise<any>}
   */
  async updateConfig(key, value) {
    return this.put(`/api/admin/config/${encodeURIComponent(key)}`, { value });
  },

  /**
   * 保存配置（批量）
   * @param {object} configs - 配置键值对
   * @returns {Promise<any>}
   */
  async saveConfig(configs) {
    return this.post('/api/admin/config/save', configs);
  },

  // ====================================
  // 插件管理
  // ====================================

  /**
   * 获取插件列表
   * @returns {Promise<Array>}
   */
  async getPlugins() {
    return this.get('/api/admin/plugins');
  },

  /**
   * 切换插件启用/禁用
   * @param {string} id - 插件ID
   * @param {boolean} enabled - 是否启用
   * @returns {Promise<any>}
   */
  async togglePlugin(id, enabled) {
    return this.post('/api/admin/plugins/toggle', { id, enabled });
  },

  // ====================================
  // 假人聊天模板
  // ====================================

  /**
   * 保存假人聊天模板
   * @param {string[]} templates - 聊天模板数组
   * @returns {Promise<any>}
   */
  async saveBotTemplates(templates) {
    return this.post('/api/admin/bots/templates', { templates });
  },

  // ====================================
  // 数据库备份恢复
  // ====================================

  /**
   * 从备份恢复数据库
   * @param {string} id - 备份ID
   * @returns {Promise<any>}
   */
  async restoreBackup(id) {
    return this.post('/api/admin/database/restore', { id });
  },

  async saveBotTemplates(templates) {
    return this.post('/api/admin/bots/templates', { templates });
  },

  // ====================================
  // 在线玩家
  // ====================================

  /**
   * 获取在线玩家列表
   * @returns {Promise<Array>}
   */
  async getOnlinePlayers() {
    return this.get('/api/admin/players/online');
  },

  // ====================================
  // 游戏数据（物品/怪物/技能）
  // ====================================

  /**
   * 获取物品列表
   * @param {object} params - 分页/搜索参数
   * @returns {Promise<object>}
   */
  async getItems(params = {}) {
    return this.get('/api/admin/items', params);
  },

  /**
   * 获取怪物列表
   * @param {object} params - 分页/搜索参数
   * @returns {Promise<object>}
   */
  async getMonsters(params = {}) {
    return this.get('/api/admin/monsters', params);
  },

  /**
   * 获取技能列表
   * @param {object} params - 分页/搜索参数
   * @returns {Promise<object>}
   */
  async getSkills(params = {}) {
    return this.get('/api/admin/skills', params);
  },

  // ====================================
  // 账号管理
  // ====================================

  /**
   * 获取账号列表（分页/搜索）
   * @param {object} params - 分页/搜索参数
   * @returns {Promise<object>}
   */
  async getAccounts(params = {}) {
    return this.get('/api/admin/accounts', params);
  },

  /**
   * 删除账号
   * @param {string} email - 账号邮箱
   * @returns {Promise<any>}
   */
  async deleteAccount(email) {
    return this.delete(`/api/admin/accounts/${encodeURIComponent(email)}`);
  },

  // ====================================
  // 角色管理
  // ====================================

  /**
   * 获取角色列表（分页/搜索）
   * @param {object} params - 分页/搜索参数
   * @returns {Promise<object>}
   */
  async getCharacters(params = {}) {
    return this.get('/api/admin/characters', params);
  },

  /**
   * 删除角色
   * @param {string} name - 角色名
   * @returns {Promise<any>}
   */
  async deleteCharacter(name) {
    return this.delete(`/api/admin/characters/${encodeURIComponent(name)}`);
  },

  /**
   * 获取角色详情
   * @param {string} name - 角色名
   * @returns {Promise<object>}
   */
  async getCharacterDetail(name) {
    return this.get(`/api/admin/characters/${encodeURIComponent(name)}`);
  },

  // ====================================
  // 日志管理
  // ====================================

  /**
   * 获取系统日志
   * @param {number} lines - 获取的行数
   * @returns {Promise<object>}
   */
  async getLogs(lines = 100) {
    return this.get('/api/admin/logs', { lines });
  },

  /**
   * 清空日志
   * @returns {Promise<object>}
   */
  async clearLogs() {
    return this.delete('/api/admin/logs');
  },

  // ====================================
  // SSE 订阅（仪表盘实时刷新）
  // ====================================

  /**
   * 订阅仪表盘实时数据
   * @param {function} callback - 收到数据时的回调函数
   * @returns {EventSource} - EventSource 实例
   */
  subscribeDashboard(callback) {
    const token = this.getToken();
    const url = `${API_BASE_URL}/api/admin/stream/dashboard?token=${encodeURIComponent(token)}`;
    const es = new EventSource(url);

    es.onmessage = (event) => {
      try {
        const data = JSON.parse(event.data);
        callback(data);
      } catch (err) {
        console.error('SSE 数据解析失败:', err);
      }
    };

    es.onerror = () => {
      console.warn('SSE 连接异常，5秒后重试...');
      es.close();
      setTimeout(() => {
        this.subscribeDashboard(callback);
      }, 5000);
    };

    return es;
  },
};

// 导出（如果使用模块）
if (typeof module !== 'undefined' && module.exports) {
  module.exports = api;
}
