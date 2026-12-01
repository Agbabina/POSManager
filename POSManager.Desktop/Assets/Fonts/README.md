# Desktop fonts

Place the official Space Grotesk TrueType files (`.ttf`) in this directory. The Desktop project embeds every `.ttf` and `.otf` file in this folder as a WPF resource.

Recommended files:
- `SpaceGrotesk-Light.ttf`
- `SpaceGrotesk-Regular.ttf`
- `SpaceGrotesk-Medium.ttf`
- `SpaceGrotesk-SemiBold.ttf`
- `SpaceGrotesk-Bold.ttf`
- `SpaceGrotesk-VariableFont_wght.ttf` (optional variable face)

Keep the original internal family name, `Space Grotesk`, intact. WPF will select the matching face for normal and bold font weights. The Settings font selector loads the bundled family when present and falls back to Segoe UI when it is not.

Do not leave the font files in the project root; they must be under `Assets/Fonts`.