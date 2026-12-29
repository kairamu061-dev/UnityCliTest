# Fonts

`BIZ-UDGothicR.ttc` and `BIZ-UDGothicB.ttc` are BIZ UDGothic / BIZ UDPGothic by Morisawa, licensed under the
SIL Open Font License 1.1 (https://openfontlicense.org). They were copied from the Windows font folder so UI Toolkit
has a Japanese default font (with a real bold face) instead of falling back to OS fonts at runtime.

- `BIZ UDPGothic SDF.asset`: the default font in `Assets/UI/PanelTextSettings.asset`.
- `BIZ UDPGothic Bold SDF.asset`: assigned to weight 700 of the regular asset, so `-unity-font-style: bold` uses it.

Noto Sans JP (variable font) was tried first, but Unity loads a variable font's default instance, which is Thin,
and has no API to pick another weight.
