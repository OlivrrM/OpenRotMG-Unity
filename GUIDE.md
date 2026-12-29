# OpenRotMG-Unity player and build guide

[Download the builds](https://github.com/OlivrrM/OpenRotMG-Unity/releases/tag/v0.6.24)

## Start playing

**Windows** — Choose the 64-bit archive on 64-bit Windows, or use the 32-bit player for compatibility. Extract the whole archive and run `Play.cmd`. Both archives use the same folder layout. Extract them separately if you want to keep both. Keep the executable and its data folder together. Close the game before replacing a build. The game keeps player settings, guest identity and singleplayer data between updates. Press F11 or open Options → Graphics → Fullscreen Mode to switch displays. Returning to windowed mode restores the previous window size. You can resize the window or rebind the shortcut in Hot Keys.

**Xbox 360** — Extract the Xbox archive into its own directory on your test hardware. Launch `default.xex` beside the complete `Media` directory. Replace the directory and executable together when updating. This build uses Master player, Copy to HDD and Explicit Null Checks, with script debugging and scripts-only builds disabled. Sign in on controller one before launching the XEX. Choose a storage device if prompted. Wait for SAVING to disappear before quitting. A temporary-session warning means the game cannot retain a guest key, settings or an offline character across launches. The local test title ID is `4C54D7A9`. Its global uniqueness is unconfirmed. Check it against your installed titles before using storage. Each managed assembly needs its matching `.mono`, `.xex` and `.def` files. Previous ZIPs lacked the export lists. Extract the entire updated package together. Keep your own `OpenRotMG.localkey` safe when updating. Keep both TideTls files in `Media/Plugins`. Check your console date and time before signing in. The Xbox login client uses [BearSSL](https://www.bearssl.org/api1.html) with TLS 1.2 and ISRG Roots X1 and X2. An expired certificate, incorrect clock or an unexpected chain stops the request. No credentials are sent over plain HTTP to the online service.

If there is no verified address yet and the console cannot resolve `game.openrotmg.org` in 2.5 seconds, it tries the last authenticated IPv4 address or a bundled address for that service. Login still checks the original hostname and certificate. The game connection can reuse that address only for the same server. A change of server IP can make the fallback stale. Login and world entry have separate error messages. **Login TCP 443** means the game could not reach the HTTPS service. **TLS handshake** means it connected but could not complete secure login. Check the console clock and the two plugin files. **Roster response** means it is waiting for the character list. **Realm TCP 2050** means the list loaded but the game socket could not connect. Check outbound access on the indicated port. Port forwarding is unnecessary. A console that restricts title traffic to trusted services may still prevent direct play.

**Online play** — Open **Play** and choose **Play as guest**, **Sign in** or **Register**. Choose a character, or choose New character and an unlocked class. A new account starts with Wizard. Move up from the Nexus spawn to find realm portals. Stand on a portal and use the enter control. Escape to the Nexus before losing all HP. Menus do not pause the online world. The client uses the official HTTPS roster endpoint and the game host returned by OpenRotMG over TCP port 2050. Guest access is device specific. Remembering credentials is opt-in on supported native devices.

### Online accounts

- **Register** from Play on the device where you played as a guest. Enter your email, type your password twice and check the agreement box. Registration keeps your online guest characters and progress. If the connection drops during registration, try signing in before you register again.
- **Terms of Use** opens the [original Flash link](https://www.realmofthemadgod.com/TermsofUse.html) separately from the checkbox. That page returned HTTP 404 when checked for this release. Xbox 360 displays the address.
- **Current account** opens after registration or sign-in. Choose **Continue** to select a character. To reopen the dialog, select your email on the character screen or press **Y** on a controller.
- **Verify email** sends a link to your inbox. Check spam too. Follow the link to confirm, then reopen the account dialog to refresh the status.
- **Change password** asks for your current password and the new one twice. **Not you?** switches back to sign-in and removes a matching saved login.
- **Forgot your password?** on the sign-in screen requests a reset link. Wait at least a minute between verification and reset requests. The server limits both together.

### Windows singleplayer

Choose **Play → Singleplayer**. Leave Bots off or choose 1–20 with the arrows or D-pad. **Play** runs a private OpenRotMG server on this PC. Both Windows players bundle the same 64-bit server and Windows settings app. Singleplayer needs 64-bit Windows with .NET Framework 4.8. A character's death is permanent. Back to home saves and stops the world.

Select **Settings, accounts and backups** to open the Windows app. Its taskbar icon is the orange Wine Cellar Incantation. **Apply & close** saves the server settings. Account changes and backups take effect when confirmed.

- **Server** — Set the player limit (1–85, including bots), starting realms (1–8), seed, veteran bots and session lengths. Keep at least one slot for yourself. The bot count also appears on the Play screen.
- **Accounts** — Use [Export live account](https://openrotmg.org/export/) to download your online progress. Import the file, review the character count and choose a separate local password. Reimporting the same identity asks before replacing it. You can also export a local account, edit its login and switch accounts. Windows protects the selected login for the current user. **Use original guest** forgets that login. Local changes stay on this PC.
- **Backups** — Back up all accounts, restore a snapshot, or open the save and backup folders. The manager keeps ten automatic startup copies by default. It keeps manual and pre-change backups separately. Select your account again after restoring. For a move to another PC, close the game and copy the entire save directory, including `unity.guest`. Keep exports and backups private.
- **Updates** — **Check for updates** looks for OpenRotMG-Unity releases on GitHub. The standalone OpenRotMG Singleplayer app has its own updater. Download the matching client, launcher and server together, verify the archive against its published SHA-256 checksum and install in a fresh folder. Close the old player, then open `Play.cmd` from the new folder.
- **Logs** — Search recent messages, copy the filtered report or open a separate live window. During play, **Options → Server logs** opens it again.

#### Host or join a world

Select **Host or join a world**. For two Windows players on a trusted network, select your Wi-Fi, Ethernet or private VPN address and choose **Host world**. The invitation goes to your clipboard. Send it privately to your friend, who pastes it into **Join world** in the same build. Wait for the host to reach character select before joining. Windows may ask about the selected TCP port (47833 by default). This feature leaves firewall settings unchanged.

Guests use separate characters saved on the host. An invitation lasts for one session. In **Options → Server logs**, copy the invitation again or stop hosting and continue alone. Use only trusted networks or an encrypted private VPN. The invitation limits access but does not encrypt traffic. Keep the port off the public internet.

The [original launcher](https://openrotmg.org/single-player/) serves a browser game. Its LAN addresses and HTTPS trycloudflare.com links open in your browser after confirmation. Unity hosts use the Windows invitation format.

**Xbox 360 and Android singleplayer** — Choose Play → Singleplayer. Choose a class for a new character, or resume at the Nexus. Follow the path north to the Realm or go south to the Vault. Items stored in the Vault chest survive death. Quit through Options and let the save finish. Training uses a separate character.

The portable simulation reads the supplied Nexus, Vault, 2048×2048 Realm, Pirate Cave, Undead Lair and Oryx's Chamber maps. It runs in the client with nine active 16×16 blocks, 20 enemy updates per second and no bots. It has one character slot. The Windows version runs the Rust server. Portable play uses simplified enemy behavior, abilities, equipment progression and loot. Defeat five Realm enemies to open a Pirate Cave, twelve for an Undead Lair and twenty-four for Oryx's Chamber. No online accounts, merchants, guilds or paid currency are used in portable play.

**Android** — Install the signed APK on a device that can run 32-bit ARMv7 apps. This Unity 5.4.1f1 build declares API 9 as its minimum and targets API 26. ARM64-only systems are incompatible. Test a guest first. Compatibility with individual devices, old HTTPS stacks and recent Android releases still needs testing. Older GPUs use the lightweight classic renderer. Rotate the phone to switch between [landscape](Docs/Compact.png) and [portrait](Docs/Portrait.png). On Android 4.3 or newer, open **Play → Sign in → Sign in and remember me** to [save your login](#remembering-your-login) if secure storage is available.

- Hold the left stick to move. Hold the right stick to shoot and slide your thumb to move the cursor. Lift your thumb to stop shooting. The cursor stays put.
- Tap the right stick to click at the cursor. Slide it to move away from a nearby player, chat name or sidebar button without activating it. The stick also works inside the player menu. To drag an item, position the cursor over it, lift, then press the stick again and slide. Lift to drop it. Direct taps still work. Shooting pauses over the sidebar.
- Tap **Ability** to cast at the cursor. To aim a spell separately, press **Ability**, drag onto the right stick and lift to cast. Gold corners frame the target while you aim. Slide back onto **Ability** before lifting to cancel.
- Use **HP** and **MP** on the right for potions. **Camera** toggles centering. In landscape it sits below the rotation arrows on the right. In portrait it sits between the sticks. **Reset** restores the camera angle from the left in landscape or the bottom row in portrait. Change the camera zoom in **Options → Graphics**.
- Tap the minimap directly or tap the right stick with the cursor over the map to open the [teleport list](Docs/TouchTargets.png). Slide the stick to move the cursor off the map without opening the list. Players nearest the spot you tapped appear first. Select a name, then tap **Teleport**. Use the large **+** and **−** buttons to change the minimap scale.

The online character list shows empty slots alongside the next slot offer when available. The server supplies the price. Confirm the purchase to spend gold.

### Offline activities

Choose **Play → Tutorial** for the supplied tutorial and Kitchen on any platform. Follow the white messages on the floor. Use the last portal or return to the Nexus to leave training.

### Remembering your login

Choose **Sign in and remember me** on a private system. On Windows, supported Android devices and Xbox 360 the game stores both the account identifier and password after a successful online roster request. **Use saved login** signs in without retyping either value. **Sign in once** keeps the existing saved entry. Use **Forget saved login** to remove it. The explicit roster logout also clears it. Returning to the title leaves the saved entry available.

* Android saves the encrypted login on the device and protects its keys with [Android Keystore](https://developer.android.com/privacy-and-security/keystore). Anyone who can use the unlocked game can select **Use saved login**. Android versions older than 4.3 and devices without a working Keystore support session-only sign-in. If you lose access after a device change, forget the saved login and sign in again.
* Windows uses a local generic credential under your [Windows account](https://learn.microsoft.com/en-us/windows/win32/api/wincred/ns-wincred-credentialw). Software running as that user can read it.
* On Xbox 360, sign in on controller one and select storage. Before copying the extracted release from Windows, run `./PrepareLogin.ps1` from PowerShell in the directory containing `default.xex`. This creates a private random 64-byte `OpenRotMG.localkey`. Keep it beside the XEX and carry it forward when updating. Setup leaves any existing key untouched. Sign-in remains available without a key, with remembering disabled.
* The console player save contains an AES-CBC encrypted login with HMAC-SHA256 authentication. The installation file holds the separate encryption and authentication keys. Anyone with both the save and key could recover the login. Never upload or share a prepared game folder. If the key is lost, forget the old entry and sign in again with a newly prepared installation. Wait for saving to finish before exiting.

## Xbox LAN bridge

A **Login TCP 443** timeout happens before the password or character list is exchanged. Direct play is the default. If it times out and your Xbox can reach a trusted PC on the same private network, the PC can forward the two game connections.

1. Extract the Xbox release on that PC. Run `python XboxBridge.py` with Python 3.9 or later. Enter the PC and console LAN IPv4 addresses when prompted.
2. Copy the generated `OpenRotMG.lan` beside `default.xex` on the console. Leave the PC script running, restart the game and try a guest first.
3. The PC accepts TCP 14443 and 12050 only from the selected console address. The destinations are fixed to the game's login and realm services. The console still checks the login certificate. Use a trusted network, keep the ports off the public internet and never put passwords in the LAN file.
4. If the script reports no incoming connection, check the PC address, private firewall rules and whether the devices can reach one another. The bridge cannot fix a console that blocks LAN traffic. Stop it with Ctrl+C and remove `OpenRotMG.lan` to return to direct play.

## Pet items

Take a pet item into your backpack before using it. Double-click or Shift-click it, or select it with the controller and press X. Reusable pets such as Elf and Snowman work with every class. Use the same item again after its cooldown to dismiss the pet. Items marked **Consumed with use** are single-use.

## Guilds and vaults

Type `/guildmenu` in online chat to view invitations, the Chronicle, ranks, member contributions and the guild board. The Guild Register in the Nexus lets a named character start a guild for 1,000 account Fame. Leaders and officers can invite eligible nearby players through the player menu. An invite lasts one minute. Use `/guild` followed by a message for guild chat.

Select a Chronicle member to see the rank and removal actions available to you. Officers and above can edit the board. Leaders and the founder can upgrade the hall for Guild Fame. Use the guild menu to leave. The server decides eligibility, membership, charges and final results.

Stand near a closed vault chest to see the server price. Select Buy and confirm only if you want to spend the displayed gold. Moving away or a changed price cancels the offer. Unlocked chests work like storage.

## Controls

| Action | Controller | Keyboard and mouse |
| --- | --- | --- |
| Move | Left stick | WASD |
| Aim and set spell distance | Right stick for direction, hold LT to adjust distance | Mouse position |
| Fire | Hold RT | Hold left mouse |
| Ability | Hold LT, adjust with the right stick and release LT. B cancels. | Space or right mouse |
| Enter portal or interact with a vendor | A | 0 or click the sidebar action |
| Rotate and reset | LB or RB, click right stick to reset | Q or E, R to reset |
| Health potion | Click left stick | Assign Health Potion in Hot Keys or use the backpack number |
| Mana potion | Tap B outside of ability aiming | Assign Mana Potion in Hot Keys or use the backpack number |
| Inventory and nearby loot | Y selects the first occupied bag slot. LB switches to the backpack and back, or to equipment away from a bag. | Point to an item or assign an inventory key in Hot Keys |
| Move item | A then A. B cancels a move. Left and right wrap within a row. | Drag between HUD slots |
| Use, equip or take | X in inventory. After a take, selection advances when the slot clears. | Double-click an item or Ctrl-click to take it from a bag. Shift-click uses a consumable or a reusable pet in your backpack. Press 1–8 for backpack slots. |
| Drop an item | RB on a backpack item in inventory, then confirm | Drag a carried item onto the playfield to drop it immediately, or press Delete over a backpack slot and confirm |
| Nexus | X during play | Insert |
| Toggle autofire | Optional Stick Fires setting | I |
| Center on player | Hold RB and click right stick | Assign Toggle Centering of Player in Controls |
| Players and trade | D-pad up | P |
| Zoom minimap out or in | D-pad left or right | − or =, keypad − or +, minimap arrows or wheel |
| Teleport | D-pad down, select a player, A | Click a minimap marker, select a name, click Teleport |
| Camera zoom in or out | — | ] or [ |
| Performance stats | — | F3 |
| Toggle fullscreen | Console uses the entire display | F11 |
| Chat | Back | Enter, / for commands, Tab for tells, G for guild |
| Chat history | — | Page Up and Page Down |
| Menu | Start | Esc |
| Select and go back | D-pad, A and B | Arrows, Enter and Esc |

**HP and MP shortcuts** use regular potions first, then other backpack items that restore only the matching resource. This includes Healing Ichor for HP. Smaller restores go first within each group, with backpack order breaking ties. Group restores such as Snake Oil and Pollen Powder come last. Items with extra effects, including Coral Juice and Holy Water, require manual use.

The shortcut skips a full bar, HP while Sick and MP while Quiet. Potion Counts and the mobile buttons include all remaining elixir doses. These rules apply to keyboard, controller and touch shortcuts. Use a specific backpack slot to pick an item yourself.

**When a bag overlaps a portal**, the sidebar shows **Enter** above the eight loot slots. Click Enter or press **0** to use the portal. You can still take items normally. On a controller, **A** enters the portal and **Y** opens the inventory with the first available item selected.

**Dragging an item onto the playfield drops it without a prompt.** This applies to the online and Windows singleplayer sessions. The client ignores releases on the black borders and unused sidebar space. In the inventory, X takes, equips or uses an item. In the text keyboard it deletes a character.

Long messages such as the roster from `/who` wrap across chat lines. Use Page Up and Page Down to read the full list.

Hover over a merchant’s item in the world or the purchase panel to see the item description, stats, class restrictions, price and required rank. Hovering never starts a purchase.

When the server supplies your account lists, select another player to lock or ignore them. Locked players take priority in the nearby list. Ignore suppresses their chat and speech bubbles. The server saves these changes. Use Unlock or Unignore from the same menu to reverse them.

The controller keyboard uses A to type, Y to change case, RB for symbols, X to delete and Start to submit. The trade window highlights offered items. Review the exchange with Y or Tab before accepting. Changes to either offer reset the confirmation.

In Options, the D-pad or left stick moves between rows and columns. Use **LB/RB** to switch tabs. Press **Y** to jump straight to Continue, then move left or right for Reset or Back to Home. Press **Y** again to return to your previous setting. Moving up from the first row also reaches Continue.

**Aim Guide** starts on for controllers. Turn it off in QoL to hide the line completely. Ordinary aiming stays at full range. Hold the ability trigger to bring the cursor closer. Black-outlined gold corners frame your chosen crosshair until you cast or cancel, even with Aim Guide off. In **Options → Controller** or **Hot Keys**, select an action, press A, then press the new button, trigger or D-pad direction. Already assigned buttons swap places. Menu controls stay fixed. Wait seven seconds to cancel a change.

In **Options → Graphics → Cursor**, choose Flash, Cross, Diamond, Dot or Open Ring. The mouse starts with Cross. Controller and touch start with Flash. Hold the controller ability trigger to aim out to the edge of the playfield. On touch, tap Camera to switch between centered and offset views.

## Workshop

Press **F2** at the title screen to open Workshop. On Android, connect a keyboard with an F2 key. Use a mouse and keyboard. The editor is available on Windows and Android. For comfortable editing, use a desktop. Xbox 360 omits the editor and custom adventure player.

Start with **Ember Coast**. Press **F5** to play the current room with a Sunspike staff. Take the northern portal and defeat the captain. F5 returns to the editor. Playtests have their own hero, loot, map state and rules. They cannot modify an online realm or your singleplayer save. To try another starting class or play from the first room, go to **World**.

### Build and test

- **Map** — Choose terrain, scenery, an enemy or a portal, then paint. Right-click samples the top visible layer. Scroll to zoom around the pointer and drag the middle button to pan. B paints, I inspects and E erases. Shift + erase affects just the brush layer. Copy a rectangle and paste it into this room or another room. Use the layer buttons below the map to look underneath an object. Home centers the view on the starting square.
- **World** — Generate a plain, island, keep or woodland from a seed. Each adventure can hold 16 rooms of 8 to 256 cells per side and 3,000 marks per room. Use Spawn to set the entrance. Paint a portal in each direction, then use Inspect to choose its destination. Visitors appear at the destination's spawn. The hero's first four slots are equipment. The other eight are backpack slots.
- **Pixels** — Choose Sprite, Tile or Cloth and a size before clicking **+ New art**. Paint, mirror, sample, flood fill or enter six hex digits. Copy a frame to animate it. Drawings through 16 px can hold four frames. 32 px drawings use a single frame. Load or save one frame as a square PNG up to 128 KiB. Alpha below 50% becomes transparent. Tiles use 8 × 8 pixels and inherit physics from the terrain you select. Use Wear cloth for the main color or pick a trim under World. The project can hold 34 drawings.
- **Designs** — Create up to 128 items or enemies using game templates. Set a sprite and shot art from Pixels. An item's template determines its equipment slot. Choose a compatible hero, or put the item in a loot bag. Set an ability or consumable effect, stat bonus, tier and projectile path. For an enemy, edit movement, health, volleys, status effects and second phase. Set the HP threshold to zero to skip that phase. Timing marked / 10 uses tenths of a second. Use **Sync all placed copies** to replace behavior and sprite overrides on existing enemies. Loot, signals and size are preserved.
- **Rules** — Click **+ Rule**, choose a trigger and action, and place the marker. Rules run once per visit unless you choose Every N sec. Try **All defeated → Finish**. To unlock a portal after a boss fight, set the enemy's Kill signal and the portal's Unlock signal to the same positive number. Signals persist across rooms. A separate **On signal** rule can open a wall at target X and Y. Use more rules to spawn reinforcements, award items, fire projectiles, change terrain or enemy behavior, or update the checkpoint for the next visit. Rules are built-in actions. Projects cannot run arbitrary code.

### Share and reopen

Use **Files → Export everything** or Ctrl + S to save a single **.realm** bundle up to 8 MiB. Export before closing the application. On Windows, choose **Open folder** to find your file. Your friend can put it in their own Workshop folder, click **Open .realm**, select the file and press F5. Everyone needs a compatible client. You can undo edits with Ctrl + Z and redo with Ctrl + Y.

**Export current room** writes a compressed **.wmap** for server map tools. It contains terrain, a spawn region and one object per cell. An encounter takes precedence over scenery at the same position. Custom tiles and actors fall back to their base game IDs. Rules, inventory, drops, art and inter-room links require the .realm file. The editor reads .realm projects and PNG art. It only exports .wmap.

## Portal names

**Shift-click a dungeon entrance** in the world or its **Enter** panel to call it in chat. For example, Snake Pit sends `snake here` and Undead Lair sends `UDL here`. Each portal has its own 10-second cooldown. Three separate drops can be called immediately, even if they lead to the same dungeon. A blocked call shows a private countdown. Clicking **Enter** normally still enters the dungeon.

Timed dungeon entrances pulse white during their last five seconds. **Flashing** controls this warning in both graphics modes. A server flash takes priority. Without one, online timing starts when the portal first comes into view, so you might miss the warning if you arrive late. Only the server closes online entrances. In lightweight singleplayer, dropped Pirate Cave and Undead Lair entrances last 30 seconds, even if you walk away. Permanent return portals stay open.

The realm entrances in the Nexus show the realm name and player count. Object names, including gravestones and Realm entrances, stay fixed to the object. Players walk in front of the lettering. For a dungeon such as Pirate Cave, stand by the entrance to see its name in the lower right above **Enter**.

## Graphics and settings

Footsteps drive a damped wave simulation. The shoreline foam, directional glints and lava spray are visual effects. Shadows use softened projections and nearby solid objects darken the ground under them. Material normals, roughness and metallic response are estimates derived from pixels in the world atlas. Menu graphics and text use their own unlit rendering.

The classic 800 × 600 stage scales to fit the display. Side borders on widescreen displays keep the original 4:3 proportions. Both graphics modes use the imported sprite sheets, outlined characters and items, and orthographic 3D geometry. Move the pointer over a bar to see exact values. Hover over an item for details, scroll over the minimap to zoom, and click a nearby player to open their interaction menu. The minimap uses the Flash zoom progression from four pixels per tile down to the scale for the current world. Distant players appear at the edge. To choose among overlapping markers, click a name in the list before choosing Teleport. WASD keeps moving your character while the selector is open. Use the wheel or arrow keys to reach more than six names. Escape or B closes the list. Teleports wait for the server to approve the move. The client checks the world permission, paused or invisible targets, players who have left, and the ten-second cooldown.

Approach the character changer to return to the roster. The name changer requires a registered account. The first name is free and a later change costs 1,000 gold. Check the price shown in the confirmation dialog. Merchant offers also require confirmation. A full roster shows the next character slot and its server price when available. The X on a character opens a permanent deletion confirmation. No transaction is retried automatically.

The upper-right toolbar icon opens options in the Nexus and Vault and returns you to the Nexus in the field.

Press Esc or Start to open Options. The six tabs are Controls, Hot Keys, Chat, Graphics, Sound and QoL. Esc and Start remain fixed. Switch tabs with the mouse, arrow keys or controller bumpers. Select a key on Windows to reassign it. Esc cancels rebinding. R resets the view to the angle chosen in **QoL → Default Camera Angle**. Choose 0 or 45 degrees with touch or mouse input. The same slot shows **Aim Guide** when using a controller. New desktop settings start with Allow Camera Rotation off, following the supplied Flash defaults. Turn it on under Controls for Q and E or controller bumpers. Existing saved rotation preferences carry over. On the console, controller rotation defaults to on. Assign Toggle Centering of Player in Controls. Assigning a key removes its previous action. Press F3 to show performance stats. When reporting a slowdown, include the graph, frame cap, P95 frame time, peak, graphics device and build. Network diagnostics show traffic in both directions, server tick interval, observed tick rate, jitter, longest gap and time since the last packet and tick. The client measures these gaps when it processes messages, so a local freeze can increase them. They do not measure round-trip latency. Graphics includes Draw Shadows and Show Quest Portraits. Chat includes Text Bubbles. Losing focus releases input and clears autofire. It leaves the current screen open and the world running. F11 is retained as a Windows shortcut. Using a controller switches the settings to controller bindings and opens a controller keyboard for text entry. Mouse or keyboard input restores the desktop interface. The game continues online while menus are open.

**Show fame gain** displays orange `+N Fame` and yellow `+N Gold` above your character. They scroll up like XP and stack when earned together. Loading a character, changing maps, spending gold or changing your account fame won’t trigger a popup.

Scroll long tabs with the mouse wheel, drag the scrollbar or navigate with the controller. Damage Flash starts on. Existing guard and health bar choices carry over. Item Tiers adds T0 and higher or UT to equipment. Mana Bar shows MP at your feet. My Health Bar keeps your HP and MP bars together. Player Health Bars and Enemy Health Bars work independently. Bar Numbers keeps exact values visible on the sidebar. Bag Previews shows the known contents of every loot bag on screen. You still need to approach a bag to take items. Potion Counts shows the number of doses available to each shortcut on the HP and MP bars.

Hover over any stat, HP or MP to see what it does. This works with either HUD, even with Maxed Stats off.

* **Maxed Stats** highlights capped attributes in gold and adds an X/8 count next to your name. The count stays white until all eight are maxed, when it turns gold. HP and MP count too. Equipment bonuses are subtracted before comparing each stat with your class limit. Hover over a stat in either HUD to see **base stat / class cap**. A Paladin with 45 DEF including 20 from gear sees **Base DEF 25/25**. Hover over HP or MP to compare your base capacity with the class cap. Taking damage or casting a spell leaves that number unchanged. The highlighted row follows your pointer.
  * The number after **|** on each stat tells you how many standard potions you need at your current level. Life and Mana potions add five points each, so a gap of six takes two potions. Other stat potions add one point each. Moving away restores the usual display, including any HP and MP potion counts.
* **Mundane Guard** blocks abilities. **Thirsty Guard** blocks potions from your inventory, including stat potions and hotkeys. You can still Shift-click a potion in a ground bag. **Teleport Guard** blocks player teleports through the UI and the `/teleport` command. These three QoL switches are independent and start off on a fresh profile.
* **Mark Bots** gives confirmed bots a [diamond in their rank color](Docs/BotRanks.png). Human players keep their stars. The client checks the server’s private `/who` list on entry and when unknown players arrive, at most once every six seconds. You can still use `/who` yourself.
* **Minimap Bags** filters loot icons from Brown+ through White, or hides them. **Damage Colours** changes ordinary enemy damage numbers from green to red as health falls. **Center On Player** saves the camera position preference.

**Graphics** lets you zoom out up to 300%, reduce other players' opacity while keeping their health bars readable, hide ally shots, and switch sprite outlines, glow, hit particles, ability effects and enemy flashing independently. Area warnings remain visible. On Windows and Android you can set a frame rate target of 60, 120, 144 or 240 FPS. Hardware limits still apply.

In **Controls**, Contextual Click enables item double-click actions. Bag Swap lets you exchange compatible gear from a bag when your backpack is full. Right-Click Ability controls mouse casting. Double Click for Gold opens the gold page from your currency totals. **Chat** includes gameplay tips and sidebar panels for trade requests and guild invitations. Turning off a panel keeps the chat message.

Your stars appear at the top left in the Realm, Nexus and dungeons. Legacy Rankings replaces that badge. Your account fame and gold stay at the top right in both HUDs.

While **Hallucinating**, you see random creature sprites in place of players and other objects. The same object keeps its disguise until your vision clears. Its behavior stays the same. While **Hexed**, a player takes one of 44 randomly selected forms until the effect ends. Their class and equipment stay the same. Below 20% HP, player sprites pulse red in both graphics modes. Damage Flash controls the separate flash at the screen edges.

In **Options → Graphics**, enable Enhanced Graphics for sharp water reflections, gentle ripples and short, color-matched projectile trails. Pale projectiles pick up a narrow blue-grey edge over snow and other bright floors. It fades away over darker terrain and works with Projectile Glow on or off. The Mad Lab’s green and blue vats have bubbles that swell and burst directly in the water texture. Both glow faintly along the banks. The vats do not reflect the sky, scenery or characters. Ripples fade as they reach the shoreline and at the end of their lifetime. Ambient occlusion adds contact shading around solid objects and along the foot of block walls. Sprite shadows soften as they turn edge-on. The original player skin palette gets a gentler response than metal and cloth.

Enhanced Graphics includes color grading on supported GPUs. The lightweight renderer skips this pass. **Projectile Glow** appears when Enhanced Graphics is active. It starts on and remembers your choice. Physical shots generally use 20% of the magic glow. The pale White Bullet uses 29%. Weapons determine player shot lighting, and each enemy attack has its own setting. Turning glow off keeps short motion trails.

### Graphics → Legacy

Open **Options → Graphics → Legacy** to change these settings. Your existing choices carry over. [See the settings](Docs/LegacySettings.png).

* **Legacy UI** switches to pixel lettering, compact bars, an inset inventory and yellow system messages. Hover over HP or MP to see current character fame and the next class quest goal inside the green bar, for example `190/400`. After the final goal it shows `MAX` in place of the target. The balance beside the orange icon is your account fame. Enhanced Graphics works with either UI. The pixel alphabet is a recreation. Early portraits are used where available. Other classes and custom outfits use their regular sprites. World movement and attack animations stay the same.
* **Legacy Menus** appears only when Legacy UI is on and starts off. It switches all four screens together, including the [main menu](Docs/LegacyTitle.png), [saved characters](Docs/EarlyRoster.png), [class carousel](Docs/Carousel.gif) and [gravestone](Docs/EarlyDeath.png). Press Esc or Start for Options on the title. Use Tab, controller Y or More in the lower right for the full menu. Exit on the gravestone returns you to the character flow.
* **Legacy Rankings** replaces player stars with the 36 Bronze, Steel, Gold and Platinum badges from the [2011 chart](https://www.realmeye.com/wiki/class-quests). Ranks use current character fame for everyone. Your rank stays in the upper left outside the Nexus too. A hollow chevron marks [Unranked](Docs/Unranked.png) when fame is zero or unavailable. Bronze 1 starts at one fame. Class quests, shop requirements and account balances are unchanged.
* **Classic Chat** uses yellow system messages and a colon after player names with either interface.
* **Legacy Sounds** is also in the Sound tab. Both switches share one preference. It switches supported weapons, hits, deaths, items and game events to the early effects. Newer events keep their regular sounds. The carousel uses its own original turn and entry cues whenever sound effects are on. All 17 mapped legacy events have clips. The standard effect `spell/heal_nova` is missing from the supplied sound folder and stays silent.

On the [saved character screen](Docs/EarlyRoster.png), switch slots with the arrows or D-pad. Enter or A plays the selected hero. Delete opens a confirmation. Tab, controller Y or Manage in the lower left opens the full list for account and slot actions. Select an empty slot for the [class carousel](Docs/Carousel.gif). Use the arrows, D-pad or stick to rotate through all 13 classes, each in its own place. The name is read-only. The Classes link in the full menu lets you browse without creating a hero.

[Confused](Docs/Confused.png) and other incoming conditions rise above the affected character in red over three seconds. Multiple conditions appear half a second apart. Small icons remain while the effects are active.

Enhanced Graphics keeps daylight exposure and projects sprites, clothing, walls and models onto water. Waves sample world coordinates. Fountain drops briefly brighten individual water pixels, then the splash spreads and fades. The lighting pass derives tangent normals, roughness and metallic response from the atlas palette. These are estimates, particularly for materials with similar colors. Shadows project onto ground from the sun and nearby lights. Transient combat effects and UI do not appear in reflections. With Enhanced Graphics off, ordinary hits leave the enemy’s sprite colors intact. Damage numbers and hit particles show the impact. Timed flashes use the color and timing sent by the server. The camera keys change the scale independently of minimap zoom. Standard zoom is 100% and Wide View starts at 67%. Health bars, a larger reticle, stick firing and swapped sticks can be enabled separately. **Options → Sound** has separate 0–100% sliders for Music, Sound Effects and Weapon Sounds. Drag the sliders or use Left and Right for 5% steps. Click a label or press A to mute and restore that channel. The speaker on the title and character screens restores the last music level. The Windows test loaded 175 of 176 distinct audio names referenced by the client and supplied objects. The supplied files lack `spell/heal_nova`. No substitute plays for this clip.

The title art, background map, Myriad Pro regular and bold type, and geometry references come from the supplied SWF. This UI adapts the 2012 layout for OpenRotMG-Unity. Options takes the editor position on the title bar, Legends shows the local practice record, and the account flow retains guest access and a controller keyboard. The exact behavior of every original Flash screen has not been reproduced.

Classic rendering uses 50 stage pixels for each ground tile and per unit of elevation. White Bench geometry follows the server's connection data, with adjacent cells used when the data is absent. Composite tiles use neighboring terrain. Walking and attacks read the available sprite columns for each direction. Attack duration follows the weapon and dexterity, including status effects. The importer preserves timed animation sequences, animation probability, shared timing and moving terrain. The client combines higher-priority ground tiles with the 4 × 4 masks from the supplied movie. Side mask variants are picked deterministically for each neighborhood. The Flash player randomly selects a variant on a cache miss, so exact pixels can vary. The red glow follows server stat 59. In this server revision a player qualifies when an eligible character from the account ranks in the top ten by awarded death fame over seven days, thirty days or all time.

## Flash comparison

The following changes use the supplied Flash file and object data. The original code references below identify what was compared.

| Area | Reference | Behavior in this build |
| --- | --- | --- |
| Sprites | TextureRedrawer, GameObject, the supplied character and grave definitions | Square one-stage-pixel outline at normal scale with a separate soft edge, darkening near the feet, names on the twelve grave types that request them and shadows on submerged players. The console shader uses fewer samples for the halo. |
| Speech | Flash speech balloon and network text handler | Regular 14 px Myriad Pro text in a 150 px field with the original grey fill, white border, clipped corners and pointer. NPC, guild, private and merchant speech have distinct colors. |
| Motion | Parameters, Player | The start and reset projection uses the Flash angle of 7π/4. Rotation is 3 radians per second. Confusion swaps and reverses movement axes before camera rotation and reverses turning. Slowed sets movement to 4 tiles per second before terrain modifiers, even with Speedy active. |
| Lava and bridges | Square, Player, object properties | Bare lava causes sinking and damage. Partial Red Floor and catwalks protect against both. The client checks the destination square after moving and tracks the 500 ms damage interval separately for each square. |
| Conditions and combat | ConditionEffect, GameObject.damage, HitEffect, ExplosionEffect | Animated status icons, rising damage numbers and fragments sampled from the current sprite. The data can override individual colors with BloodProb and BloodColor. A hit emits 10 fragments, a death 30 and a stopped projectile 3. |
| Spells | ShowEffect message 56 and the supplied server ability handlers | Potion, teleport, throw, nova, burst, line, area blast, ring and lightning particles. Some effects and exact particle timing still differ. Trails sample the path at fixed time intervals. Walls hide projectiles, trails and glows as the camera turns. Reflected light and shadows stay on the floor behind the base of the wall. |
| Inventory | EquipmentToolTip and slot handlers | Descriptions, tier, damage, range, bonuses, binding hints and restrictions come from the imported objects. Dragging from nearby bags and Shift-clicking consumables work with the ordinary double-click actions. The server confirms inventory changes. |
| Sound | ObjectProperties, Projectile, Player, Character, Container and inventory handlers | Local weapon volleys use the first projectile’s OldSound at 75% volume by default. The Energy Staff uses magicShoot. Consumables use use_potion. Indexed sounds come from packet 44. Music starts at 30% and can be raised to 100%. |

The server suppresses the shooter's own bullet damage broadcasts for enemies. A recent local hit followed by removal of that enemy within eight tiles can trigger a death burst. This is a visual inference only. It can misclassify a nearby despawn or miss a kill at high latency. No client-side reward or kill message is generated.

### Network comparison

A static review found 70 numbered message constants in the supplied Flash client. The Unity session has 28 incoming dispatch cases and 27 distinct outgoing message IDs. Those numbers count code paths only. A parsed message can have incomplete behavior, and several Flash messages serve no gameplay function in the supplied server.

| Remaining area | Flash message IDs | Result of comparison |
| --- | --- | --- |
| Guild creation, joining, invitations and ranks | 5, 8, 15, 40, 58, 77, 78 | Unity uses `/guildmenu` for invitations and guild management. Flash offered an invite panel or a chat prompt to use `/join`. Local tests cover the guild messages. Live administration still needs verification. |
| Global announcements, pictures and files | 9, 28, 55 | The corresponding Flash delivery paths are absent. Normal server chat and character notices use different messages. |
| Condition changes and client stats | 10, 75 | The client reads server-applied status flags. It does not send these legacy messages. |
| Credit refresh and other collision reports | 48, 51, 66 | The supplied server reads and discards these. The Unity client handles player hits, enemy hits, blocked shots and currency updates separately. |

The player menu reads list snapshots from message 46. Message 53 is sent only for a player action. The client waits for the server to return the updated list. Verification used simulated accounts.

## Image Saver

On Windows, double-click `Tools/SaveImages.cmd` in the source download with Python 3.9+ installed. Paste a public page URL and pick a folder. Start with one page, then raise the page limit to follow links on the same site. The default budget is 250 MB. On other systems run `python Tools/SaveImages.py` or pass the URL, `--pages 10`, `--mb 100` and `--output Images` for command-line use.

Use images you have permission to reuse. The tool checks HTML, lazy and responsive attributes, linked images, inline SVG and stylesheet backgrounds. It skips duplicate files, private network locations, files over 32 MB and unsupported formats. It does not sign in or run page scripts. Images loaded only after scrolling, script execution or a login may be missing. Review downloaded files, especially SVG, before importing them.

## Build from source

Use Windows and Unity 5.4.1f1. The build scripts expect the editor under `C:\Program Files\Unity\Editor`. Xbox builds also require the matching Xbox 360 player module and a configured SDK. The source package omits the SDK, player binaries, imported art, editor caches, private guest state and unrelated starter assets.

The art importer builds the classic sprite atlas.

From the workspace root, use PowerShell. For original sprites, place your own supplied game file at `Supplied\openrotmg.swf` before importing. Put the Build 100 movie at `Supplied\original-client.swf` beside it to include the selector and legacy effects. `Tools\ImportArt.ps1` runs `Tools\LegacyData.py` when both movies are present. Without the older movie, builds fall back to the class grid and standard effects. The import step needs FFDec in its default Windows installation folder, a JDK with javac and java on PATH, Python 3 and .NET Framework. The importer reads graphics, fonts, XML, sound references, map data and OBJ meshes without running Flash. It also copies the locally supplied file `Supplied\Realm of the Mad God Main Theme.mp3` into Unity Resources if present. The effects importer reads the game directories in `Supplied\Open-RotMG-Server-main\data\sfx` and optional overrides in `Supplied\sfx`. It skips the music folder. Audio event names refer to clips under `Assets/Tide/Resources/SuppliedSfx` in the Unity project. For example, the Energy Staff uses `magicShoot` for firing. The source ZIP excludes supplied graphics and audio. A build without the supplied assets uses fallback icons and lettering.

The source archive includes the server code, runtime data and license under `ServerSource`. In the development workspace the builder also recognizes `Supplied\Open-RotMG-Server-main`. BuildManager reads the Wine Cellar Incantation sprite directly from `Supplied\openrotmg.swf` for the Windows icon. BuildSolo uses Python 3.10+, Rust stable via rustup, the MSVC x64 build tools and the Windows SDK. Cargo uses the supplied lockfile. Once dependencies are cached you can pass `--offline`. BuildSolo adapts a copy under `Logs\SoloServer` and puts the server executable and required data under `Builds\Windows\Singleplayer`. Preserve the server data files byte for byte, including line endings, for its content checks.

```powershell
python Tools/BuildSolo.py
.\Tools\BuildManager.ps1
python Tests/SoloManager.py
python Tools/PortableWorld.py
.\Tools\ImportArt.ps1
.\Tools\Build.ps1 Prepare
.\Tools\Test.ps1
.\Tools\Build.ps1 Targets
.\Tools\Build.ps1 Windows
.\Tools\Build.ps1 Windows64
.\Tools\Review.ps1 -Win64 -Compact
.\Tools\Review.ps1 -Display
.\Tools\Review.ps1 -Solo
python Tools/BuildConsoleTls.py
.\Tools\Build.ps1 ConsoleBuild
# Android requires the Android module, SDK Platform 23 and a JDK 8 on PATH.
# Build.ps1 compiles the Keystore plugin before Unity. For editor builds run Tools/BuildAndroidLogin.ps1 first.
# Signing uses Android Studio and Build Tools 36.
.\Tools\Build.ps1 Android
.\Tools\SignAndroid.ps1
python Tools/Package.py
```

For the Xbox step, save the [BearSSL 0.6 archive](https://www.bearssl.org/bearssl-0.6.tar.gz) to `Logs/bearssl-0.6.tar.gz`. The builder verifies the archive hash, uses XEDK from your environment and writes the native plugin pair to Assets/Plugins. Keep the plugin with the matching build. The certificate table comes from the [ISRG public roots](https://letsencrypt.org/certificates/).

The Android signing helper creates a local preview certificate and a protected password under Logs. Keep both private and preserve them for updates. Use your own signing setup for distribution. Run `.\Tools\Review.ps1 -Compact` to exercise the lightweight shader and touch layout in the Windows player.

Prepare creates the input axes and configures the launch scene in a fresh extraction. The scene is `OpenRotMG-Unity-Client/Assets/Tide/Harbour.unity`. Windows review writes screenshots under `Logs` and exits. After a Windows review with the original assets, run `npm install --prefix Logs/PreviewTools --ignore-scripts gifenc@1.0.3 pngjs@7.0.0` and `node Tools/Previews.js` to encode the four README GIFs from the review frames. Use `node Tools/Carousel.js` for the lossless animated PNG. `-Display` exercises fullscreen and window restoration. `-Solo` creates an isolated test folder under Logs, starts and stops the server twice, checks character persistence, walks through the Nexus, enters a Realm, fires, returns home and enters the tutorial. The optional live review is for a separately provisioned private test guest. The teleport test uses an in-memory session with no outbound connection. Local tests use recorded packet fixtures and loopback TCP. The packaged Xbox player never deploys itself.

The Targets command checks which platforms are licensed and installed. The Windows64 command writes to `Builds/Windows64`. Add `-Win64` to Review.ps1 to test it. The Windows archives each include the local server.

### Publishing an update

Update the download links. Rebuild affected players and bump the Android version and code when shipping new Android binaries. Run the package script after signing the APK. Check the local packages against `Packages/SHA256SUMS.txt` and the tagged source. Attach the signed APK, both Windows ZIPs, the Xbox 360 ZIP, the source ZIP and the checksum file to a new draft release. After all six uploads match, publish as the latest release with the prerelease flag cleared. Verify the public `/releases/latest` endpoint, download links, hashes and README previews.

## Verification and limits

An instrumented Xbox 360 Master player running in Xenia Canary loaded the guest roster, opened the official game socket on port 2050, entered the Nexus and received five world ticks. The diagnostic guest launcher is excluded from the release. Reaching the Nexus in Xenia does not establish whether a physical console permits these connections. A Windows test of the fallback also succeeded with forced DNS failure.

Windows testing included guest sign-in, the live Nexus map stream, character fame updates, the local server and packet fixtures. Local tests cover protocol framing, timing, movement, equipment, trade messages, portable maps, local Realm entry, return to Nexus, death and saved-character recovery. The server does not report the client software used by the other players. A live teleport, realm combat, trade settlement, individual class behaviors, physical Xbox networking, controller feel, save-device behavior and performance still require play testing. Shop purchases, renaming, slot purchases and character deletion have not been exercised on live accounts. Registration, guest conversion, verification, password changes and reset requests were tested against an isolated local server with a test inbox. Live email delivery remains unverified. Guild administration, parts of the trade interface and some class-specific features remain incomplete.

### Xbox 360 hardware checklist

1. Check the development title ID and use a separate directory. Launch with a profile signed in on controller one. Record any storage warning or boot error before continuing.
2. Open Play → Tutorial. Verify all directions on both sticks, both triggers at once, and aim at full tilt. Rotate with LB and RB and click the right stick to reset. Movement should stay relative to the screen.
3. Choose Singleplayer and enter the Realm from the Nexus. Press Y on loot, then X to take it. Deposit an item in the Vault and verify that it survives a restart.
4. Select play and Play as guest. If the roster fails, note the message on the disconnected screen. A roster failure occurs before the game socket opens. If the roster loads but joining fails, record the exact message and whether the Nexus ever appeared. Keep credentials and guest identifiers private.
5. In the Nexus check movement, animation, nearby players and the minimap. For a cross-client check, use a second player on the Flash client and verify each sees the other move. Test a realm only with a character you can afford to lose. Check that Back opens Chat. Close Chat and check that X returns to the Nexus.

## Data and distribution

The numerical type tables and packet tests use [OpenRotMG's server](https://github.com/OpenRotMG/Open-RotMG-Server/tree/8a4b73e) at revision `8a4b73e`. `Tests/packets.txt` is derived from `src/packets.json`. To regenerate `Types.bytes`, run `python Tools/ProtocolData.py PATH_TO_SERVER_DATA` with the directory containing `objects.xml` and `grounds.xml`. The upstream project's license is in `Notices/OpenRotMG-Server-LICENSE.txt`.

The source tree contains the server, gameplay data, build scripts, Windows application icon and Unity client. It excludes the raw Flash file, imported art, music, sound clips, SDKs, credentials and saves. The Windows and Xbox 360 downloads contain the compiled client and integrated game media. The Windows package also includes the local OpenRotMG server. Its source and license are under `ServerSource`, with desktop adaptations in `Tools/BuildSolo.py`. Third-party assets and code remain subject to their respective terms. No license has been selected for the new client code.
