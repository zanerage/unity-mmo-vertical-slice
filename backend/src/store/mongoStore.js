import mongoose from 'mongoose';
import { newCharacterDefaults } from './characterDefaults.js';

const accountSchema = new mongoose.Schema(
  {
    username: { type: String, required: true },
    usernameLower: { type: String, required: true, unique: true },
    passwordHash: { type: String, required: true }
  },
  { timestamps: true }
);

const characterSchema = new mongoose.Schema(
  {
    accountId: { type: String, required: true, index: true },
    name: { type: String, required: true },
    nameLower: { type: String, required: true, unique: true },
    classId: { type: String, required: true },
    level: { type: Number, default: 1 },
    experience: { type: Number, default: 0 },
    gold: { type: Number, default: 0 },
    health: { type: Number, default: -1 },
    mana: { type: Number, default: -1 },
    position: {
      x: { type: Number, default: 0 },
      y: { type: Number, default: 0 },
      z: { type: Number, default: 0 }
    },
    hasSpawned: { type: Boolean, default: false }
  },
  { timestamps: true }
);

const ticketSchema = new mongoose.Schema({
  ticket: { type: String, required: true, unique: true },
  accountId: { type: String, required: true },
  characterId: { type: String, required: true },
  expiresAt: { type: Date, required: true, index: { expireAfterSeconds: 0 } }
});

const isDuplicateKey = (error) => error && error.code === 11000;

function toAccount(doc) {
  return doc ? { id: doc._id.toString(), username: doc.username, passwordHash: doc.passwordHash } : null;
}

function toCharacter(doc) {
  if (!doc) {
    return null;
  }

  return {
    id: doc._id.toString(),
    accountId: doc.accountId,
    name: doc.name,
    classId: doc.classId,
    level: doc.level,
    experience: doc.experience,
    gold: doc.gold,
    health: doc.health,
    mana: doc.mana,
    position: { x: doc.position.x, y: doc.position.y, z: doc.position.z },
    hasSpawned: doc.hasSpawned,
    createdAt: doc.createdAt?.toISOString(),
    updatedAt: doc.updatedAt?.toISOString()
  };
}

export async function createMongoStore(mongoUrl) {
  const connection = await mongoose.createConnection(mongoUrl, { serverSelectionTimeoutMS: 5000 }).asPromise();
  const Account = connection.model('Account', accountSchema);
  const Character = connection.model('Character', characterSchema);
  const Ticket = connection.model('Ticket', ticketSchema);
  await Promise.all([Account.init(), Character.init(), Ticket.init()]);
  const validId = (id) => mongoose.isValidObjectId(id);

  return {
    kind: 'mongo',

    async createAccount({ username, passwordHash }) {
      try {
        return toAccount(await Account.create({ username, usernameLower: username.toLowerCase(), passwordHash }));
      } catch (error) {
        if (isDuplicateKey(error)) {
          return null;
        }

        throw error;
      }
    },

    async findAccountByUsername(username) {
      return toAccount(await Account.findOne({ usernameLower: username.toLowerCase() }).lean());
    },

    async listCharacters(accountId) {
      return (await Character.find({ accountId }).sort({ createdAt: 1 }).lean()).map(toCharacter);
    },

    async countCharacters(accountId) {
      return Character.countDocuments({ accountId });
    },

    async createCharacter({ accountId, name, classId }) {
      try {
        const created = await Character.create({ accountId, name, nameLower: name.toLowerCase(), classId, ...newCharacterDefaults() });
        return toCharacter(created);
      } catch (error) {
        if (isDuplicateKey(error)) {
          return null;
        }

        throw error;
      }
    },

    async findCharacter(id) {
      return validId(id) ? toCharacter(await Character.findById(id).lean()) : null;
    },

    async deleteCharacter(id, accountId) {
      if (!validId(id)) {
        return false;
      }

      const result = await Character.deleteOne({ _id: id, accountId });
      return result.deletedCount === 1;
    },

    async saveCharacterState(id, state) {
      if (!validId(id)) {
        return null;
      }

      return toCharacter(await Character.findByIdAndUpdate(id, { $set: state }, { new: true }).lean());
    },

    async createTicket({ ticket, accountId, characterId, expiresAt }) {
      await Ticket.create({ ticket, accountId, characterId, expiresAt: new Date(expiresAt) });
    },

    async consumeTicket(ticket, now) {
      const record = await Ticket.findOneAndDelete({ ticket }).lean();

      if (!record || record.expiresAt.getTime() <= now) {
        return null;
      }

      return { ticket: record.ticket, accountId: record.accountId, characterId: record.characterId, expiresAt: record.expiresAt.getTime() };
    },

    async close() {
      await connection.close();
    }
  };
}
