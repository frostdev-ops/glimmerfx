# For players and server owners

GlimmerFX is a library of visual effects. Other mods use it to show things: a shield, a beam, a star that flares. On its own it adds nothing to the game, apart from one command for admins.

## Do I need it?

Only when a mod asks for it. That mod then says so: without the library it does not load, and Kiln's log says `missing dependency glimmerfx ^0.1`.

## Install

It must be on the server and on every player's PC.

- Your own PC: double click the `.kiln` file, or drop it on the Kiln launcher. You can also copy it into `kiln/mods/` in the game folder.
- A dedicated server: copy the `.kiln` file into `kiln/mods/` in the server folder.

A player who joins without it is turned away, and the message names the missing mod. The launcher can offer the server's mods to that player. If the server has turned this check off (`modSync` in `network.json`), the player gets in and sees none of these effects.

It needs Kiln 0.2.0-dev.33.28 or newer.

## What it costs

- About 45 MB to download and about 48 MB unpacked. Most of it is pictures, and they take about 125 MB of graphics memory.
- While nothing plays, it does next to nothing.
- While effects play, the cost is in your graphics card and grows with what is on the screen.
- The server sends one short message for each effect to the players near it.
- The game has a fixed number of places for effects. Up to 2,485 are free for all mods together with Kiln 0.2.0-dev.33.29 or newer, and 437 with 33.28. The library takes 135 of them.

## When something is missing

- The library is missing: mods that need it do not load. The rest of the game runs.
- One player has a different version: the server may turn that player away. Update the library on both sides together.

## Settings

There are none. An admin can look at every effect with `/fx`, which opens a panel. See [Your first effect](start.md#look-at-effects-in-the-game). Only that admin sees what `/fx` plays.
