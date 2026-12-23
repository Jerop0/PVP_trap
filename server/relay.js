// Rune Trap matchmaking server. It pairs two waiting players and passes their messages on.
// No packages needed. Run it with:  node relay.js      (Node 18 or newer, port 7777)
const net = require('net');

const PORT = Number(process.env.PORT || 7777);
const HELLO = 1, MATCH = 2, PING = 6;
const MAX_MESSAGE = 16000, MAX_PLAYERS = 2000, MAX_PER_ADDRESS = 8, SILENCE = 8000, MAX_QUEUED = 256 * 1024;

const waiting = new Map();      // game version -> player waiting for an opponent
const perAddress = new Map();
let online = 0;

const frame = (...bytes) => Buffer.from([bytes.length, 0, ...bytes]);

const server = net.createServer(socket => {
  const address = socket.remoteAddress;
  const count = (perAddress.get(address) || 0) + 1;
  if (online >= MAX_PLAYERS || count > MAX_PER_ADDRESS) return socket.destroy();
  perAddress.set(address, count);
  online++;

  const player = { socket, partner: null, version: null };
  let data = Buffer.alloc(0);
  socket.setNoDelay(true);
  socket.setTimeout(SILENCE, () => socket.destroy());     // the app sends a ping every 2 seconds
  const ping = setInterval(() => { if (!player.partner) socket.write(frame(PING)); }, 3000);

  socket.on('data', chunk => {
    data = data.length ? Buffer.concat([data, chunk]) : chunk;
    while (data.length >= 2) {
      const length = data.readUInt16LE(0);
      if (length < 1 || length > MAX_MESSAGE) return socket.destroy();
      if (data.length < length + 2) return;
      const message = data.subarray(0, length + 2);
      data = data.subarray(length + 2);
      receive(player, message);
      if (socket.destroyed) return;
    }
  });
  socket.on('error', () => {});
  socket.on('close', () => {
    clearInterval(ping);
    online--;
    const left = perAddress.get(address) - 1;
    if (left > 0) perAddress.set(address, left); else perAddress.delete(address);
    if (waiting.get(player.version) === player) waiting.delete(player.version);
    if (player.partner) player.partner.socket.end();
  });
});

function receive(player, message) {
  const type = message[2];
  if (player.partner) {
    if (type === HELLO || type === MATCH) return player.socket.destroy();
    const other = player.partner.socket;
    if (other.writableLength > MAX_QUEUED) return other.destroy();
    if (!other.destroyed && other.writable) other.write(message);
    return;
  }
  if (type === PING) return;
  if (type !== HELLO || message.length < 4 || player.version !== null) return player.socket.destroy();

  player.version = message[3];
  const host = waiting.get(player.version);
  if (!host) { waiting.set(player.version, player); return; }
  waiting.delete(player.version);
  host.partner = player;
  player.partner = host;
  host.socket.write(frame(MATCH, 0));
  player.socket.write(frame(MATCH, 1));
}

server.listen(PORT, () => console.log('Rune Trap relay is running on port ' + PORT));
setInterval(() => console.log(new Date().toISOString(), 'players connected:', online), 60000).unref();
