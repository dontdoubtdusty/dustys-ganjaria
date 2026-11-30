# Lessons

- 2026-11-29: the kit Cutter failed every run with `Gio::DBus::Error` from Inkscape (it runs up to six at once); a single Inkscape run worked. Rule: Inkscape runs from tools get `DBUS_SESSION_BUS_ADDRESS=disabled:` (done in `tools/Cutter/Kit.cs` `Run`).
