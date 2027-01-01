# padcheck

Interactive hardware check for the gamepad support of the engine's host layer
(`CodeBrix.GameEngine.Host.Input.Gamepad`).

**Nothing in this folder runs as part of the library build, the test run, or the
NuGet packaging.** It is a run-by-hand utility, and it is deliberately NOT
included in `CodeBrix.Platform.GameEngine.slnx` so that the solution contains
only product projects.

## Why this exists

The unit tests cover everything that can be asserted without hardware: the
availability and reason logic, the button-name table ordering, the axis
conversions, and the behaviour with a gamepad that SDL simulates.

What they cannot cover is the part most likely to be wrong in practice:

* whether each **physical** button reports under the **correct name**
* whether pushing a stick **up** actually reports `Up`
* whether the **left** trigger is the one reporting as left
* whether a controller that **sleeps and wakes** is picked back up
* whether its sticks stay **centered** until it is touched for the first time
* whether the **keyboard focus** rule works on a real desktop
* whether the **labels** are the ones printed on the buttons
* whether it **rumbles**, with the right motor, and stops when it should

Those need a person with a controller. This tool is how that is checked.

It drives the real `SdlGamepadManager`, so what it prints is what a game would
actually see. It is not a reimplementation.

## The two drive modes — run both

The engine has two hosting modes, and a controller has to work in both:

| Mode | Flag | What drives the pads |
| --- | --- | --- |
| Direct | *(default)* | `manager.Update()`, called by this tool on a frame cadence |
| Pump | `--pump` | `InputPump.PollNow()`, the Mode-B path a software-rendered game (Doom.Brix, Wolfenstein.Brix) actually runs |

**Run both, every time.** The direct mode is the more forgiving of the two: it
drove every hardware check of the original gamepad implementation, and because
it supplied the refresh itself it could not detect that *nothing* refreshed the
manager on the `InputPump` path. Gamepads were completely dead in Mode B —
frozen state, no events, no hotplug — while every hardware test passed. A check
that only exercises the driver it supplies itself cannot see a missing driver.

## Usage

```
cd tools/padcheck
dotnet run -- 45                  # direct mode; seconds to poll, defaults to 30
dotnet run -- 45 --pump           # InputPump (Mode-B) path
dotnet run -- 120 --window        # with a window, to check the keyboard focus rule
dotnet run -- 120 --window --without-focus   # starts with input allowed without focus
dotnet run -- 60 --rumble         # the face buttons let the controller rumble
dotnet run -- 120 --window --rumble          # and a long rumble ends with the focus
```

There is nothing to install. It compiles against the engine source in this
repository.

It prints the detected controllers and their SDL mapping string up front, then
reports only **changes**: buttons, stick directions, triggers, the keyboard focus,
and hotplug transitions. With `--window` the same is shown live in the window. A summary follows at the end.

## Suggested sequence

With the controller **on**, during the polling window:

1. Press **A, then B, then X, then Y**, slowly and in that order.
2. Push the left stick straight **up**, hold, then straight **down**.
3. Click **both sticks inward**.
4. Press both **shoulders**, all four **D-pad** directions, **Start**, **Back**,
   **Guide**.
5. Squeeze **both triggers** fully.

Then, in a second run started with the controller **off**, power it **on**
partway through to exercise reconnect. Do not touch it for five seconds after it
appears.

### The keyboard focus (`--window`)

By default a gamepad does nothing while no window of the game has the keyboard
focus (`AllowGamepadInputWithoutFocus`). Keep a second window of another program
visible.

1. Hold **LB** and push the **left stick** with one hand, and click into the other
   window with the other: both are released at once. Click back while still
   holding: both come back.
2. In the other window, press **B**: nothing is reported.
3. Click into padcheck, press the **space bar** (input without focus is now
   allowed), click into the other window, press **B**: it is reported, marked
   `WITHOUT FOCUS`.

### Labels and rumble (`--rumble`)

1. Read the `Labels` line and compare it with the controller. Every `BUTTON DOWN`
   line repeats what should be printed on that button.
2. Press the **bottom** face button: a heavy, slow rumble for one second. The
   **right** one: a light, quick one. The **left** one: both.
3. Press the **top** one (five seconds), then the **left shoulder**: it stops at
   once.
4. With `--window`, press the **top** one and click into another window: it stops.
   Pressing buttons there does not start it again.
5. Press the **top** one and close padcheck or let its time run out: it stops.

Run it with `--pump` too: then the request goes through the engine, to the
controller used last.

## What to look for

| Check | Expected |
| --- | --- |
| Face buttons | print in the same order you pressed them |
| Stick up | `dir=Up` with a **positive** Y |
| Stick down | `dir=Down` with a **negative** Y |
| Triggers | both reach `1.00`, rest at `0.00`, and L is L |
| `Buttons NOT seen` | `(none - all 15 confirmed)` |
| Hotplug off then on | a `1 -> 0` line, then a `0 -> 1` line |
| After reconnect | buttons still work; the `GamepadId` has **changed** |
| Before the first touch | `STICKS CENTERED`, and no stick direction |
| `Resting-glitch seen` | `False` |
| Another window has the focus | nothing, unless it is allowed |
| `Labels` | what is printed on the controller |
| `RUMBLE ...` | `Accepted` on a controller whose `Rumble` line says yes |

The face-button order check is the important one. Controller mappings are not
sequential — an Xbox pad over Bluetooth reports A, B, X, Y as buttons `b0`,
`b1`, `b3`, `b4`, skipping `b2` — so an implementation reading raw joystick
indices would put X and Y on the wrong buttons while still looking plausible.
Pressing them in a known order is what catches that.

A stick magnitude above `1.00` is **expected**, not a fault: X and Y are each
clamped to `[-1, 1]` independently, so a corner reaches up to 1.41. The tool
prints a note when it sees this. Clamp or normalize before using `Magnitude` as
a movement-speed scalar, or diagonals will be faster than the cardinals.

## Note on the reconnect case

A reconnected controller gets a **new** `GamepadId`, because the id derives from
SDL's joystick instance id and that is not reused while a device stays
connected. This is by design, but it means anything registered against the old
id — button monitoring on the engine's gamepad event poller in particular — has
to be registered again. Bluetooth controllers power themselves down after a few
minutes of inactivity, so this is normal operation rather than an edge case.
