"""Build the demo's small PNGs with Pillow from native captures, never third-party art."""
from pathlib import Path
import sys

from PIL import Image

DOCS = Path(__file__).resolve().parents[1] / 'docs'
DEMO = DOCS / 'demo'


def indexed(source, destination, width=None):
    # The player and the guide both have a white surface. Composite antialiased
    # edges before reducing the palette, to keep the colored outlines crisp.
    with Image.open(source) as original:
        rgba = original.convert('RGBA')
        image = Image.new('RGB', rgba.size, 'white')
        image.paste(rgba, mask=rgba.getchannel('A'))
    if width:
        image.thumbnail((width, width), Image.Resampling.LANCZOS)
    elif image.size != (112 * 11, 112 * 6):
        raise ValueError('Expected six rows of eleven 112px frames')
    image.quantize(256, dither=Image.Dither.NONE).save(destination, optimize=True)


if __name__ == '__main__':
    if len(sys.argv) != 2:
        sys.exit('Usage: python tools/web_images.py path-to-raw-sprites.png')
    indexed(sys.argv[1], DEMO / 'instruments.png')
    for name in ['start-en', 'start-zh', 'diskbeat', 'diskbeat-en', 'diskband', 'diskband-en']:
        folder = DEMO if name.startswith('start-') else DOCS
        indexed(folder / f'{name}.png', DEMO / f'{name}-small.png', 560)
