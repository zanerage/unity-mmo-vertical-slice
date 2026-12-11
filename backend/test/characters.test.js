import assert from 'node:assert/strict';
import { afterEach, beforeEach, describe, it } from 'node:test';
import { startTestServer } from './helpers.js';

describe('characters', () => {
  let api;
  let token;

  beforeEach(async () => {
    api = await startTestServer();
    token = await api.register();
  });

  afterEach(async () => {
    await api.close();
  });

  it('creates a character with a normalized name and starting state', async () => {
    const response = await api.request('POST', '/characters', { token, body: { name: 'aLDRIC', classId: 'mage' } });

    assert.equal(response.status, 201);
    assert.equal(response.body.character.name, 'Aldric');
    assert.equal(response.body.character.classId, 'mage');
    assert.equal(response.body.character.level, 1);
    assert.equal(response.body.character.hasSpawned, false);
    assert.equal('accountId' in response.body.character, false);
  });

  it('rejects names with digits, spaces, bad length or reserved words', async () => {
    for (const name of ['Al', 'Aldric99', 'Sir Aldric', 'Abcdefghijklmnopq', 'Admin', '']) {
      const response = await api.request('POST', '/characters', { token, body: { name } });
      assert.equal(response.status, 400, name);
    }
  });

  it('rejects an unknown class', async () => {
    const response = await api.request('POST', '/characters', { token, body: { name: 'Aldric', classId: 'necromancer' } });

    assert.equal(response.body.error.code, 'invalid_class');
  });

  it('keeps character names unique across accounts, ignoring case', async () => {
    await api.createCharacter(token, 'Aldric');
    const otherToken = await api.register('hero_two');
    const response = await api.request('POST', '/characters', { token: otherToken, body: { name: 'ALDRIC' } });

    assert.equal(response.status, 409);
    assert.equal(response.body.error.code, 'name_taken');
  });

  it('enforces the per-account character limit', async () => {
    await api.close();
    api = await startTestServer({ maxCharactersPerAccount: 2 });
    token = await api.register();
    await api.createCharacter(token, 'Aldric');
    await api.createCharacter(token, 'Brenna');
    const response = await api.request('POST', '/characters', { token, body: { name: 'Corwin' } });

    assert.equal(response.status, 409);
    assert.equal(response.body.error.code, 'character_limit');
  });

  it('lists only the characters of the signed-in account', async () => {
    await api.createCharacter(token, 'Aldric');
    const otherToken = await api.register('hero_two');
    await api.createCharacter(otherToken, 'Brenna');
    const response = await api.request('GET', '/characters', { token });

    assert.deepEqual(response.body.characters.map((character) => character.name), ['Aldric']);
  });

  it('deletes an owned character and frees its name', async () => {
    const character = await api.createCharacter(token, 'Aldric');
    const deleted = await api.request('DELETE', `/characters/${character.id}`, { token });
    const recreated = await api.request('POST', '/characters', { token, body: { name: 'Aldric' } });

    assert.equal(deleted.status, 204);
    assert.equal(recreated.status, 201);
  });

  it('does not let one account delete another account\'s character', async () => {
    const character = await api.createCharacter(token, 'Aldric');
    const otherToken = await api.register('hero_two');
    const response = await api.request('DELETE', `/characters/${character.id}`, { token: otherToken });
    const stillThere = await api.request('GET', '/characters', { token });

    assert.equal(response.status, 404);
    assert.equal(stillThere.body.characters.length, 1);
  });
});
