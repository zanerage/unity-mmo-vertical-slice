import assert from 'node:assert/strict';
import { afterEach, beforeEach, describe, it } from 'node:test';
import { SERVER_SECRET, startTestServer } from './helpers.js';

const validState = () => ({
  level: 4,
  experience: 320,
  gold: 57,
  health: 88.5,
  mana: 40,
  position: { x: 12.5, y: 0, z: -7.25 }
});

describe('sessions and game server endpoints', () => {
  let api;
  let token;
  let character;

  beforeEach(async () => {
    api = await startTestServer();
    token = await api.register();
    character = await api.createCharacter(token, 'Aldric');
  });

  afterEach(async () => {
    await api.close();
  });

  it('issues a ticket that the game server can exchange for the character', async () => {
    const ticket = await api.createTicket(token, character.id);
    const response = await api.request('POST', '/server/sessions/validate', { serverSecret: SERVER_SECRET, body: { ticket } });

    assert.equal(response.status, 200);
    assert.equal(response.body.character.id, character.id);
    assert.equal(response.body.character.name, 'Aldric');
    assert.ok(response.body.accountId);
  });

  it('refuses a ticket for a character owned by another account', async () => {
    const otherToken = await api.register('hero_two');
    const response = await api.request('POST', '/sessions', { token: otherToken, body: { characterId: character.id } });

    assert.equal(response.status, 403);
  });

  it('accepts each ticket only once', async () => {
    const ticket = await api.createTicket(token, character.id);
    const first = await api.request('POST', '/server/sessions/validate', { serverSecret: SERVER_SECRET, body: { ticket } });
    const second = await api.request('POST', '/server/sessions/validate', { serverSecret: SERVER_SECRET, body: { ticket } });

    assert.equal(first.status, 200);
    assert.equal(second.status, 401);
  });

  it('rejects an expired ticket', async () => {
    const ticket = await api.createTicket(token, character.id);
    api.clock.time += 61_000;
    const response = await api.request('POST', '/server/sessions/validate', { serverSecret: SERVER_SECRET, body: { ticket } });

    assert.equal(response.status, 401);
  });

  it('rejects a ticket whose character was deleted meanwhile', async () => {
    const ticket = await api.createTicket(token, character.id);
    await api.request('DELETE', `/characters/${character.id}`, { token });
    const response = await api.request('POST', '/server/sessions/validate', { serverSecret: SERVER_SECRET, body: { ticket } });

    assert.equal(response.status, 401);
  });

  it('keeps game server endpoints closed to players', async () => {
    const ticket = await api.createTicket(token, character.id);
    const noSecret = await api.request('POST', '/server/sessions/validate', { body: { ticket } });
    const wrongSecret = await api.request('POST', '/server/sessions/validate', { serverSecret: 'guess', body: { ticket } });
    const playerToken = await api.request('PUT', `/server/characters/${character.id}/state`, { token, body: validState() });

    assert.equal(noSecret.status, 401);
    assert.equal(wrongSecret.status, 401);
    assert.equal(playerToken.status, 401);
  });

  it('saves character state from the game server and returns it on the next login', async () => {
    const saved = await api.request('PUT', `/server/characters/${character.id}/state`, { serverSecret: SERVER_SECRET, body: validState() });
    const listed = await api.request('GET', '/characters', { token });

    assert.equal(saved.status, 200);
    assert.equal(listed.body.characters[0].level, 4);
    assert.equal(listed.body.characters[0].gold, 57);
    assert.equal(listed.body.characters[0].hasSpawned, true);
    assert.deepEqual(listed.body.characters[0].position, { x: 12.5, y: 0, z: -7.25 });
  });

  it('rejects state with out-of-range or non-numeric values', async () => {
    const cases = [
      { ...validState(), level: 0 },
      { ...validState(), level: 2.5 },
      { ...validState(), gold: -1 },
      { ...validState(), experience: 'lots' },
      { ...validState(), position: { x: 1e9, y: 0, z: 0 } },
      { ...validState(), position: undefined }
    ];

    for (const body of cases) {
      const response = await api.request('PUT', `/server/characters/${character.id}/state`, { serverSecret: SERVER_SECRET, body });
      assert.equal(response.status, 400, JSON.stringify(body));
    }
  });

  it('ignores fields the game server is not allowed to change', async () => {
    const body = { ...validState(), name: 'Hacked', accountId: 'someone-else' };
    await api.request('PUT', `/server/characters/${character.id}/state`, { serverSecret: SERVER_SECRET, body });
    const stored = await api.store.findCharacter(character.id);

    assert.equal(stored.name, 'Aldric');
    assert.notEqual(stored.accountId, 'someone-else');
  });

  it('answers 404 when saving an unknown character', async () => {
    const response = await api.request('PUT', '/server/characters/does-not-exist/state', { serverSecret: SERVER_SECRET, body: validState() });

    assert.equal(response.status, 404);
  });

  it('reports health and the active storage kind', async () => {
    const response = await api.request('GET', '/health');

    assert.deepEqual(response.body, { status: 'ok', storage: 'memory' });
  });
});
