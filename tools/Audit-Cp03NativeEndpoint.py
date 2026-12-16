"""Read-only Native5987 endpoint evidence. No file rewriting, signing or network I/O.
Public key reference: https://conquer-online.github.io/wiki/security/rsa.html
Successful padding on an exact artifact is evidence, not publisher authorization.
"""
import argparse
import hashlib
import ipaddress
import json
import re
import xml.etree.ElementTree as ET
import zlib
from pathlib import Path

MODULUS = int(
    "bef5bd339b6bac0c957fa68ec010a7d7c38a2b03a9d2084f0e107b2644e246b3"
    "fab03ac76235ae40a0731714783d49caa99ac78a8a39d8b944f168b3aea3b216"
    "2220f2a7444735e07e70a66dd7843c899b64e6a5ee88e4f87b255c2395299899"
    "296e043ea19b6b9b38dfbf671a80a77693fedc7030be7b241726d208010a8dd3"
    "9780e60c2d47dedaa720f56517657eed9e88fe1c9b37591599210ab095e4c251"
    "bd9ea7faf4450cb15a5078a2093cf112e99f34648154d2cc94c38392d724f0fa"
    "fc629e70cd1b97ee4eb82c11c2b0954cef918560ef9f2c7da60b33e767f5d626"
    "cd3d0a6082a06650e54926be71b66e39c33b6e18b7c703830b87a2e4d8805409", 16)
LIMIT = 1024 * 1024
EXPECTED = "169.254.68.168"
IP = re.compile(r"(?<![\d.])(?:\d{1,3}\.){3}\d{1,3}(?![\d.])")


def unpad(block):
    end = block.find(b"\x00", 2)
    if len(block) != 256 or block[:2] != b"\x00\x01" or end < 10:
        raise ValueError("RSA_PADDING_INVALID")
    if block[2:end] != b"\xff" * (end - 2):
        raise ValueError("RSA_PADDING_INVALID")
    return block[end + 1:]


def unpack(data):
    if not data or len(data) > LIMIT or len(data) % 256:
        raise ValueError("RSA_LENGTH_INVALID")
    parts = []
    for offset in range(0, len(data), 256):
        block = int.from_bytes(data[offset:offset + 256], "big")
        if block >= MODULUS:
            raise ValueError("RSA_BLOCK_OUT_OF_RANGE")
        parts.append(unpad(pow(block, 65537, MODULUS).to_bytes(256, "big")))
    decoder = zlib.decompressobj(31)
    xml = decoder.decompress(b"".join(parts), LIMIT + 1)
    if len(xml) > LIMIT or not decoder.eof or decoder.unused_data or decoder.unconsumed_tail:
        raise ValueError("GZIP_INVALID_OR_OVERSIZE")
    return xml


def inspect_xml(xml):
    # Reject DTDs and non-UTF-8 representations before XML parsing.
    text = xml.decode("utf-8-sig")
    if "\x00" in text or re.search(r"<!\s*(DOCTYPE|ENTITY)", text, re.I):
        raise ValueError("XML_UNSAFE")
    root = ET.fromstring(text)
    addresses = set()
    count = 0
    for element in root.iter():
        count += 1
        for value in [element.text or "", element.tail or "", *element.attrib.values()]:
            for item in IP.findall(value):
                try:
                    addresses.add(str(ipaddress.IPv4Address(item)))
                except ipaddress.AddressValueError:
                    pass
    return count, sorted(addresses)


def audit(path):
    with path.open("rb") as f:
        data = f.read(LIMIT + 1)
    result = {"SHA256": hashlib.sha256(data).hexdigest() if len(data) <= LIMIT else None,
              "Bytes": len(data), "ExpectedAddress": EXPECTED, "Play": "UNVERIFIED"}
    try:
        xml = unpack(data)
        count, addresses = inspect_xml(xml)
        result.update(RsaBlocks=len(data) // 256, XmlBytes=len(xml), XmlElements=count,
                      LiteralIPv4=addresses,
                      Status="PRIVATE_LITERAL_PRESENT_REVIEW_REQUIRED" if EXPECTED in addresses
                      else "PRIVATE_LITERAL_ABSENT")
    except (ValueError, zlib.error, ET.ParseError, UnicodeError) as exc:
        code = str(exc)
        result["Status"] = code if re.fullmatch(r"[A-Z_]+", code) else "INVALID_ARTIFACT"
    return result


def self_test():
    assert unpad(b"\x00\x01" + b"\xff" * 252 + b"\x00X") == b"X"
    for bad in (b"\0" * 256, b"\x00\x01" + b"\xff" * 7 + b"\0" * 247,
                b"\x00\x01" + b"\x02" * 252 + b"\x00X"):
        try:
            unpad(bad)
        except ValueError:
            continue
        raise AssertionError("accepted invalid padding")
    assert inspect_xml(b'<r><s ip="169.254.68.168"/><t>192.0.2.1</t></r>') == (
        3, ["169.254.68.168", "192.0.2.1"])
    try:
        inspect_xml(b'<!DOCTYPE r [<!ENTITY a "x">]><r>&a;</r>')
    except ValueError:
        pass
    else:
        raise AssertionError("accepted DTD")
    print(json.dumps({"Fixture": "PASS:6"}))


if __name__ == "__main__":
    parser = argparse.ArgumentParser(description=__doc__)
    parser.add_argument("artifact", nargs="?", type=Path)
    parser.add_argument("--self-test", action="store_true")
    args = parser.parse_args()
    if args.self_test:
        self_test()
    if args.artifact:
        print(json.dumps(audit(args.artifact), sort_keys=True))
    if not args.self_test and not args.artifact:
        parser.error("provide an artifact or --self-test")
