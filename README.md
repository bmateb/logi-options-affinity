# Dialcraft for Affinity

A Logi Options+ plugin that controls [Affinity](https://www.affinity.studio) (version 3, "Affinity by Canva") from the MX Creative Console and other Logitech devices that support Logi Actions.

Most actions run inside Affinity through its built-in scripting, so dials change real values: turn *Exposure* and an exposure adjustment layer appears and follows the dial. Tools, brush size and zoom cannot be scripted, so those are sent as keyboard shortcuts.

> **Status: early version.** It is tested against simulated versions of Affinity and its scripting API, not yet with the real app or a console. See [Not confirmed yet](#not-confirmed-yet).

## Set up

You need a Mac, Affinity 3.3.3 or newer, and Logi Options+ with Logi Plugin Service 6.4 or newer.

1. In Affinity, open **Settings > Model Context Protocol** and turn on **Enable Affinity MCP**. This lets programs on your computer run scripts in Affinity.
2. Quit Affinity and open it again.
3. Double-click `Dialcraft.lplug4` to install the plugin, or [build it](#build).
4. In Options+, select your console and assign actions from **Dialcraft for Affinity**. The profile comes up whenever Affinity is in front.

## Actions

| Dials | |
|---|---|
| Layer | Opacity, blend mode, select layer, stroke width |
| Transform | Move, rotate, scale |
| Adjustment | Exposure, brightness, contrast, shadows, highlights, temperature, tint, vibrance, saturation, hue, levels |
| Other | Undo / redo, brush size, zoom |

| Buttons | |
|---|---|
| Edit | Undo, redo, add snapshot, save |
| Layer | Duplicate, group, ungroup, show / hide, lock, reorder, masks, merge |
| Transform, Align | Flip, rotate 90°, align six ways |
| Geometry | Add, subtract, intersect, xor, divide, convert to curves |
| Auto corrections | Levels, contrast, colours, white balance (these change the pixels) |
| Tools, View | Move, node, pen, brush, erase, crop, text, view, zoom to fit, 100%, swap colours, deselect, invert selection |

Pressing a layer or adjustment dial resets its value. Adjustment dials edit the matching adjustment on the selected layer, and add one if there is none.

### A layout to start from

| Control | Photo | Design |
|---|---|---|
| Dialpad dial | Exposure | Layer Opacity |
| Dialpad roller | Brush Size | Zoom |
| Keypad | Tools, Auto Levels, Add Snapshot, Empty Mask, Undo | Tools, Group, Align, Add / Subtract Shapes, Duplicate |

## Make it yours

Assign **Open My Files** to a button and press it to open your folder.

**Shortcuts.** Edit `shortcuts.json` if you changed Affinity's shortcuts, or to add more buttons and dials. `Mod` is the Command key.

```json
{ "id": "gradientTool", "name": "Gradient Tool", "group": "Tools", "keys": "G" }
```

**Scripts.** Put JavaScript files in `scripts`. `Name.js` becomes a button and `Name.dial.js` a dial, where `ticks` says how far it was turned. This one, `Stroke 5.dial.js`, changes the stroke width five units at a time:

```js
const { Document } = require('/document.js');
const { LineStyleApi, LineStyleDescriptorApi } = require('affinity:linestyles');
const { LineStyleInterfaceApi } = require('affinity:dom');

const doc = Document.current;
const line = LineStyleInterfaceApi.fromNode(doc.selection.firstNode.handle);
const style = LineStyleDescriptorApi.getLineStyle(LineStyleInterfaceApi.getCurrentLineStyleDescriptor(line));
doc.setLineWeight(Math.max(0, LineStyleApi.getWeight(style) + ticks * 5), doc.selection);
```

Affinity's scripting reference is at [sdk.affinity.studio](https://sdk.affinity.studio/latest/js/). Scripts can edit your documents, so only add ones you trust.

New files and changes to `shortcuts.json` show up after **Options+ settings > Restart Logi Plugin Service**. Edits to an existing script apply straight away.

## Limits

- The value beside a dial is the last one it set. It does not follow changes made with the mouse until you turn the dial again.
- Each step of a dial is an entry in Affinity's history. Fast turns are merged into fewer steps.
- Affinity's scripting cannot switch tools or studios, paint, or read the brush size.

## Not confirmed yet

- The app ID of the Mac App Store version. If the profile does not come up on its own, run `osascript -e 'id of app "Affinity"'` and compare it with `src/DialcraftApplication.cs`.
- Windows. The code is written for it, but the package is for Mac only until it has been tested there.
- The default keys in `shortcuts.json` against Affinity 3.
- How smooth dials feel on large documents.

## Build

Install the [.NET 10 SDK](https://dotnet.microsoft.com/download), then:

```bash
dotnet build src -c Release
```

On Windows and macOS this also registers the build with Logi Plugin Service, so it appears in Options+. To make an installable package:

```bash
dotnet tool install --global LogiPluginTool
logiplugintool pack ./bin/Release ./Dialcraft.lplug4
```

Run the tests:

```bash
dotnet test tests/DialcraftPlugin.Tests
node --test tests/affinity.test.mjs
```

Scripted actions live in `src/Resources/affinity.js` and are listed in `src/Affinity/Catalog.cs`; add to both.

Texts for the Logi Marketplace listing are in [marketplace](marketplace/listing.md).

Released under the [MIT License](LICENSE).

Dialcraft is an independent project. It is not made or endorsed by Canva or Logitech. Affinity is a trademark of its owner.
