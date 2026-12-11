import express from 'express';
import { createAuth } from './auth.js';
import { asyncHandler, badRequest, conflict, errorMiddleware, forbidden, notFound, unauthorized } from './errors.js';
import { createRateLimiter } from './rateLimit.js';
import { requireString, validateCharacterName, validateCharacterState, validateClassId, validateCredentials } from './validation.js';

function publicCharacter(character) {
  const { accountId, ...rest } = character;
  return rest;
}

export function createApp({ config, store, now = Date.now }) {
  const app = express();
  const auth = createAuth(config);
  const authLimiter = createRateLimiter({ ...config.authRateLimit, now });

  app.disable('x-powered-by');
  app.set('trust proxy', config.trustProxy);
  app.use(express.json({ limit: '10kb' }));

  app.get('/health', (req, res) => {
    res.json({ status: 'ok', storage: store.kind });
  });

  app.post('/auth/register', authLimiter, asyncHandler(async (req, res) => {
    const { username, password } = validateCredentials(req.body);
    const passwordHash = await auth.hashPassword(password);
    const account = await store.createAccount({ username, passwordHash });

    if (!account) {
      throw conflict('username_taken', 'That username is already registered.');
    }

    res.status(201).json({ token: auth.issueToken(account), account: { id: account.id, username: account.username } });
  }));

  app.post('/auth/login', authLimiter, asyncHandler(async (req, res) => {
    const { username, password } = validateCredentials(req.body);
    const account = await store.findAccountByUsername(username);
    const matches = await auth.verifyPassword(password, account?.passwordHash);

    if (!account || !matches) {
      throw unauthorized('Wrong username or password.');
    }

    res.json({ token: auth.issueToken(account), account: { id: account.id, username: account.username } });
  }));

  app.get('/characters', auth.requireAccount, asyncHandler(async (req, res) => {
    const characters = await store.listCharacters(req.account.id);
    res.json({ characters: characters.map(publicCharacter) });
  }));

  app.post('/characters', auth.requireAccount, asyncHandler(async (req, res) => {
    const name = validateCharacterName(req.body?.name);
    const classId = validateClassId(req.body?.classId);

    if (await store.countCharacters(req.account.id) >= config.maxCharactersPerAccount) {
      throw conflict('character_limit', `An account can hold ${config.maxCharactersPerAccount} characters.`);
    }

    const character = await store.createCharacter({ accountId: req.account.id, name, classId });

    if (!character) {
      throw conflict('name_taken', 'That character name is already taken.');
    }

    res.status(201).json({ character: publicCharacter(character) });
  }));

  app.delete('/characters/:id', auth.requireAccount, asyncHandler(async (req, res) => {
    const deleted = await store.deleteCharacter(req.params.id, req.account.id);

    if (!deleted) {
      throw notFound('Character not found.');
    }

    res.status(204).end();
  }));

  app.post('/sessions', auth.requireAccount, asyncHandler(async (req, res) => {
    const characterId = requireString(req.body?.characterId, 'characterId');
    const character = await store.findCharacter(characterId);

    if (!character) {
      throw notFound('Character not found.');
    }

    if (character.accountId !== req.account.id) {
      throw forbidden('That character belongs to another account.');
    }

    const ticket = auth.createTicket();
    const expiresAt = now() + config.ticketTtlSeconds * 1000;
    await store.createTicket({ ticket, accountId: req.account.id, characterId, expiresAt });
    res.status(201).json({ ticket, expiresInSeconds: config.ticketTtlSeconds });
  }));

  app.post('/server/sessions/validate', auth.requireGameServer, asyncHandler(async (req, res) => {
    const ticket = requireString(req.body?.ticket, 'ticket');
    const record = await store.consumeTicket(ticket, now());

    if (!record) {
      throw unauthorized('Ticket is invalid, expired or already used.');
    }

    const character = await store.findCharacter(record.characterId);

    if (!character || character.accountId !== record.accountId) {
      throw unauthorized('Ticket no longer matches a character.');
    }

    res.json({ accountId: record.accountId, character: publicCharacter(character) });
  }));

  app.put('/server/characters/:id/state', auth.requireGameServer, asyncHandler(async (req, res) => {
    const state = validateCharacterState(req.body);
    const character = await store.saveCharacterState(req.params.id, { ...state, hasSpawned: true });

    if (!character) {
      throw notFound('Character not found.');
    }

    res.json({ character: publicCharacter(character) });
  }));

  app.use((req, res, next) => {
    next(notFound('Route not found.'));
  });

  app.use((err, req, res, next) => {
    if (err instanceof SyntaxError && !err.type) {
      next(badRequest('invalid_json', 'Request body is not valid JSON.'));
      return;
    }

    next(err);
  });

  app.use(errorMiddleware);
  return app;
}
