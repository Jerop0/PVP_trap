# White icons for buttons: most from game-icons.net (CC BY 3.0, npm @iconify-json/game-icons), the body positions are drawn here.
#   python icons.py <icons.json> <out folder>
import cairosvg, io, json, os, sys
from PIL import Image, ImageDraw
ICONS = {'fire': 'bullets', 'reload': 'reload-gun-barrel', 'aim': 'crosshair', 'headshot': 'headshot', 'skull': 'death-skull', 'grenade': 'grenade', 'flash': 'flash-grenade', 'smoke': 'smoke-bomb', 'molotov': 'molotov', 'knife': 'bowie-knife', 'rifle': 'ak47', 'smg': 'mp5', 'shotgun': 'sawed-off-shotgun', 'sniper': 'winchester-rifle', 'pistol': 'pistol-gun', 'mg': 'machine-gun',
         'helmet': 'brodie-helmet', 'vest': 'kevlar-vest', 'medal': 'ribbon-medal', 'rank': 'rank-3', 'trophy': 'trophy', 'podium': 'podium', 'settings': 'gears', 'shop': 'shopping-cart', 'coins': 'two-coins', 'rune': 'cut-diamond', 'flag': 'flying-flag', 'bomb': 'time-bomb', 'heal': 'first-aid-kit', 'syringe': 'syringe', 'scan': 'radar-sweep', 'eye': 'sight-disabled', 'shield': 'riot-shield', 'speed': 'sprint', 'backpack': 'backpack', 'lock': 'padlock', 'key': 'key', 'clock': 'stopwatch', 'tasks': 'checklist', 'check': 'check-mark', 'play': 'play-button', 'pause': 'pause-button',
         'exit': 'exit-door', 'back': 'return-arrow', 'sound': 'speaker', 'online': 'world', 'star': 'round-star', 'burn': 'flame', 'radio': 'walkie-talkie', 'map': 'treasure-map', 'scope': 'on-target', 'chat': 'chat-bubble', 'info': 'info', 'gift': 'present', 'strike': 'carpet-bombing', 'wall': 'brick-wall', 'up': 'upgrade', 'laurel': 'laurels', 'crown': 'crown', 'fist': 'fist', 'team': 'team-upgrade', 'person': 'person', 'duel': 'crossed-pistols', 'target': 'archery-target', 'boost': 'power-lightning', 'ammo': 'ammo-box', 'search': 'magnifying-glass', 'swords': 'crossed-swords', 'armour': 'armor-vest', 'drone': 'delivery-drone', 'damage': 'bullet-impacts', 'camera': 'video-camera', 'ghost': 'invisible', 'boot': 'boots', 'plus': 'health-normal', 'dance': 'party-popper', 'jumpold': 'jump-across', 'shirt': 'shirt', 'crate': 'wooden-crate', 'hourglass': 'sands-of-time', 'point': 'position-marker', 'cross': 'cancel', 'minus': 'minus'}
S = 128


def body(name):     # a soldier made of thick lines, on a 100 x 100 field
    k = 8; im = Image.new('L', (100 * k, 100 * k), 0); d = ImageDraw.Draw(im)
    def line(pts, w):
        p = [(x * k, y * k) for x, y in pts]; d.line(p, fill=255, width=int(w * k), joint='curve')
        for x, y in p: r = w * k / 2; d.ellipse((x - r, y - r, x + r, y + r), fill=255)
    def head(x, y, r=9): d.ellipse(((x - r) * k, (y - r) * k, (x + r) * k, (y + r) * k), fill=255)
    if name == 'stand': head(47, 13); line([(47, 30), (47, 56)], 17); line([(44, 58), (40, 92)], 10); line([(51, 58), (57, 92)], 10); line([(47, 30), (60, 42), (72, 36)], 8); line([(56, 36), (90, 34)], 6)
    if name == 'crouch': head(45, 27); line([(45, 43), (40, 64)], 17); line([(41, 66), (64, 66), (64, 92)], 10); line([(38, 68), (30, 90), (14, 92)], 10); line([(46, 44), (58, 54), (70, 49)], 8); line([(54, 49), (92, 46)], 6)
    if name == 'prone': head(68, 55); line([(56, 68), (34, 74)], 16); line([(32, 74), (6, 80)], 11); line([(58, 68), (66, 80), (76, 72)], 8); line([(62, 74), (97, 66)], 6); line([(2, 92), (98, 92)], 4)
    if name == 'jump': head(54, 14); line([(52, 30), (45, 52)], 17); line([(46, 54), (66, 62), (60, 82)], 10); line([(43, 55), (30, 72), (14, 68)], 10); line([(52, 31), (68, 36), (80, 24)], 8); line([(50, 31), (36, 40), (24, 28)], 8); line([(30, 95), (70, 95)], 4)
    if name == 'slash': line([(18, 78), (30, 40), (62, 18), (86, 16)], 7); line([(30, 84), (44, 54), (70, 36), (88, 32)], 5); line([(44, 88), (56, 68), (76, 54), (88, 50)], 3)
    return im.resize((S, S), Image.LANCZOS)


icons = json.load(open(sys.argv[1])); os.makedirs(sys.argv[2], exist_ok=True); missing = []
for name, key in ICONS.items():
    e = icons['icons'].get(key) or icons['icons'].get(icons.get('aliases', {}).get(key, {}).get('parent', ''))
    if e is None: missing.append((name, key)); continue
    svg = '<svg xmlns="http://www.w3.org/2000/svg" viewBox="0 0 512 512">%s</svg>' % e['body'].replace('currentColor', '#fff'); a = Image.open(io.BytesIO(cairosvg.svg2png(bytestring=svg.encode(), output_width=S - 8, output_height=S - 8))).convert('RGBA').split()[3]
    im = Image.new('RGBA', (S, S), (255, 255, 255, 0)); mask = Image.new('L', (S, S), 0); mask.paste(a, (4, 4)); im.putalpha(mask); im.save(f'{sys.argv[2]}/{name}.png', optimize=True)
for name in ('stand', 'crouch', 'prone', 'jump', 'slash'): im = Image.new('RGBA', (S, S), (255, 255, 255, 0)); im.putalpha(body(name)); im.save(f'{sys.argv[2]}/{name}.png', optimize=True)
print(len(os.listdir(sys.argv[2])), 'icons, missing', missing)
