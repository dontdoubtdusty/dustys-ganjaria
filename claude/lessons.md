# Lessons

- 2026-11-29: the kit Cutter failed every run with `Gio::DBus::Error` from Inkscape (it runs up to six at once); a single Inkscape run worked. Rule: Inkscape runs from tools get `DBUS_SESSION_BUS_ADDRESS=disabled:` (done in `tools/Cutter/Kit.cs` `Run`).
- 2026-12-24: a kit cut failed after minutes of Inkscape work because one body part used 4 recoloured colours (3 fit). Rule: `make_people.py` checks that before writing (`check_slots`); put format limits in the generator, not only in the cutter.
- 2026-12-24: the first `--broken` self-test of the fit check called everything "noticed" because the pieces already had faults. Rule: a self-test counts only faults beyond what the unbroken run finds.
