const DEV_JWT_SECRET = 'dev-only-jwt-secret-change-me';
const DEV_SERVER_SECRET = 'dev-only-server-secret-change-me';

function readInt(value, fallback) {
  const parsed = Number.parseInt(value, 10);
  return Number.isFinite(parsed) ? parsed : fallback;
}

export function loadConfig(env = process.env) {
  const config = {
    port: readInt(env.PORT, 3000),
    storage: (env.STORAGE || 'memory').toLowerCase(),
    mongoUrl: env.MONGO_URL || 'mongodb://localhost:27017/mmo_slice',
    jwtSecret: env.JWT_SECRET || DEV_JWT_SECRET,
    jwtExpiresIn: env.JWT_EXPIRES_IN || '12h',
    serverSecret: env.SERVER_SECRET || DEV_SERVER_SECRET,
    bcryptRounds: readInt(env.BCRYPT_ROUNDS, 10),
    ticketTtlSeconds: readInt(env.TICKET_TTL_SECONDS, 60),
    maxCharactersPerAccount: readInt(env.MAX_CHARACTERS, 5),
    authRateLimit: {
      windowMs: readInt(env.AUTH_RATE_WINDOW_MS, 60_000),
      max: readInt(env.AUTH_RATE_MAX, 30)
    },
    trustProxy: env.TRUST_PROXY === '1'
  };

  if (env.NODE_ENV === 'production') {
    if (config.jwtSecret === DEV_JWT_SECRET || config.serverSecret === DEV_SERVER_SECRET) {
      throw new Error('JWT_SECRET and SERVER_SECRET must be set in production.');
    }
  }

  return config;
}
