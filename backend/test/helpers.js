import { createApp } from '../src/app.js';
import { loadConfig } from '../src/config.js';
import { createMemoryStore } from '../src/store/memoryStore.js';

export const SERVER_SECRET = 'test-server-secret';

export async function startTestServer(overrides = {}) {
  const clock = { time: 1_700_000_000_000 };
  const config = {
    ...loadConfig({}),
    jwtSecret: 'test-jwt-secret',
    serverSecret: SERVER_SECRET,
    bcryptRounds: 4,
    authRateLimit: { windowMs: 60_000, max: 1000 },
    ...overrides
  };
  const store = createMemoryStore();
  const app = createApp({ config, store, now: () => clock.time });
  const server = await new Promise((resolve) => {
    const listener = app.listen(0, '127.0.0.1', () => resolve(listener));
  });
  const baseUrl = `http://127.0.0.1:${server.address().port}`;

  async function request(method, path, { body, token, serverSecret, raw } = {}) {
    const headers = {};

    if (body !== undefined || raw !== undefined) {
      headers['content-type'] = 'application/json';
    }

    if (token) {
      headers.authorization = `Bearer ${token}`;
    }

    if (serverSecret) {
      headers['x-server-secret'] = serverSecret;
    }

    const response = await fetch(baseUrl + path, {
      method,
      headers,
      body: raw !== undefined ? raw : body !== undefined ? JSON.stringify(body) : undefined
    });
    const text = await response.text();
    return { status: response.status, body: text ? JSON.parse(text) : null, headers: response.headers };
  }

  async function register(username = 'hero_one', password = 'correct horse') {
    const response = await request('POST', '/auth/register', { body: { username, password } });
    return response.body.token;
  }

  async function createCharacter(token, name = 'Aldric', classId = 'warrior') {
    const response = await request('POST', '/characters', { token, body: { name, classId } });
    return response.body.character;
  }

  async function createTicket(token, characterId) {
    const response = await request('POST', '/sessions', { token, body: { characterId } });
    return response.body.ticket;
  }

  return {
    clock,
    store,
    request,
    register,
    createCharacter,
    createTicket,
    close: () => new Promise((resolve) => server.close(resolve))
  };
}
