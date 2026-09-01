![SimpleStretch](docs/banner.png)

SimpleStretch runs your game at a stretched resolution, 4:3 blown up to fill a 16:9 screen, without opening the NVIDIA Control Panel, AMD Adrenalin or CRU. Pick a resolution and press one button, or add your games and let it switch on its own and put the desktop back when you close them. It only changes the desktop framebuffer and leaves the signal to your monitor at its native mode, so the GPU does the stretching and the screen can never be pushed out of range.

## Download

[**SimpleStretch-Setup.exe**](../../releases/latest) — Windows 10/11, 64-bit. No admin needed.

![SimpleStretch](docs/screenshot.png)

## Build

```
dotnet publish src/SimpleStretch -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true
```

## License

MIT
