# CookiesPresents 1.6.1

Sixteen classic wraps, plus a 1% chance of a metallic golden gift with a polished gold ribbon, matching bow and animated glints. Works with Lethal Company v81 (Steam build 22825947).

## Playing with friends

Join any lobby. Only players with CookiesPresents see the wraps. Use the same version, wraps and preset to match your friends. The glints follow the server clock and each player controls their intensity.

When the host runs CookiesPresents, each gift keeps its own random seed in the ship save. It follows the item through moves, stacking and changes in save order. The host shares the seeds and original roll values when a player joins. Guests send nothing. Players without the mod can join normally. The wrap, Noir effect, gold status and optional host rewards all use the same seed. Changing presets still works. Switching back restores the previous rolls.

## Hotbar and vanilla hosts

Open **LethalConfig → CookiesPresents → Wrapping**. Both options apply immediately.

- **Variant hotbar icons** starts on. Each local slot uses a preview of the actual wrap, including the metallic foil and gold bow. Changing presets updates pocketed items too. Turn this off to restore the game icons. Other players can choose independently. The bundled icons come from a pre-rendered sheet. A replacement texture gets its own cached preview on first pickup, even if the filename is unchanged.
- **Stable on vanilla hosts** starts off for variety. Enable it on each participating client to match gifts by face value on a host without CookiesPresents. Moving, stacking and reloading will keep the design while those inputs and your settings stay the same. Two gifts with equal prices will look alike, including any cosmetic gold result. The game provides no permanent item ID to separate identical copies.

When an unmodded host sends values for objects at exactly the same distance, the game can apply them to different items on each client. For appearance only, stable mode sorts the tied values and assigns them by item type, then network ID. This keeps one type from taking another type’s set of designs when the pile reloads in a different order. Friends agree on the resulting looks, but the original individual design of a mixed stack can change. Scanner values and sale prices remain under game control.

Stable mode uses the host’s Steam ID when the game supplies it. LAN uses a shared fallback. No host identifiers are saved by this mod. With the option off, items in orbit use their position as a fallback and can change appearance after a move and reload. Neither option changes saves on vanilla hosts. When the host runs the mod, individual saved rolls take priority.

## Choose a design

Under **LethalConfig → CookiesPresents → Wrapping → Gift preset**, **All wraps** keeps the original selection. Choose **Midnight**, **Festive** or **Bright** for a smaller mix. Each **Only** choice pins a single design to ordinary gifts. The choice takes effect on existing gifts when you apply it. Pick the same preset as your friends for matching ordinary gifts.

Every preset keeps the same golden gifts, including their bow, ribbon, 1% chance and optional host rewards.

## Noir vision

Hold a **Noir Box** to see the world in black and white. Drop it, open it or switch inventory slots to restore color. Equipping it again brings the effect back. Only the holder sees the effect. Crimson Noir and golden gifts stay in color.

**Wrapping → Noir vision** is on by default and can be switched off while playing. To test it, set **Gift preset** to **Only Noir Box**, apply the setting and pick up an ordinary gift. Switch back to **All wraps** for the full selection.

## Golden gifts

With the host bonus enabled, you can either open a golden box or sell it unopened.

- **Open it** to get a gold bar or a cash register. By default, the item is worth at least $150 and at least as much as selling the unopened golden gift. The mod also preserves a higher original loot value. The new item is normal scrap and gets no extra multiplier at the desk.
- **Sell it unopened** for 5× the box's face value by default. A $23 golden box counts as $115. The scanner on the box shows the original $23.

Both values are before the Company's current buying rate. The host uses the game's normal item spawn and price sync. Guests receive the same reward even if they have no mods. The host decides the reward when the box opens, including for boxes saved before this update. Ordinary gifts keep their original contents.

On a vanilla host, golden wraps are cosmetic. This mod adds no network prefabs.

## Settings

Open **LethalConfig → CookiesPresents** in the main menu or pause menu.

- Under **Host sales**, **Golden gift bonus** controls both rewards. Turn it off for purely cosmetic play. Turn off just **Rich contents** to keep the unopened bonus with vanilla loot.
- **Sale multiplier** (1–20) controls the unopened price. **Minimum loot value** ($1–$1,000) also sets a floor for opened rewards. The higher floor wins. Changes affect the next opening or sale.
- Under **Wrapping**, toggle names or adjust glitter. Setting glitter to zero stops the animation and keeps the metallic finish.
- **Show unopened price** adds the pre-rate price to the golden scanner name for the host. It starts off and requires both gift names and the host bonus. Guests still see face value because the host’s settings stay local.

Without LethalConfig, use `BepInEx/config/ChocolateCookies.CookiesPresents.cfg`. Custom bundle and JSON paths use the original General settings and require a restart. The plugin uses the game's shader with textures from the bundle.

## Install

Replace any older CookiesPresents installation. Use the mod manager, or install BepInEx 5 and merge the ZIP's BepInEx folder into the game folder. Keep the DLL, giftbundle and giftboxes.json together. LethalConfig is optional for manual installs.

Original designs by ChocolateCookies and contributors, including Snayp1 (Lucky Box).
