# Dialcraft for Affinity

A Logi Options+ plugin that controls [Affinity](https://www.affinity.studio) (version 3, "Affinity by Canva") from the MX Creative Console and other Logitech devices that support Logi Actions.

Most actions run inside Affinity through its built-in scripting, so dials change real values: turn *Exposure* and an exposure adjustment layer appears and follows the dial. Tools, brush size and zoom cannot be scripted, so those are sent as keyboard shortcuts.

## Set up

You need a Mac, Affinity 3.3.3 or newer, and Logi Options+ with Logi Plugin Service 6.4 or newer.

1. In Affinity, open **Settings > Model Context Protocol** and turn on **Enable Affinity MCP**. This lets programs on your computer run scripts in Affinity.
2. Quit Affinity and open it again.
3. Double-click `Dialcraft.lplug4` to install the plugin, or [build it](#build).
4. In Options+, select your console and assign actions from **Dialcraft for Affinity**. The profile comes up whenever Affinity is in front.

## Actions

There are 327 buttons and 40 dials. 153 buttons and 29 dials run inside Affinity; the rest press Affinity's own Mac shortcuts, taken from its [help pages](https://www.affinity.studio/help/workspace-shortcuts-workspace/).

### Keypad pages

You do not have to place the buttons one by one. Assign a **Keypad Page** to a key and press it: the keypad fills with that page's buttons, with a back key at the start and more pages if they do not fit.

| Page | Buttons |
|---|---|
| Tools, Pixel Tools, Vector Tools, Layout, Studios | Every tool that has a shortcut, painting commands, pages, and switching studios |
| Liquify, Develop, Panorama | The tools of those studios |
| File, Edit, View | Open, export, undo, clipboard, macros, zoom, guides, view modes |
| Layers, Arrange | Group, lock, order, masks, merge, align, flip, rotate |
| Shapes and Curves | Combine shapes, join, break and smooth curves, stroke position |
| Adjustments, Live Filters | Add any of the 19 adjustments or 30 live filters as a layer |
| Blend Modes | 23 blend modes |
| Photo | Automatic corrections, select subject, remove background, reduce noise |
| Selection, Text | Pixel selections, text style, alignment and special characters |
| My Buttons | Your own shortcuts and scripts |

A tool key does what it does in the studio you are in: `C` is Crop in the Pixel Studio and Corner in the Vector Studio. Use the page that matches the studio.

### Dials

| Dials | |
|---|---|
| Layer | Opacity, blend mode, select layer, stroke width |
| Transform | Move, rotate, scale |
| Adjustment | Exposure, brightness, contrast, shadows, highlights, temperature, tint, vibrance, saturation, hue, levels |
| Live filter | Gaussian blur, clarity, sharpen, vignette, noise |
| Brush | Size, hardness, rotation, choose brush |
| Text | Font size, tracking, leading, baseline |
| View | Zoom, rotate canvas |
| Other | Undo / redo, page, grow / shrink selection, select node |

**Rotate Layer** turns the selected layers. **Rotate Canvas** turns only your view of the document, around the pointer, as holding `⌘` and scrolling does. **Zoom** does the same as holding `⌥` and scrolling. Keep the pointer over the document for both. If a dial does nothing or moves the page instead, try its gesture by hand: if that does not work either, a scrolling option has to be turned on in the settings first. Logi Plugin Service must also be allowed under **System Settings > Privacy & Security > Accessibility**. The **Reset Rotation** button sets it straight again.

Pressing a layer, adjustment or live filter dial resets its value. Adjustment and filter dials edit the matching layer on the selected layer, and add one if there is none.

### A layout to start from

| Control | Photo | Design |
|---|---|---|
| Dialpad dial | Exposure | Layer Opacity |
| Dialpad roller | Brush Size | Zoom |
| Keypad | Tools, Auto Levels, Add Snapshot, Empty Mask, Undo | Tools, Group, Align, Add / Subtract Shapes, Duplicate |

## Make it yours

Assign **Open My Files** to a button and press it to open your folder.

**Shortcuts.** If you changed a shortcut in Affinity, or want a button for something that has none, give it a shortcut in Affinity and add it to `shortcuts.json`. List only your changes: an entry with the `id` of an existing button changes that button, and a new `id` adds one. The built-in ones are in [shortcuts.json](src/Resources/shortcuts.json). `Mod` is the Command key. `ScrollUp` and `ScrollDown` turn the mouse wheel at the pointer with the modifiers held, such as `Alt+ScrollUp`.

```json
{ "id": "penTool", "keys": "Shift+P" }
{ "id": "myExport", "name": "My Export", "keys": "Mod+Alt+9" }
```

**Icons.** Put an SVG or PNG in `icons`, named after the button's `id`, such as `penTool.svg` or `Name.js.svg` for a script. It replaces the icon on the key. Files over 100 KB are ignored.

**Colours.** Each key has the colour of what it belongs to: cyan for the Vector Studio, purple for Pixel, coral for Layout, as on the studio tabs in Affinity, and Affinity's green for everything else. Change them in `colours.json`. Icons and names are dark grey, so choose light colours.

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

New files and changes to `shortcuts.json` and `colours.json` show up after **Options+ settings > Restart Logi Plugin Service**. Edits to an existing script apply straight away.

## Limits

- The value beside a dial is the last one it set. It does not follow changes made with the mouse until you turn the dial again.
- Each step of a dial is an entry in Affinity's history. Fast turns are merged into fewer steps.
- Affinity's scripting cannot switch tools or studios, paint, or read the brush size.
- Commands that have neither a scripting function nor a default shortcut are missing, such as the Retouching and Typography studios. Give them a shortcut in Affinity to add them.
- Select Subject and Remove Background are Canva features that need a paid Canva plan and a connection.
- Shortcuts follow your keyboard layout. Characters without a key of their own there, such as `[` on a Hungarian keyboard, are sent as a US keyboard would send them. If Affinity ignores one, give that command another shortcut in Affinity, such as `F13`, and put the same in `shortcuts.json`.

## Not confirmed yet

- Every single scripted button in the real app. Undo, Redo and the dials have been used there; the others are checked against the scripting reference and a simulated Affinity.
- The app ID of the Mac App Store version. If the profile does not come up on its own, run `osascript -e 'id of app "Affinity"'` and compare it with `src/DialcraftApplication.cs`.
- Windows. The code is written for it, but the package is for Mac only until it has been tested there.
- That Logi Options+ sends every key combination the way Affinity expects, above all those with punctuation keys.
- The studio colours. They are measured from compressed screenshots on Affinity's website, so they can be a shade off.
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

Scripted actions live in `src/Resources/affinity.js` and are listed in `src/Affinity/Catalog.cs`; add to both. Icons are chosen in `tools/icons.json` and written by `tools/icons.mjs`. The plugin icon is drawn in `tools/plugin-icon.svg`.

Texts for the Logi Marketplace listing are in [marketplace](marketplace/listing.md).

Released under the [MIT License](LICENSE). Icons are from [Tabler Icons](https://tabler.io/icons), also MIT ([licence](src/package/licenses/tabler-icons.txt)). They are not Affinity's own artwork.

Dialcraft is an independent project. It is not made or endorsed by Canva or Logitech. Affinity is a trademark of its owner.
