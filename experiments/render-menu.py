"""Render the packaged command labels and About rows for review without CAD."""
from io import BytesIO
from xml.etree import ElementTree as ET
from zipfile import ZipFile
from PIL import Image, ImageDraw, ImageFont

canvas = Image.new("RGB", (1050, 330), "#f2f5f8")
draw = ImageDraw.Draw(canvas)
font = ImageFont.truetype("FreeSans.ttf", 16)


def label(x, y, text):
    draw.text((x, y), text, "#17304a", font=font)


label(18, 12, "Teplov Print")
with ZipFile("resources/TeplovPrint.cuix") as archive:
    macros = ET.fromstring(archive.read("MenuGroup.cui"))
    x = 20
    for item in ET.fromstring(archive.read("RibbonRoot.cui")).find(".//RibbonRow"):
        if item.tag == "RibbonSeparator":
            draw.line((x, 36, x, 114), "#879bb0")
            x += 16
            continue
        uid = item.attrib["MenuMacroID"]
        icon = macros.find(f".//MenuMacro[@UID='{uid}']/Macro/LargeImage").attrib["Name"]
        text = item.attrib["Text"]
        width = round(font.getlength(text))
        canvas.paste(Image.open(BytesIO(archive.read(icon))), (x+width//2-16, 40))
        label(x, 83, text)
        x += width+26

draw.rectangle((275, 125, 775, 316), fill="white")
label(298, 137, "О программе Teplov Print")
rows = ET.parse("src/Common/Views/AboutControl.xaml").findall(".//{*}StackPanel[@Grid.Row='2']/{*}StackPanel")
for i, row in enumerate(rows):
    for x, field in zip((298, 555), row):
        label(x, 170+i*23, field.attrib["Text"])
canvas.save("docs/screenshots/menu-preview.png")
