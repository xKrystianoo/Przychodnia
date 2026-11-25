"""Renderuje pliki .puml do PNG przez publiczny serwer PlantUML."""

import pathlib
import time
import urllib.error
import urllib.request
import zlib

ROOT = pathlib.Path(__file__).resolve().parent
OUT = ROOT.parent / "figures"
ALPHABET = "0123456789ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz-_"


def encode(data: bytes) -> str:
    result = []
    for i in range(0, len(data), 3):
        chunk = data[i : i + 3]
        if len(chunk) == 3:
            c1, c2, c3 = chunk
            result.append(ALPHABET[(c1 >> 2) & 0x3F])
            result.append(ALPHABET[((c1 & 0x3) << 4) | (c2 >> 4)])
            result.append(ALPHABET[((c2 & 0xF) << 2) | (c3 >> 6)])
            result.append(ALPHABET[c3 & 0x3F])
        elif len(chunk) == 2:
            c1, c2 = chunk
            result.append(ALPHABET[(c1 >> 2) & 0x3F])
            result.append(ALPHABET[((c1 & 0x3) << 4) | (c2 >> 4)])
            result.append(ALPHABET[(c2 & 0xF) << 2])
        else:
            c1 = chunk[0]
            result.append(ALPHABET[(c1 >> 2) & 0x3F])
            result.append(ALPHABET[(c1 & 0x3) << 4])
    return "".join(result)


def render(path: pathlib.Path) -> None:
    text = path.read_text(encoding="utf-8")
    compressed = zlib.compress(text.encode("utf-8"))[2:-4]
    url = "https://www.plantuml.com/plantuml/png/" + encode(compressed)
    request = urllib.request.Request(url, headers={"User-Agent": "Przychodnia-docs"})
    data = b""
    last_error = None
    for attempt in range(4):
        try:
            with urllib.request.urlopen(request, timeout=90) as response:
                data = response.read()
            break
        except urllib.error.HTTPError as error:
            body = error.read()
            if body.startswith(b"\x89PNG") and b"Syntax Error" not in body and b"Error" not in body[:800]:
                data = body
                break
            last_error = error
            time.sleep(1.2 * (attempt + 1))
    else:
        raise RuntimeError(f"{path.name}: {last_error}")
    if not data.startswith(b"\x89PNG"):
        raise RuntimeError(f"{path.name}: odpowiedź nie jest PNG")
    target = OUT / (path.stem + ".png")
    target.write_bytes(data)
    print(f"{path.name} -> {target.name} ({len(data)} B)")


def main() -> None:
    OUT.mkdir(exist_ok=True)
    for path in sorted(ROOT.glob("*.puml")):
        render(path)
        time.sleep(1.0)


if __name__ == "__main__":
    main()
