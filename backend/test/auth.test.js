import assert from 'node:assert/strict';
import { afterEach, beforeEach, describe, it } from 'node:test';
import { loadConfig } from '../src/config.js';
import { startTestServer } from './helpers.js';

describe('auth', () => {
  let api;

  beforeEach(async () => {
    api = await startTestServer();
  });

  afterEach(async () => {
    await api.close();
  });

  it('registers an account and returns a usable token', async () => {
    const response = await api.request('POST', '/auth/register', { body: { username: 'hero_one', password: 'correct horse' } });

    assert.equal(response.status, 201);
    assert.equal(response.body.account.username, 'hero_one');

    const characters = await api.request('GET', '/characters', { token: response.body.token });
    assert.equal(characters.status, 200);
    assert.deepEqual(characters.body.characters, []);
  });

  it('never stores or returns the plain password', async () => {
    const response = await api.request('POST', '/auth/register', { body: { username: 'hero_one', password: 'correct horse' } });
    const stored = await api.store.findAccountByUsername('hero_one');

    assert.equal(JSON.stringify(response.body).includes('correct horse'), false);
    assert.notEqual(stored.passwordHash, 'correct horse');
    assert.match(stored.passwordHash, /^\$2[aby]\$/);
  });

  it('rejects a username that differs only by case', async () => {
    await api.register('Hero_One');
    const response = await api.request('POST', '/auth/register', { body: { username: 'hero_one', password: 'another password' } });

    assert.equal(response.status, 409);
    assert.equal(response.body.error.code, 'username_taken');
  });

  it('rejects malformed usernames and short passwords', async () => {
    const badName = await api.request('POST', '/auth/register', { body: { username: 'a b', password: 'correct horse' } });
    const badPassword = await api.request('POST', '/auth/register', { body: { username: 'hero_one', password: 'short' } });
    const missing = await api.request('POST', '/auth/register', { body: {} });

    assert.equal(badName.body.error.code, 'invalid_username');
    assert.equal(badPassword.body.error.code, 'invalid_password');
    assert.equal(missing.status, 400);
  });

  it('logs in with the right password and rejects the wrong one', async () => {
    await api.register('hero_one', 'correct horse');
    const good = await api.request('POST', '/auth/login', { body: { username: 'HERO_ONE', password: 'correct horse' } });
    const bad = await api.request('POST', '/auth/login', { body: { username: 'hero_one', password: 'wrong password' } });

    assert.equal(good.status, 200);
    assert.ok(good.body.token);
    assert.equal(bad.status, 401);
  });

  it('gives the same answer for an unknown user and a wrong password', async () => {
    await api.register('hero_one', 'correct horse');
    const unknown = await api.request('POST', '/auth/login', { body: { username: 'nobody_here', password: 'correct horse' } });
    const wrong = await api.request('POST', '/auth/login', { body: { username: 'hero_one', password: 'wrong password' } });

    assert.equal(unknown.status, 401);
    assert.deepEqual(unknown.body, wrong.body);
  });

  it('rejects missing, malformed and forged tokens', async () => {
    const missing = await api.request('GET', '/characters');
    const malformed = await api.request('GET', '/characters', { token: 'not-a-token' });
    const forged = await api.request('GET', '/characters', {
      token: 'eyJhbGciOiJub25lIiwidHlwIjoiSldUIn0.eyJzdWIiOiJhZG1pbiJ9.'
    });

    assert.equal(missing.status, 401);
    assert.equal(malformed.status, 401);
    assert.equal(forged.status, 401);
  });

  it('rate limits repeated auth attempts from one address', async () => {
    await api.close();
    api = await startTestServer({ authRateLimit: { windowMs: 60_000, max: 3 } });
    const statuses = [];

    for (let i = 0; i < 5; i++) {
      const response = await api.request('POST', '/auth/login', { body: { username: 'hero_one', password: 'wrong password' } });
      statuses.push(response.status);
    }

    assert.deepEqual(statuses, [401, 401, 401, 429, 429]);

    api.clock.time += 61_000;
    const afterWindow = await api.request('POST', '/auth/login', { body: { username: 'hero_one', password: 'wrong password' } });
    assert.equal(afterWindow.status, 401);
  });

  it('answers invalid JSON with a 400 instead of crashing', async () => {
    const response = await api.request('POST', '/auth/login', { raw: '{"username":' });

    assert.equal(response.status, 400);
    assert.equal(response.body.error.code, 'invalid_json');
  });

  it('refuses to start in production with the development secrets', () => {
    assert.throws(() => loadConfig({ NODE_ENV: 'production' }), /must be set in production/);
    assert.doesNotThrow(() => loadConfig({ NODE_ENV: 'production', JWT_SECRET: 'a', SERVER_SECRET: 'b' }));
  });
});
