import crypto from 'node:crypto';
import bcrypt from 'bcryptjs';
import jwt from 'jsonwebtoken';
import { unauthorized } from './errors.js';

export function createAuth(config) {
  const dummyHash = bcrypt.hashSync('timing-equalizer', config.bcryptRounds);

  function hashPassword(password) {
    return bcrypt.hash(password, config.bcryptRounds);
  }

  async function verifyPassword(password, passwordHash) {
    return bcrypt.compare(password, passwordHash || dummyHash).then((matches) => matches && Boolean(passwordHash));
  }

  function issueToken(account) {
    return jwt.sign({ username: account.username }, config.jwtSecret, {
      subject: account.id,
      expiresIn: config.jwtExpiresIn,
      algorithm: 'HS256'
    });
  }

  function requireAccount(req, res, next) {
    const header = req.get('authorization') || '';
    const [scheme, token] = header.split(' ');

    if (scheme !== 'Bearer' || !token) {
      next(unauthorized());
      return;
    }

    try {
      const payload = jwt.verify(token, config.jwtSecret, { algorithms: ['HS256'] });
      req.account = { id: payload.sub, username: payload.username };
      next();
    } catch {
      next(unauthorized('Session expired or invalid.'));
    }
  }

  function requireGameServer(req, res, next) {
    const provided = Buffer.from(req.get('x-server-secret') || '');
    const expected = Buffer.from(config.serverSecret);

    if (provided.length !== expected.length || !crypto.timingSafeEqual(provided, expected)) {
      next(unauthorized('Game server credentials required.'));
      return;
    }

    next();
  }

  function createTicket() {
    return crypto.randomBytes(32).toString('base64url');
  }

  return { hashPassword, verifyPassword, issueToken, requireAccount, requireGameServer, createTicket };
}
