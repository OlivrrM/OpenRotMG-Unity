# OpenRotMG-Unity

This **Unity 5.4.1f1 port of the original [OpenRotMG](https://openrotmg.org/) Flash game** preserves the original look and feel by default. **Enhanced Graphics** and the **Legacy** settings are optional.

**[Play in your browser](https://olivrrm.github.io/OpenRotMG-Unity/)** · Singleplayer and Tutorial run immediately. For the official realms, download the **[WebGL launcher for Windows 64-bit](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.6.5/OpenRotMG-Unity-WebGL-Windows64.zip)**, extract the ZIP and run `OpenRotMG-Web.exe`. Keep it open while you play in your browser.

**[Latest release](https://github.com/OlivrrM/OpenRotMG-Unity/releases/latest)** &nbsp; [Windows 64-bit](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.6.5/OpenRotMG-Unity-Windows64.zip) · [Windows 32-bit](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.6.5/OpenRotMG-Unity-Windows.zip) · [Android APK](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.6.5/OpenRotMG-Unity.apk) · [Xbox 360](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.6.5/OpenRotMG-Unity-Xbox360.zip) · [Setup and controls](GUIDE.md)

<table>
<tr>
<td width="50%" valign="top"><img src="Docs/Online.png" alt="Players gathered in the online Nexus"><br><b>Online co-op</b><br>Join the official realms from the WebGL launcher or the native client. Select a friend on the minimap or click their name in chat to teleport to them.</td>
<td width="50%" valign="top"><img src="Docs/LocalBattle.png" alt="A Wizard casts a spell in a beach battle"><br><b>Singleplayer</b><br>The native Windows client starts a local OpenRotMG server on your PC. The browser, Xbox 360 and Android versions run offline without a server or bots. You get one character slot, simpler enemy behavior and equipment drops tailored to your class.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/Legacy.gif" alt="Legacy HUD, title, saved Wizard, rotating class selection and gravestone"><br><b>Legacy UI and sounds</b><br>Browse all 13 classes on the rotating Legacy Menus screen. Mix early Flash sounds, pixel lettering and fame badges with your preferred graphics.</td>
<td width="50%" valign="top"><img src="Docs/Xbox360.gif" alt="Opening the Xbox Guide over the OpenRotMG title screen on a real Xbox 360"><br><b>Xbox 360</b><br>Play the tutorial and singleplayer offline on a compatible Xbox 360. Save your character and Vault on the console and pick up where you left off, even without a PC.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/Spellfire.gif" alt="Glowing projectiles over lava and a rippling shoreline in widescreen"><br><b>Enhanced graphics</b><br>Turn on water reflections, moving shadows and glowing spells while keeping the original pixel art. Available in the browser on supported GPUs.</td>
<td width="50%" valign="top"><img src="Docs/Compact.png" alt="Dual touch sticks and a directional aiming guide"><br><b>Touch controls</b><br>Tap HP for health or MP for mana. Tap Ability to cast at the crosshair. To aim first, hold Ability and slide your finger into the Fire circle. Lift to cast, or slide back to Ability to cancel.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/TrainingSign.png" alt="Floor messages guide a Wizard through the tutorial"><br><b>Tutorial</b><br>Follow the messages on the floor, try your first spell and equip a ring without risking your online character.</td>
<td width="50%" valign="top"><img src="Docs/Loot.gif" alt="Taking a potion and moving to the next item in a loot bag"><br><b>Controller</b><br>Use twin sticks to move and aim independently. Navigate menus, compare equipment, collect loot and cast abilities from the controller.</td>
</tr>
</table>

### Setup and help

- **Getting Started** — Move with WASD, aim and fire with the mouse, and press Space to use your ability. Esc opens Options. Online death is permanent, so try the tutorial first.
- **Graphics** — In Options → Graphics, turn on **Enhanced Graphics** for lighting and reflections. For the class carousel, open Legacy and enable both **Legacy UI** and **Legacy Menus**.
- **[Guilds and vaults](GUIDE.md#guilds-and-vaults)** — Type `/guildmenu` in online chat to manage your guild. Approach a locked vault chest to see its price.
- **Saves and multiplayer** — Choose **Play → Play as guest** or **Sign in** in the WebGL launcher. GitHub Pages and the launcher keep separate browser saves. [Browser setup](GUIDE.md#webgl)
- **[Workshop](GUIDE.md#workshop)** — Press **F2** on the title screen to open the offline level and pixel editor. In a browser, click the game first. Export a room as `.wmap` or a whole project as `.realm`. The editor requires a mouse and keyboard and is unavailable on Xbox 360.

### Technical notes

An Xbox 360 test build reached the official Nexus in Xenia. If a console times out before login, try the optional [LAN bridge](GUIDE.md#xbox-lan-bridge). Physical Xbox 360 online play and Android gameplay still need verification.

[Controls, troubleshooting and build instructions](GUIDE.md)
