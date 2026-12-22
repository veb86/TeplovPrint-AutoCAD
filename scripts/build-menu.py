"""Rebuild resources/TeplovPrint.cuix with Python 3 and Pillow."""
from io import BytesIO
from pathlib import Path
from xml.etree import ElementTree as ET
from zipfile import ZipFile, ZipInfo, ZIP_DEFLATED

from PIL import Image, ImageDraw

commands = [
    ("SHOW_PANEL", "Пакетная печать"),
    ("ADD_TITLE_BLOCK", "Добавить формат"),
    ("MANAGE_LIBRARY", "Библиотека форматов"),
    None,
    ("SETTINGS", "Настройки"),
    ("SHORTCUT_SETTINGS", "Настройки сокращений"),
    ("ABOUT", "О программе"),
]


def icon(index):
    image = Image.new("RGB", (32, 32), "#18568a")
    draw = ImageDraw.Draw(image)
    if index == 0:
        draw.rectangle((4, 11, 27, 21), fill="white")
        draw.rectangle((9, 4, 22, 8), fill="white")
        draw.rectangle((8, 17, 23, 28), fill="white", outline="#18568a", width=2)
    elif index == 1:
        draw.rectangle((5, 3, 25, 28), outline="white", width=2)
        draw.line((15, 9, 15, 22), "white", 3)
        draw.line((9, 15, 21, 15), "white", 3)
    elif index == 2:
        for x in (5, 13, 21):
            draw.rectangle((x, 6, x+5, 25), outline="white", width=2)
    elif index == 4:
        for y, x in [(8, 11), (16, 20), (24, 14)]:
            draw.line((4, y, 27, y), "white", 2)
            draw.ellipse((x-3, y-3, x+3, y+3), fill="white")
    elif index == 5:
        draw.rectangle((2, 7, 29, 24), outline="white", width=2)
        for x in range(6, 27, 5):
            for y in (11, 15):
                draw.rectangle((x, y, x+1, y+1), fill="white")
        draw.line((9, 20, 22, 20), "white", 2)
    else:
        draw.ellipse((4, 4, 27, 27), outline="white", width=2)
        draw.line((16, 14, 16, 22), "white", 3)
        draw.line((16, 9, 16, 10), "white", 3)
    data = BytesIO()
    image.save(data, format="BMP")
    return data.getvalue()


def add(parent, tag, text=None, **attrs):
    child = ET.SubElement(parent, tag, attrs)
    child.text = text
    return child


parts = {name+"Root.cui": ET.Element(name+"Root") for name in (
    "Accelerator", "DigitizerButton", "DoubleClick", "ImageMenu", "MouseButton",
    "Override", "PopMenu", "QuickAccessToolbar", "QuickProperties", "RolloverTooltip",
    "ScreenMenu", "TabletMenu", "Toolbar", "Workspace", "Ribbon")}
header = parts["Header.cui"] = ET.Element("CustSection")
add(header, "FileVersion", MajorVersion="0", MinorVersion="6", IncrementalVersion="1", UserVersion="0")
add(add(header, "Header"), "FileReferences")
group = parts["MenuGroup.cui"] = ET.Element("MenuGroup", Name="TEPLOVPRINT", DisplayName="Teplov Print")
macros = add(group, "MacroGroup", Name="TEPLOVPRINT")
toolbar = add(parts["ToolbarRoot.cui"], "Toolbar", UID="TP_TOOLBAR", ToolbarOrient="top",
              ToolbarVisible="show", xval="0", yval="0", rows="1")
popup = add(parts["PopMenuRoot.cui"], "PopMenu", UID="TP_POP", hasDiesel="false")
for menu, alias in [(toolbar, "TP_PRINT"), (popup, "POP501")]:
    add(menu, "Alias", alias)
    add(menu, "Name", "Teplov Print")

root = parts["RibbonRoot.cui"]
panel = add(add(root, "RibbonPanelSourceCollection"), "RibbonPanelSource",
            UID="TP_PANEL", Text="Teplov Print", HiddenInEditor="false")
add(panel, "Name", "Teplov Print")
row = add(panel, "RibbonRow", UID="TP_ROW")
add(panel, "RibbonPanelBreak", UID="TP_BREAK", Id="AcRibbonPanelBreak")
tab = add(add(root, "RibbonTabSourceCollection"), "RibbonTabSource", UID="TP_TAB", Text="Teplov Print")
add(tab, "RibbonPanelSourceReference", UID="TP_REF", PanelId="TP_PANEL", ResizeStyle="Default")

images = {}
for i, command in enumerate(commands):
    for menu, tag, label in [(toolbar, "ToolbarButton", "Name"), (popup, "PopMenuItem", "NameRef")]:
        button = add(menu, tag, UID=f"TP_{tag}_{i}", IsSeparator=str(command is None).lower())
        if command:
            add(button, label, command[1])
            add(add(button, "MenuItem"), "MacroRef", MenuMacroID="ZBP_"+command[0])
    if not command:
        add(row, "RibbonSeparator", UID="TP_SEP", Id="AcRibbonSeparator")
        continue
    name, title = command
    uid = "ZBP_" + name
    image = uid + ".bmp"
    images[image] = icon(i)
    macro = add(add(macros, "MenuMacro", UID=uid), "Macro", type="Any")
    add(macro, "Name", title)
    add(macro, "Command", "^C^C_" + uid)
    add(macro, "HelpString", title)
    add(macro, "SmallImage", Name=image)
    add(macro, "LargeImage", Name=image)
    add(macro, "CLICommand", uid)
    add(row, "RibbonCommandButton", UID="TP_"+name, Id="AcRibbonCommandButton",
        Text=title, ButtonStyle="LargeWithText", MenuMacroID=uid)

types = ET.Element("Types", xmlns="http://schemas.openxmlformats.org/package/2006/content-types")
for ext, mime in [("cui", "text/xml"), ("xml", "text/xml"), ("bmp", "image/bmp"),
                  ("rels", "application/vnd.openxmlformats-package.relationships+xml")]:
    add(types, "Default", Extension=ext, ContentType=mime)
rels = ET.Element("Relationships", xmlns="http://schemas.openxmlformats.org/package/2006/relationships")
info = ET.Element("MenuPackageParts")
for i, path in enumerate([*parts, *images]):
    add(rels, "Relationship", Type="Image" if path in images else "CUI", Target="/"+path, Id=f"R{i:016x}")
for path in [*parts, *images, "VirtualMNRRoot", "Menu_Package_Info.xml"]:
    add(info, "PartData", PartData_Name="/"+path, PartData_Modified="2026-01-01T00:00:00.0000000Z")
parts.update({"[Content_Types].xml": types, "_rels/.rels": rels, "Menu_Package_Info.xml": info})
with ZipFile(Path(__file__).resolve().parents[1] / "resources/TeplovPrint.cuix", "w") as archive:
    for path, element in parts.items():
        ET.indent(element)
        archive.writestr(ZipInfo(path), ET.tostring(element, encoding="utf-8", xml_declaration=True), ZIP_DEFLATED)
    for path, data in images.items():
        archive.writestr(ZipInfo(path), data, ZIP_DEFLATED)
