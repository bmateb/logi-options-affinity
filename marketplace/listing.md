# Logi Marketplace listing

Paste these into the [submission form](https://marketplace.logi.com/contribute).

**Name:** Dialcraft for Affinity

**Short description** (120 characters at most)

Edit in Affinity with dials and buttons: adjustments, layers, transforms, tools and your own scripts.

**Long description** (500 characters at most, no links)

For photographers and designers who use Affinity on a Mac. 327 buttons with icons, ready-made keypad pages and 40 dials for tools, adjustments, live filters, layers, blend modes, selections and text. Change the shortcuts and add your own scripts. Requires Affinity 3.3.3 or newer with Enable Affinity MCP turned on in its settings. Connects only to Affinity on your computer and collects no data. Independent plugin, not made or endorsed by Canva.

**Platform:** macOS

## FAQ

**How do I set it up?**
In Affinity, open Settings > Model Context Protocol, turn on Enable Affinity MCP, then quit and reopen Affinity. Install the plugin and assign its actions in Logi Options+.

**What does Enable Affinity MCP do?**
It lets programs on your computer run scripts in Affinity. The plugin uses it to change your document. It connects only to Affinity on the same computer.

**Can I add my own actions?**
Yes. The Open My Files button opens a folder where you can edit the keyboard shortcuts and add JavaScript files. Each file becomes a button or dial that runs in Affinity when you use it. The plugin comes with no extra scripts and never downloads any. Only add scripts you trust.

**Does it collect data?**
No. Select Subject and Remove Background start Canva features inside Affinity, which need a paid Canva plan and an internet connection.

**A tool button does the wrong thing.**
Tool buttons press Affinity's keyboard shortcuts, and some keys mean different tools in different studios. Use the page for the studio you are in. If you changed shortcuts in Affinity, change them in shortcuts.json too.

**The Zoom or Rotate Canvas dial does nothing, or moves the page.**
Keep the pointer over the document. These dials hold Option (zoom) or Command (rotate) and scroll, so try that by hand first. If it does not work by hand, a scrolling option has to be turned on in the settings. Also allow Logi Plugin Service in System Settings > Privacy & Security > Accessibility.

## Before submitting

- [ ] Tested on a Mac with the console and the current Affinity
- [x] Support and home page links in `src/package/metadata/LoupedeckPackage.yaml` open for everyone
- [ ] Licence agreement reviewed and published
- [ ] Screenshots show the real plugin, without Affinity or Logitech logos
- [x] Version set to 1.0.6 and the package passes `logiplugintool verify`
- [ ] Logitech Marketplace Developer Agreement read and accepted
