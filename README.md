# OpenRotMG-Unity

A **Unity 5.4.1f1 port of the original [OpenRotMG](https://openrotmg.org/) Flash game**. Start a solo adventure in your browser or download the client for **Windows (32-bit and 64-bit), Android (ARMv7) and Xbox 360**.

**[Play in your browser](https://olivrrm.github.io/OpenRotMG-Unity/)** · Singleplayer and tutorial on desktop. Progress stays in this browser.

**[Latest release](https://github.com/OlivrrM/OpenRotMG-Unity/releases/latest)** &nbsp; [Windows 64-bit](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.5.2/OpenRotMG-Unity-Windows64.zip) · [Windows 32-bit](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.5.2/OpenRotMG-Unity-Windows.zip) · [Android APK](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.5.2/OpenRotMG-Unity.apk) · [Xbox 360](https://github.com/OlivrrM/OpenRotMG-Unity/releases/download/v0.5.2/OpenRotMG-Unity-Xbox360.zip) · [Setup and controls](GUIDE.md)

<table>
<tr>
<td width="50%" valign="top"><img src="Docs/Online.png" alt="Players gathered in the online Nexus"><br><b>Online co-op</b><br>Use the downloadable client to join the same worlds as Flash players. Select a friend on the minimap or click their name in chat to teleport to them.</td>
<td width="50%" valign="top"><img src="Docs/LocalBattle.png" alt="A Wizard casts a spell on the beach with Classic graphics"><br><b>Singleplayer</b><br>Explore the Realm with a separate offline character. This beach fight shows the game with Classic graphics.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/Legacy.gif" alt="Bronze 6 in the pixel HUD, the 2010 title, saved Wizard and gravestone"><br><b>Legacy UI and sounds</b><br>Use the pixel font and compact HUD from early Flash builds. You can also switch on the original sound effects and fame badges.</td>
<td width="50%" valign="top"><img src="Docs/Carousel.gif" alt="The Legacy UI class carousel turns from Wizard to Priest"><br><b>Choose your class</b><br>With Legacy UI and Legacy Menus enabled, use the arrows to browse all 13 classes. Locked classes show their unlock requirements.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/Spellfire.gif" alt="Glowing projectiles over lava and a rippling shoreline in widescreen"><br><b>Enhanced graphics</b><br>Turn on water reflections, moving shadows and glowing spells while keeping the original pixel art. Available in the browser on supported GPUs.</td>
<td width="50%" valign="top"><img src="Docs/Compact.png" alt="Dual touch sticks and a directional aiming guide"><br><b>Touch controls</b><br>Tap HP for health or MP for mana. Tap Ability to cast at the crosshair. To aim first, hold Ability and slide your finger into the Fire circle. Lift to cast, or slide back to Ability to cancel.</td>
</tr>
<tr>
<td width="50%" valign="top"><img src="Docs/TrainingSign.png" alt="Floor messages guide a Wizard through the tutorial"><br><b>Tutorial</b><br>Follow the messages on the floor, try your first spell and equip a ring without risking your online character.</td>
<td width="50%" valign="top"><img src="Docs/Loot.gif" alt="Taking a potion and moving to the next item in a loot bag"><br><b>Controller</b><br>Hold LT to aim and release to cast. Tap B for mana or click the left stick for health. At a bag, press Y to select the first item and X to take it.</td>
</tr>
</table>

### Setup and help

- **Graphics** — Open Options → Graphics to switch between Classic and Enhanced. For the carousel, open Legacy and enable both **Legacy UI** and **Legacy Menus**.
- **Getting started** — Move with WASD, aim and fire with the mouse, and press Space to use your ability. Esc opens Options. Online death is permanent, so try the tutorial first.
- **Saves and multiplayer** — The browser saves progress in your current browser profile. Clearing site data erases it. Download the client for online play.

### Technical notes

Windows starts a local server for Singleplayer. WebGL, Android and Xbox 360 run a smaller world directly in the client. An Xbox 360 test build reached the official Nexus in Xenia. Physical Xbox 360 networking and Android gameplay still need testing.

[Controls, troubleshooting and build instructions](GUIDE.md)
