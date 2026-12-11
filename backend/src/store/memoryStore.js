import crypto from 'node:crypto';
import { newCharacterDefaults } from './characterDefaults.js';

export function createMemoryStore() {
  const accounts = new Map();
  const accountsByName = new Map();
  const characters = new Map();
  const charactersByName = new Map();
  const tickets = new Map();
  const clone = (value) => (value ? structuredClone(value) : null);

  return {
    kind: 'memory',

    async createAccount({ username, passwordHash }) {
      const key = username.toLowerCase();

      if (accountsByName.has(key)) {
        return null;
      }

      const account = { id: crypto.randomUUID(), username, passwordHash, createdAt: new Date().toISOString() };
      accounts.set(account.id, account);
      accountsByName.set(key, account);
      return clone(account);
    },

    async findAccountByUsername(username) {
      return clone(accountsByName.get(username.toLowerCase()));
    },

    async listCharacters(accountId) {
      return [...characters.values()].filter((character) => character.accountId === accountId).map(clone);
    },

    async countCharacters(accountId) {
      return [...characters.values()].filter((character) => character.accountId === accountId).length;
    },

    async createCharacter({ accountId, name, classId }) {
      const key = name.toLowerCase();

      if (charactersByName.has(key)) {
        return null;
      }

      const timestamp = new Date().toISOString();
      const character = {
        id: crypto.randomUUID(),
        accountId,
        name,
        classId,
        ...newCharacterDefaults(),
        createdAt: timestamp,
        updatedAt: timestamp
      };
      characters.set(character.id, character);
      charactersByName.set(key, character);
      return clone(character);
    },

    async findCharacter(id) {
      return clone(characters.get(id));
    },

    async deleteCharacter(id, accountId) {
      const character = characters.get(id);

      if (!character || character.accountId !== accountId) {
        return false;
      }

      characters.delete(id);
      charactersByName.delete(character.name.toLowerCase());
      return true;
    },

    async saveCharacterState(id, state) {
      const character = characters.get(id);

      if (!character) {
        return null;
      }

      Object.assign(character, state, { updatedAt: new Date().toISOString() });
      return clone(character);
    },

    async createTicket(record) {
      tickets.set(record.ticket, { ...record });
    },

    async consumeTicket(ticket, now) {
      const record = tickets.get(ticket);

      if (!record) {
        return null;
      }

      tickets.delete(ticket);
      return record.expiresAt > now ? { ...record } : null;
    },

    async close() {}
  };
}
