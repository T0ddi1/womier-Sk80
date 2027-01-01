# SK80 Studio

A Windows app for configuring the Womier SK80 keyboard, including its little screen. It replaces Womier's original software.

**[Download SK80Studio.exe](https://github.com/T0ddi1/womier-Sk80/releases/latest/download/SK80Studio.exe)**

![Screen editor with a GIF being cropped](docs/telinha-gif.png)

## Features

- **Screen:** open a GIF, PNG, JPG or BMP and crop it to fill the 160×96 display. Zoom in any fit mode, trim the start and end of a GIF, change its speed, turn several images into a slideshow, or write your own text.
- **Lighting:** 19 effects simulated on the on-screen keyboard, plus per-key colors.
- **Keys:** remap any key except Fn, both for normal use and with Fn held.
- **Macros:** record key presses and clicks with their timing, then edit each step.
- **Settings:** light sleep timer, game mode, Fn toggle, key response time, and the screen's clock.

The interface is available in English, Español, Português, Français, Deutsch, Italiano, Русский, 简体中文, 日本語, and 한국어. It follows your Windows language, and you can switch at any time in Settings. The translations have not been reviewed by native speakers yet, so corrections are welcome: each language is one file in [`src/App/Lang`](src/App/Lang).

![Lighting effects](docs/luz-efeito.png)

![Key remapping](docs/teclas.png)

## Getting started

1. Download [SK80Studio.exe](https://github.com/T0ddi1/womier-Sk80/releases/latest/download/SK80Studio.exe). There is nothing to install.
2. If Windows asks for it, install the [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0).
3. Close Womier's software, connect the keyboard with its cable, and open SK80 Studio.

It runs on 64-bit Windows 10 and 11. The file is not digitally signed, so Windows may show a warning the first time you open it.

## Known limits

- The effects shown in the app are an approximate simulation. The exact patterns live inside the keyboard.
- The USB protocol was worked out from the original software. [PROTOCOLO.md](PROTOCOLO.md) (in Portuguese) documents the commands and what has been confirmed on a real keyboard.
- The app does not update the keyboard's firmware.

## Building from source

With the .NET 10 SDK:

```powershell
dotnet publish src/App -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -p:DebugType=none -o SK80Studio-app
```

| Folder | Contents |
|---|---|
| `src/Core` | USB protocol and communication with the keyboard |
| `src/App` | WPF interface, with no third-party libraries |
| `src/Tests` | Protocol tests: `dotnet run --project src/Tests` |
| `src/Shots` | Checks the interface and takes screenshots |

## License

[MIT](LICENSE). This is an independent project, not affiliated with Womier.
