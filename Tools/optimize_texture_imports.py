import re
import shutil
from pathlib import Path

from PIL import Image


PROJECT = Path(__file__).resolve().parents[1]
ART_DIR = PROJECT / "Assets" / "Resources" / "Art" / "Seedream"
BACKUP_DIR = PROJECT / "Backups" / "art-quality-source-20261218" / "meta"


def replace_once(text: str, pattern: str, replacement: str) -> str:
    updated, count = re.subn(pattern, replacement, text, count=1, flags=re.MULTILINE)
    if count != 1:
        raise ValueError(f"Expected one match for pattern: {pattern}")
    return updated


def replace_all(text: str, pattern: str, replacement: str) -> str:
    updated, count = re.subn(pattern, replacement, text, flags=re.MULTILINE)
    if count == 0:
        raise ValueError(f"Expected at least one match for pattern: {pattern}")
    return updated


def main() -> None:
    BACKUP_DIR.mkdir(parents=True, exist_ok=True)
    updated_count = 0

    for image_path in sorted(ART_DIR.glob("*.png")):
        meta_path = Path(str(image_path) + ".meta")
        if not meta_path.exists():
            raise FileNotFoundError(meta_path)

        backup = BACKUP_DIR / meta_path.name
        if not backup.exists():
            shutil.copy2(meta_path, backup)

        with Image.open(image_path) as image:
            has_alpha = "A" in image.getbands()

        text = meta_path.read_text(encoding="utf-8")
        text = replace_once(text, r"^(\s+enableMipMap:) \d+$", r"\g<1> 0")
        text = replace_once(text, r"^(\s+maxTextureSize:) \d+$", r"\g<1> 4096")
        text = replace_once(text, r"^(\s+compressionQuality:) \d+$", r"\g<1> 100")
        text = replace_once(
            text,
            r"^(\s+alphaIsTransparency:) \d+$",
            rf"\g<1> {1 if has_alpha else 0}",
        )
        text = replace_once(text, r"^(\s+aniso:) \d+$", r"\g<1> 2")
        text = replace_once(text, r"^(\s+maxTextureSizeSet:) \d+$", r"\g<1> 1")
        text = replace_once(text, r"^(\s+compressionQualitySet:) \d+$", r"\g<1> 1")
        text = replace_all(
            text,
            r"^(\s+maxTextureSize:) \d+$",
            r"\g<1> 4096",
        )
        text = replace_all(
            text,
            r"^(\s+textureCompression:) \d+$",
            r"\g<1> 0",
        )
        text = replace_all(
            text,
            r"^(\s+compressionQuality:) \d+$",
            r"\g<1> 100",
        )
        meta_path.write_text(text, encoding="utf-8", newline="\n")
        updated_count += 1
        print(f"HIQ {image_path.name}: alpha={has_alpha}, uncompressed, max=4096")

    print(f"UPDATED {updated_count} texture import settings; backup={BACKUP_DIR}")


if __name__ == "__main__":
    main()
