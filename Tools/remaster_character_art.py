import argparse
import shutil
from pathlib import Path

import numpy as np
from PIL import Image, ImageFilter


ART_PATTERNS = (
    "boss_v3_*.png",
    "candidate_*.png",
    "card_art_*.png",
)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="High-quality, alpha-safe remaster for Seedream UI artwork."
    )
    parser.add_argument("--project", type=Path, default=Path(__file__).resolve().parents[1])
    parser.add_argument("--size", type=int, default=2048)
    parser.add_argument("--force", action="store_true")
    return parser.parse_args()


def resize_rgba_lanczos(image: Image.Image, size: tuple[int, int]) -> Image.Image:
    """Resize premultiplied color so transparent outlines do not pick up halos."""
    rgba = image.convert("RGBA")
    alpha = rgba.getchannel("A")
    alpha_f = np.asarray(alpha, dtype=np.float32) / 255.0
    rgb_f = np.asarray(rgba.convert("RGB"), dtype=np.float32)
    premultiplied = np.clip(rgb_f * alpha_f[..., None], 0.0, 255.0).astype(np.uint8)

    color_resized = Image.fromarray(premultiplied, mode="RGB").resize(
        size, Image.Resampling.LANCZOS
    )
    alpha_resized = alpha.resize(size, Image.Resampling.LANCZOS)

    color_f = np.asarray(color_resized, dtype=np.float32)
    alpha_out = np.asarray(alpha_resized, dtype=np.float32)[..., None] / 255.0
    straight = np.divide(
        color_f,
        np.maximum(alpha_out, 1.0 / 255.0),
        out=np.zeros_like(color_f),
        where=alpha_out > 0.0,
    )
    result = Image.fromarray(np.uint8(np.clip(straight, 0.0, 255.0)), mode="RGB")
    result.putalpha(alpha_resized)
    return result


def sharpen_opaque_interior(image: Image.Image) -> Image.Image:
    sharpened = image.convert("RGB").filter(
        ImageFilter.UnsharpMask(radius=1.25, percent=105, threshold=2)
    )
    opaque_mask = image.getchannel("A").point(lambda value: 255 if value >= 248 else 0)
    result = image.copy()
    result.paste(sharpened, (0, 0), opaque_mask)
    return result


def resize_rgb_lanczos(image: Image.Image, size: tuple[int, int]) -> Image.Image:
    return image.convert("RGB").resize(size, Image.Resampling.LANCZOS)


def sharpen_rgb(image: Image.Image) -> Image.Image:
    return image.filter(ImageFilter.UnsharpMask(radius=1.1, percent=88, threshold=2))


def main() -> None:
    args = parse_args()
    project = args.project.resolve()
    art_dir = project / "Assets" / "Resources" / "Art" / "Seedream"
    backup_dir = project / "Backups" / "art-quality-source-20261218"
    backup_dir.mkdir(parents=True, exist_ok=True)

    if args.size < 1024 or args.size > 4096:
        raise ValueError("--size must be between 1024 and 4096.")

    files = sorted(
        {file for pattern in ART_PATTERNS for file in art_dir.glob(pattern)},
        key=lambda path: path.name,
    )
    processed = 0
    for file in files:
        backup = backup_dir / file.name
        current = Image.open(file)
        if current.width >= args.size and current.height >= args.size and not args.force:
            print(f"SKIP {file.name}: already {current.width}x{current.height}")
            current.close()
            continue

        if args.force and backup.exists():
            source_path = backup
        else:
            if not backup.exists():
                shutil.copy2(file, backup)
            source_path = backup

        with Image.open(source_path) as source:
            original_size = source.size
            if "A" in source.getbands():
                remastered = resize_rgba_lanczos(source, (args.size, args.size))
                remastered = sharpen_opaque_interior(remastered)
            else:
                remastered = resize_rgb_lanczos(source, (args.size, args.size))
                remastered = sharpen_rgb(remastered)
            remastered.save(file, format="PNG", optimize=True, compress_level=7)
        print(
            f"REMASTER {file.name}: {original_size[0]}x{original_size[1]} -> "
            f"{args.size}x{args.size}; source={backup}"
        )
        processed += 1

    print(f"REMASTERED {processed} Seedream artwork file(s).")


if __name__ == "__main__":
    main()
