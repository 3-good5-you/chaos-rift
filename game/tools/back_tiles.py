"""Small copies of the card backs for lists: assets/backs/small/<key>.jpg, 256 wide. Run after adding or changing a back.
Unpacking 41 full-size backs to show them small froze the Collection for 2 s on a phone (2026-12-24)."""
from pathlib import Path
from PIL import Image

backs = Path(__file__).parent.parent / 'Godot/assets/backs'
small = backs / 'small'
small.mkdir(exist_ok=True)
for png in sorted(backs.glob('*.png')):
    im = Image.open(png).convert('RGB')
    im.resize((256, round(im.height * 256 / im.width)), Image.LANCZOS).save(small / f'{png.stem}.jpg', quality=93, subsampling=0)
    (small / f'{png.stem}.jpg.import').write_text('[remap]\n\nimporter="keep"\n', newline='\n')
for old in small.glob('*.jpg'):
    if not (backs / f'{old.stem}.png').exists(): print('no full-size back for', old.name)
print(len(list(small.glob('*.jpg'))), 'small backs,', sum(f.stat().st_size for f in small.glob('*.jpg')) >> 10, 'KB')
