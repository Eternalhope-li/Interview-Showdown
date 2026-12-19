import argparse
import shutil
from pathlib import Path

import numpy as np
from PIL import Image
from scipy import ndimage


MAGENTA = np.array([255.0, 0.0, 255.0], dtype=np.float32)


def parse_args() -> argparse.Namespace:
    parser = argparse.ArgumentParser(
        description="Remove a flat #FF00FF chroma background from a boss standee."
    )
    parser.add_argument("--input", required=True, type=Path)
    parser.add_argument("--output", required=True, type=Path)
    parser.add_argument("--backup", required=True, type=Path)
    parser.add_argument("--force", action="store_true")
    return parser.parse_args()


def main() -> None:
    args = parse_args()
    image = Image.open(args.input)
    mode = image.mode
    rgba = image.convert("RGBA")
    values = np.asarray(rgba, dtype=np.float32)

    if mode == "RGBA" and not args.force:
        alpha = values[..., 3]
        if np.any(alpha < 250):
            print(f"SKIP {args.input.name}: already contains transparency")
            return

    args.backup.parent.mkdir(parents=True, exist_ok=True)
    same_file = args.input.resolve() == args.backup.resolve()
    if not same_file and (mode != "RGBA" or not args.backup.exists()):
        shutil.copy2(args.input, args.backup)

    rgb = values[..., :3]
    redness = np.minimum(rgb[..., 0], rgb[..., 2]) - rgb[..., 1]

    # Only the magenta component connected to the image border is background.
    # This preserves any legitimate purple accent completely inside the character.
    candidate = redness > 42.0
    seeds = np.zeros_like(candidate, dtype=bool)
    seeds[0, :] = candidate[0, :]
    seeds[-1, :] = candidate[-1, :]
    seeds[:, 0] = candidate[:, 0]
    seeds[:, -1] = candidate[:, -1]
    background = ndimage.binary_propagation(seeds, mask=candidate)

    # Enclosed chroma pockets (between an arm and the torso, inside open props)
    # are also background. Only accept large, flat, genuinely magenta components
    # so purple or indigo costume shadows remain part of the character.
    labels, count = ndimage.label(candidate)
    if count > 0:
        component_ids = np.arange(1, count + 1)
        areas = ndimage.sum(candidate, labels, component_ids)
        mean_r = ndimage.mean(rgb[..., 0], labels, component_ids)
        mean_g = ndimage.mean(rgb[..., 1], labels, component_ids)
        mean_b = ndimage.mean(rgb[..., 2], labels, component_ids)
        magenta_components = (
            (areas >= 36.0)
            & (np.minimum(mean_r, mean_b) >= 170.0)
            & (mean_g <= 85.0)
        )
        if np.any(magenta_components):
            accepted_ids = component_ids[magenta_components]
            background |= np.isin(labels, accepted_ids)

    if background.mean() < 0.08:
        raise RuntimeError(
            f"{args.input.name}: fewer than 8% edge-connected magenta pixels were found."
        )

    # Feather a narrow band around the chroma-key edge and remove magenta spill by
    # un-compositing the known background colour.
    edge_band = ndimage.binary_dilation(background, iterations=3) & ~background
    soft = 1.0 - np.clip((redness - 22.0) / 118.0, 0.0, 1.0)
    alpha = np.ones(redness.shape, dtype=np.float32)
    alpha[background] = 0.0
    alpha[edge_band] = soft[edge_band]
    alpha[alpha < 0.06] = 0.0

    safe_alpha = np.maximum(alpha[..., None], 1.0 / 255.0)
    recovered = (rgb - (1.0 - alpha[..., None]) * MAGENTA) / safe_alpha
    recovered = np.clip(recovered, 0.0, 255.0)

    output = np.empty_like(values)
    output[..., :3] = np.where(alpha[..., None] > 0.0, recovered, 0.0)
    output[..., 3] = alpha * 255.0
    result = Image.fromarray(np.uint8(np.clip(output, 0.0, 255.0)), mode="RGBA")
    args.output.parent.mkdir(parents=True, exist_ok=True)
    result.save(args.output, format="PNG", optimize=True)

    solid_pixels = int(np.count_nonzero(alpha > 0.5))
    coverage = solid_pixels / (alpha.shape[0] * alpha.shape[1])
    bbox = result.getbbox()
    print(
        f"CUTOUT {args.input.name}: bg={background.mean():.1%}, "
        f"subject={coverage:.1%}, bbox={bbox}"
    )


if __name__ == "__main__":
    main()
