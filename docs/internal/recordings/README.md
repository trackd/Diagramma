# Recordings for the website

Scripts for the terminal recordings of the module `Diagramma` on trackd/web, made with [Rewind](https://github.com/trackd/Rewind). Nothing is recorded or
published from here.

`Diagramma/` has the form of a folder in that site's `input/`, as its `docs/add-module.md` asks for: the registration `module.json`, and in `examples/` a
playbook for each command of the module. Two more belong to `Show-Diagram`:

| Playbook | Shows |
|---|---|
| `Show-Diagram.json` | a text drawing |
| `Show-Diagram.picture.json` | a picture in the terminal, as sixel, in two themes |
| `Show-Diagram.compare.json` | `diagramma compare`, of the .NET tool |

`fixtures.setup.ps1` gives each recording a folder of its own with the files of `fixtures/`. The names `Setup.ps1`, `Initialize.ps1`, `Session.ps1` and
`Signals.ps1` are Rewind's own, so a script here can't have them.

## Record them

After the module is in the PowerShell Gallery, and with the owner's word:

1. Copy `Diagramma/` to `input/Diagramma/` in trackd/web.
2. Install the tool, which `Show-Diagram.compare` runs: `dotnet tool install -g Diagramma.Cli`. The site's workflow needs this step too.
3. In trackd/web: `./tools/Record-Module.ps1 -Module Diagramma -Version 0.1.0`.

## Tried

On 2026-12-30, on Windows, each playbook was captured once into a temporary folder, with Rewind and Rewind.Docs 0.1.0, the module built here and the site's
presentation. All eleven ended without an error, and what they print and draw was looked at. For such a try outside the site, a copy of the playbook also
needs `"version": 1`, `"module": "Diagramma"` and `"commands"`, which the site takes from the registration and the file's name. The site's own scripts and the
playback in a browser were not tried.
