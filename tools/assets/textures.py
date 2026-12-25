# Ground and wall pictures from ambientCG (CC0): colour, shadow in the cracks and a little relief in one picture, so phones need only one texture.
#   python textures.py <folder with the zip files> <out folder>
import glob, os, sys, zipfile
import numpy as np
from PIL import Image
WANT = {'concrete': 'concrete034', 'asphalt': 'asphalt012', 'brick': 'bricks010', 'plaster': 'paintedplaster006', 'container': 'corrugatedsteel009', 'planks': 'planks003', 'plates': 'metalplates001', 'rust': 'rust007', 'gravel': 'gravel022', 'sand': 'ground054', 'snow': 'snow006', 'paving': 'pavingstones070', 'tiles': 'tiles007', 'metal': 'paintedmetal006', 'road': 'road001', 'facade': 'facade018a', 'facade2': 'facade020a', 'grass': 'grass004', 'wood': 'wood026', 'checker': 'diamondplate005a', 'rock': 'rock035', 'whitebrick': 'paintedbricks002', 'dirt': 'ground080', 'slab': 'concrete025'}
os.makedirs(sys.argv[2], exist_ok=True)
for name, key in WANT.items():
    z = zipfile.ZipFile(glob.glob(f'{sys.argv[1]}/*{key}.zip')[0]); f = {n.split('_')[-1].split('.')[0]: n for n in z.namelist() if n.lower().endswith(('.jpg', '.png'))}; get = lambda k: np.asarray(Image.open(z.open(f[k])).convert('RGB'), dtype=np.float32) / 255
    c = get('Color') ** 2.2; n = get('NormalGL') * 2 - 1; L = np.array([-0.42, 0.50, 0.76]); L /= np.linalg.norm(L); light = np.clip((n @ L) / L[2], 0.35, 1.6)[..., None]
    if 'AmbientOcclusion' in f: light = light * (0.35 + 0.65 * get('AmbientOcclusion')[..., :1])
    c = np.clip(c * light, 0, 1) ** (1 / 2.2); im = Image.fromarray((c * 255).astype('u1')); im = im.resize((1024, 1024) if name in ('asphalt', 'concrete', 'sand', 'paving', 'brick', 'plaster', 'snow', 'facade', 'facade2', 'dirt') else (512, 512), Image.LANCZOS); im.save(f'{sys.argv[2]}/{name}.jpg', quality=86, optimize=True); print(name, im.size[0], 'mean', (np.asarray(im).reshape(-1, 3).mean(0)).astype(int), os.path.getsize(f'{sys.argv[2]}/{name}.jpg') // 1024, 'KB')
