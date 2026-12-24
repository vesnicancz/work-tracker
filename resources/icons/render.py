"""Renders the SVG sources in this folder into the icon files the app embeds (one folder up).

    python -m pip install -r requirements.txt
    python render.py
"""

import io
from pathlib import Path

import resvg_py
from PIL import Image

SOURCE = Path(__file__).resolve().parent
TARGET = SOURCE.parent
STREAM_DECK = TARGET.parent / "streamdeck-plugin" / "com.vesnicancz.worktracker.sdPlugin" / "imgs"

# 20 and 40 px are what the Windows tray asks for at 125 % and 250 % scaling.
ICO_SIZES = [16, 20, 24, 32, 40, 48, 64, 72, 96, 128, 256]

# Avalonia scales the macOS tray image to 18 pt, so 36 px covers Retina screens.
TEMPLATE_SIZE = 36

# Source for the macOS .icns (up to 1024 px) and the Linux hicolor icons.
APP_PNG_SIZE = 1024

# What the Stream Deck app asks of a plugin icon, and of its @2x twin.
STREAM_DECK_SIZE = 256


def render(svg: str, size: int) -> Image.Image:
    png = resvg_py.svg_to_bytes(svg_path=str(SOURCE / svg), width=size, height=size, resources_dir=str(SOURCE))
    return Image.open(io.BytesIO(bytes(png))).convert("RGBA")


def save_ico(svg: str, name: str) -> None:
    # Rendered per size rather than downscaled from one bitmap, so small sizes stay crisp.
    images = [render(svg, size) for size in ICO_SIZES]
    images[-1].save(TARGET / name, format="ICO", sizes=[(s, s) for s in ICO_SIZES], append_images=images[:-1])


def save_png(svg: str, name: str, size: int, target: Path = TARGET) -> None:
    render(svg, size).save(target / name, format="PNG", optimize=True)


save_ico("app.svg", "app-ico.ico")
save_png("app.svg", "app-ico.png", APP_PNG_SIZE)
save_png("app-macos.svg", "app-ico-macos.png", APP_PNG_SIZE)
save_png("app.svg", "plugin.png", STREAM_DECK_SIZE, STREAM_DECK)
save_png("app.svg", "plugin@2x.png", STREAM_DECK_SIZE * 2, STREAM_DECK)
save_ico("tray-active.svg", "app-ico-active.ico")
save_ico("tray-inactive.svg", "app-ico-inactive.ico")
save_png("tray-active-template.svg", "tray-active-template.png", TEMPLATE_SIZE)
save_png("tray-inactive-template.svg", "tray-inactive-template.png", TEMPLATE_SIZE)
save_png("tray-active-dot.svg", "tray-active-dot.png", TEMPLATE_SIZE)
