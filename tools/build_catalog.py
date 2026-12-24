"""Build the offline catalog from the Unicode 18.0.0 UCD.zip archive."""

import argparse
import gzip
from collections import Counter, defaultdict
from pathlib import Path
from zipfile import ZipFile


def rows(archive, path):
    for line in archive.read(path).decode("utf-8").splitlines():
        line = line.split("#", 1)[0].strip()
        if line:
            yield [field.strip() for field in line.split(";")]


def code_points(archive, path, property_name):
    result = set()
    for span, value, *_ in rows(archive, path):
        if value == property_name:
            limits = span.split("..")
            result.update(range(int(limits[0], 16), int(limits[-1], 16) + 1))
    return result


def group_for(point, name, category, greek):
    if category == "Zs":
        return "Spaces"
    if category[0] in "CZ":
        return "Layout"
    if category[0] == "L":
        return "Greek"
    if category.startswith("P"):
        if (
            0x3000 <= point <= 0x303F
            or 0xFE10 <= point <= 0xFE1F
            or 0xFE30 <= point <= 0xFE6F
            or 0xFF00 <= point <= 0xFF65
        ):
            return "Chinese"
        if point < 0x100 or 0x2010 <= point <= 0x2027 or point in (0x2039, 0x203A):
            return "English"
    if 0x2500 <= point <= 0x259F:
        return "Box"
    if category in ("Sm", "So") and "ARROW" in name:
        return "Arrows"
    if category == "Sm":
        return "Math"
    if category.startswith("N"):
        return "Numbers"
    if category.startswith("M"):
        return "Marks"
    if point in greek and name.startswith("GREEK"):
        return "Greek"
    if category[0] == "S":
        return "Special"
    return "Other"


def catalog(archive):
    if "18.0.0" not in archive.read("ReadMe.txt").decode("utf-8"):
        raise ValueError("Expected Unicode 18.0.0 UCD.zip.")

    greek = code_points(archive, "Scripts.txt", "Greek")
    emoji = code_points(archive, "emoji/emoji-data.txt", "Emoji_Presentation")
    invisible = code_points(archive, "DerivedCoreProperties.txt", "Default_Ignorable_Code_Point")
    aliases = defaultdict(list)
    abbreviations = {}
    for point, alias, kind in rows(archive, "NameAliases.txt"):
        point = int(point, 16)
        aliases[point].append(alias)
        if kind == "abbreviation":
            abbreviations.setdefault(point, alias)

    for code, name, category, *_ in rows(archive, "UnicodeData.txt"):
        point = int(code, 16)
        if category in {"Cn", "Co", "Cs"} or point in emoji:
            continue
        if category.startswith("L") and point not in greek:
            continue
        if category == "Cc":
            name = aliases[point][0]
        if name.startswith("<"):
            raise ValueError(f"Missing formal name or range handling at U+{code}.")

        group = group_for(point, name, category, greek)
        preview = ""
        if category[0] in "CZ" or point in invisible:
            preview = abbreviations.get(point, code)
        official_aliases = "|".join(alias for alias in aliases[point] if alias != name)
        yield code, name, official_aliases, group, category, preview, str(int(point in invisible))


def main():
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("archive", type=Path)
    args = parser.parse_args()
    output = Path(__file__).resolve().parents[1] / "Data" / "symbols.tsv.gz"
    with ZipFile(args.archive) as archive:
        entries = list(catalog(archive))
    payload = "".join("\t".join(entry) + "\n" for entry in entries).encode("utf-8")
    output.parent.mkdir(exist_ok=True)
    output.write_bytes(gzip.compress(payload, mtime=0))
    print(f"{len(entries):,} symbols · {dict(Counter(entry[3] for entry in entries))}")


if __name__ == "__main__":
    main()
