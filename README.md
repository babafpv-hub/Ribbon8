# Ribbon8

Windows app for the lights of the Fifine AmpliGame SC8 mixer. It controls only the lights, never the sound.

![An SC8 with a moving rainbow on its bar. Pressing the Mic knob spreads red over every light; pressing it again brings the colours back.](docs/mute.gif)

![The Ribbon8 window: a drawing of the mixer, the settings of the selected lights, and a ribbon for every light](docs/screenshot.png)

Unofficial: not made or supported by Fifine. Tested on one SC8 with Windows 11.

## Start it

1. Install the [.NET 10 Desktop Runtime (x64)](https://dotnet.microsoft.com/download/dotnet/10.0) and the
   [Windows App Runtime 2.7 (x64)](https://learn.microsoft.com/windows/apps/windows-app-sdk/downloads).
2. Download the zip from [Releases](https://github.com/babafpv-hub/Ribbon8/releases/latest) and unpack it.
3. Close Fifine's Genie program and start `Ribbon8.exe`.

To build it yourself you need the .NET 10 SDK: `dotnet build App -c Release -o dist/`

## Before you install

- **Two Microsoft downloads are needed first** (step 1 above). Without them the app does not start.
- **Windows may warn about an unknown publisher**, because the app is not signed. If you would rather not trust the zip, build the app from the code here.
- **It has been tested on one SC8 only**, with Windows 11. Another firmware version may behave differently.
- **Mic Monitor lights white while it is on**, whatever colour you choose. The mixer seems to do that itself; the other buttons have not been checked.
- **Not tested yet:** sleep and wake, unplugging the mixer while the app runs, and screen readers.

Something not working? [Open an issue](https://github.com/babafpv-hub/Ribbon8/issues) and say which Windows version you have, what you did and what the lights did.

## What it does

- **Ribbons:** each light is a ribbon showing its next 12 seconds. Colour is colour, thickness is brightness.
  Click to select, Ctrl+click to add, drag up or down to dim.
- **Drawing of the mixer:** shows the lights as they are now. Click a light to select it.
- **Buttons with a function** (Mic Monitor, Voice Changer, 48V, 7.1, EQ) have one look for on and one for off.
- **Looks:** Save look keeps all 12 lights under a name. Right-click a saved look to rename, replace or delete it.
- **Ctrl+Z** undoes.
- **Closing the window** leaves the app next to the clock, because the lights need it running. Quit is in that icon's menu,
  together with your looks, "Pads flash white when pressed" and "Start with Windows".

When you mute the mic, a red circle grows from the Mic knob over all lights; when you unmute, it shrinks back. **Mute** chooses which lights turn red (at least one) and dims that red, separately for the bar and for the pads and buttons (5% at least). Cycle and Flow run through the whole rainbow, or through up to 8 colours of your own (+ next to Colours). On the bar, every moving effect travels from light to light. **Out of sync** lets each light keep its own time. **Reset** gives the selected lights their original colours back. When the app isn't running, the SC8 goes back to its own lights.

Do not run it together with the light page of Fifine's Genie program: they would fight over the lights.

Settings and looks are in `%LOCALAPPDATA%\SC8Lights\looks.json`.

## For developers

| Folder | What it is |
|---|---|
| `Core` | Effects, looks, saving, talking to the SC8. No window code. |
| `Core.Tests` | `dotnet test Core.Tests` |
| `App` | The window and the icon. `dotnet build App -c Release -o dist/` makes the finished app. Do not use `dotnet publish`: it leaves out the window layouts. |
| `HardwareTest` | Small checks on a real SC8. Quit the app first. |

Switches: `--tray` starts without a window; `--data=FOLDER` uses another settings folder;
`--no-device` uses a pretend mixer (`=off`, `=muted`, `=pad`, `=unplugged` and `=genie` show those states; `=mute` mutes and unmutes every 3 seconds).

## Licence

[MIT](LICENSE)
