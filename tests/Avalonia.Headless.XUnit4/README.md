# Avalonia.Headless.XUnit for xunit.v3 4.x

This project contains a copy of the `Avalonia.Headless.XUnit` sources from
[AvaloniaUI/Avalonia.Headless.Integrations](https://github.com/AvaloniaUI/Avalonia.Headless.Integrations/tree/1e773a49d57e439439e7e51613c639ebc7cfad4f/src/Avalonia.Headless.XUnit)
at commit `1e773a49d57e439439e7e51613c639ebc7cfad4f`. The sources use the MIT license
(see `LICENSE`). The project compiles them with `XUNIT_V4` defined, the same way as the
upstream `Avalonia.Headless.XUnit.V4` project.

The stable `Avalonia.Headless.XUnit` package (12.2.x) supports xunit.v3 3.x only. On
xunit.v3 4.x, `[AvaloniaFact]` discovery fails with a `MissingMethodException`
(AvaloniaUI/Avalonia.Headless.Integrations#3).

Do not edit the `.cs` files. When a stable `Avalonia.Headless.XUnit` release supports
xunit.v3 4.x, delete this project and reference the package from `tests/UnitTests` again.
