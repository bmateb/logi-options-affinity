# Logi Marketplace listing

Paste these into the [submission form](https://marketplace.logi.com/contribute).

**Name:** Dialcraft for Affinity

**Short description** (120 characters at most)

Edit in Affinity with dials and buttons: adjustments, layers, transforms, tools and your own scripts.

**Long description** (500 characters at most, no links)

For photographers and designers who use Affinity on a Mac. Turn a dial to change exposure, contrast, layer opacity, rotation and more, and use buttons for tools, masks, alignment and combining shapes. You can change the keyboard shortcuts and add your own scripts as actions. Requires Affinity 3.3.3 or newer with Enable Affinity MCP turned on in its settings. Works only on your computer and collects no data. Independent plugin, not made or endorsed by Canva.

**Platform:** macOS

## FAQ

**How do I set it up?**
In Affinity, open Settings > Model Context Protocol, turn on Enable Affinity MCP, then quit and reopen Affinity. Install the plugin and assign its actions in Logi Options+.

**What does Enable Affinity MCP do?**
It lets programs on your computer run scripts in Affinity. The plugin uses it to change your document. It connects only to Affinity on the same computer.

**Can I add my own actions?**
Yes. The Open My Files button opens a folder where you can edit the keyboard shortcuts and add JavaScript files. Each file becomes a button or dial that runs in Affinity when you use it. The plugin comes with no extra scripts and never downloads any. Only add scripts you trust.

**Does it collect data?**
No.

**A tool button does the wrong thing.**
Tools, brush size and zoom use Affinity's keyboard shortcuts. If you changed those in Affinity, change them in shortcuts.json too.

## Before submitting

- [ ] Tested on a Mac with the console and the current Affinity
- [ ] Support and home page links in `src/package/metadata/LoupedeckPackage.yaml` open for everyone
- [ ] Licence agreement reviewed and published
- [ ] Screenshots show the real plugin, without Affinity or Logitech logos
- [ ] Version set to 1.0.0 and the package passes `logiplugintool verify`
- [ ] Logitech Marketplace Developer Agreement read and accepted
