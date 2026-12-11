import { badRequest } from './errors.js';

const USERNAME_PATTERN = /^[A-Za-z0-9_]{3,20}$/;
const CHARACTER_NAME_PATTERN = /^[A-Za-z]{3,16}$/;
const RESERVED_NAMES = new Set(['admin', 'administrator', 'gm', 'gamemaster', 'system', 'server', 'moderator']);
const CLASS_IDS = new Set(['warrior', 'mage']);
const MAX_LEVEL = 60;
const WORLD_LIMIT = 10_000;

export function validateCredentials(body) {
  const username = typeof body?.username === 'string' ? body.username.trim() : '';
  const password = typeof body?.password === 'string' ? body.password : '';

  if (!USERNAME_PATTERN.test(username)) {
    throw badRequest('invalid_username', 'Username must be 3 to 20 letters, digits or underscores.');
  }

  if (password.length < 8 || password.length > 72) {
    throw badRequest('invalid_password', 'Password must be 8 to 72 characters.');
  }

  return { username, password };
}

export function validateCharacterName(raw) {
  const name = typeof raw === 'string' ? raw.trim() : '';

  if (!CHARACTER_NAME_PATTERN.test(name)) {
    throw badRequest('invalid_name', 'Character name must be 3 to 16 letters.');
  }

  if (RESERVED_NAMES.has(name.toLowerCase())) {
    throw badRequest('reserved_name', 'That character name is reserved.');
  }

  return name.charAt(0).toUpperCase() + name.slice(1).toLowerCase();
}

export function validateClassId(raw) {
  const classId = typeof raw === 'string' ? raw.trim().toLowerCase() : 'warrior';

  if (!CLASS_IDS.has(classId)) {
    throw badRequest('invalid_class', 'Unknown character class.');
  }

  return classId;
}

function finiteNumber(value, field, min, max) {
  if (typeof value !== 'number' || !Number.isFinite(value) || value < min || value > max) {
    throw badRequest('invalid_state', `Field "${field}" is missing or out of range.`);
  }

  return value;
}

function integer(value, field, min, max) {
  const number = finiteNumber(value, field, min, max);

  if (!Number.isInteger(number)) {
    throw badRequest('invalid_state', `Field "${field}" must be an integer.`);
  }

  return number;
}

export function validateCharacterState(body) {
  const position = body?.position;

  return {
    level: integer(body?.level, 'level', 1, MAX_LEVEL),
    experience: integer(body?.experience, 'experience', 0, Number.MAX_SAFE_INTEGER),
    gold: integer(body?.gold, 'gold', 0, Number.MAX_SAFE_INTEGER),
    health: finiteNumber(body?.health, 'health', -1, 1_000_000),
    mana: finiteNumber(body?.mana, 'mana', -1, 1_000_000),
    position: {
      x: finiteNumber(position?.x, 'position.x', -WORLD_LIMIT, WORLD_LIMIT),
      y: finiteNumber(position?.y, 'position.y', -WORLD_LIMIT, WORLD_LIMIT),
      z: finiteNumber(position?.z, 'position.z', -WORLD_LIMIT, WORLD_LIMIT)
    }
  };
}

export function requireString(value, field, maxLength = 256) {
  if (typeof value !== 'string' || value.length === 0 || value.length > maxLength) {
    throw badRequest('invalid_field', `Field "${field}" is required.`);
  }

  return value;
}
