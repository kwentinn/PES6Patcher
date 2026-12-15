# Controller vibration prototype (#129)

External prototype: reads PES6 memory only (no debugger) and rumbles an XInput pad (Xbox pad, or a PS4 pad through DS4Windows) when the ball hits a post or the crossbar. Method, thresholds and measurements: vault note `Sujets/Vibration de la manette`.

- `xinput_probe.py [rumble]`: list the 4 XInput slots; with `rumble`, shake the first pad found.
- `woodwork.py [seconds] [events.csv]`: detector + 250 ms rumble on each woodwork hit.
- `shoot.py out.csv x h z dir speed vz [seconds]`: sandbox, throws the ball (waits until it is free and in play) and logs it each frame.
- `pes6mem.py`: ReadProcessMemory / WriteProcessMemory helper.

Test (CPU match running, speed x2):

```
python woodwork.py 600 events.csv          # in the background
python shoot.py s.csv 12240 -150 937 0 20000 -600 1.0        # post, +x goal
python shoot.py s.csv 12240 -640 0 0 20000 -900 0.6          # crossbar
python shoot.py s.csv -12240 -150 937 32768 20000 -600 1.0   # post, -x goal
```
