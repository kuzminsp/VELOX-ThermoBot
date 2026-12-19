# VELOX ThermoBot

## HIL 0.15.0 · CH32V003

[Windows ZIP](builds/VELOX_ThermoBot_0.15.0_Genesis-03.zip) · [Guide in Russian](hil/README_RU.txt) · [Source](hil/src) · [Firmware](hil/firmware)

See [hardware logs](experiments) for 0.13.1 and 0.14.0. Version 0.15.0 has only been tested in simulation and over a virtual serial link. Founder B714 reached the time limit in 39/40 worlds, finalist C530 in 29/40.

### Earlier platform

**English** | [Русский](README.ru.md)

[![Build and experiments](https://github.com/kuzminsp/VELOX-ThermoBot/actions/workflows/research.yml/badge.svg)](https://github.com/kuzminsp/VELOX-ThermoBot/actions/workflows/research.yml)

**Can a tiny robot learn to live in an unfamiliar world on its own?**

ThermoBot is a VELOX Lab experiment exploring how simple forms of intelligent behaviour can emerge through learning. We chose an inexpensive CH32V003 microcontroller with 16 KiB of program memory and just 2 KiB of RAM. Rather than telling a robot exactly how to move, we want to see what it can learn for itself with such limited resources.

## 0.11.0 — thermal survival

Energy drain includes a fixed electronics load and measured motor duty. Body temperature starts at ambient and follows it with a 6 s time constant. Health starts at 100%, recovers by 1 percentage point/s within 1 °C of 24, and drops by 0.1, 0.5, 2 or 5 points/s at deviations up to 4, 8, 14 or above 14 °C respectively. Either depleted resource ends the trial. Body comfort and ambient comfort are separate. These are synthetic parameters.

The packed virtual sensor at 0x200003fc has health in the upper 16 bits and energy in the lower 16. Health replaces energy change as input; changes in both resources affect reward. No movement policy is hardcoded for neural agents. Pair firmware and host from this revision. Every group of four worlds has two static then two moving fields, alternating low/full charge. A 120 s thermal cycle shifts the field by ±4 °C and modulates the spatial wave with a 60 s period. Compare controllers within each world. Hardware timing and sensor interfaces require a separate port.

## New: a finite lifetime and a tiny brain

Version 0.10.0 introduces a battery that drains through movement and unfavourable temperatures, and an eight-unit recurrent network that learns on the guest MCU. We measure lifetime and time lived in comfort, alongside controls. [Survival experiment and technical details](docs/SURVIVAL.md). The first eight-world pilot passed CI; recurrent agent lived 81.00 s on average vs 61.95 s for feedforward. [Expanded capacity survey](docs/BRAIN-SURVEY.md) completed but exposed compute-window overruns. [Version 0.10.2 timing correction](docs/TIMING.md) reruns the comparison with motor-output auditing.

## ThermoBot's world

Imagine a small robot in an unfamiliar room. Some areas are warmer than others, and obstacles stand in its way. The robot has two motors and two sensory channels: temperature and distance to an obstacle ahead.

It has no map, coordinates, compass or predefined route. It starts with an empty table of learned experience and does not know which motor signals will help it find a comfortable place.

We give it a simple objective: stay between 23 and 25 °C and reduce discomfort from nearby obstacles. It must work out the rest by trying actions and observing their consequences.

## How the robot learns

At first, ThermoBot explores its surroundings by varying its motor signals. Over time, it learns which actions tend to help in particular situations and which do not.

As the project evolves, we introduce new abilities: retaining experience between runs, adapting to changing conditions, predicting sensor readings and assessing the reliability of those predictions. Separate experimental firmware variants explore short-term memory and how rewards can be attributed to recent actions. Version 0.9.1 introduces experimental two-step lookahead.

The learning algorithm is based on Q-learning, a classical reinforcement learning method. There is no large language model, pretrained neural network or remote AI service. The algorithms execute on the emulated microcontroller itself.

## Why we are doing this

We want to discover how far autonomous learning can go without a powerful processor or large amounts of memory. ThermoBot provides a controlled environment in which we can change conditions, observe behaviour and compare different learning approaches fairly.

In the longer term, this research may inform the development of small autonomous robots and adaptive embedded systems.

## What we have found so far

In version 0.9.0, we compared three algorithms across four virtual environments. The robot that assessed forecast reliability spent an average of 17.98% of its time in the comfortable temperature range, compared with 12.32% without predictive guidance and 11.25% with fixed-weight guidance. However, its mean thermal discomfort and time in contact with obstacles increased.

We retain both positive and negative results: a more complex algorithm is not necessarily a better one. These small experiments help us identify what works and what still needs improvement.

[Verified version 0.9.0 experiment results](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50240833203). [Version 0.9.1](https://github.com/kuzminsp/VELOX-ThermoBot/actions/runs/50252782991) passed standalone CI. Planning improved average comfort (16.98% to 20.68%) and reduced contact in four matched worlds. Version 0.9.2 extends evaluation to [40 predefined paired worlds](docs/SURVEY.md); results: no overall comfort advantage and increased contact. Version 0.9.3 tests [reliability-gated planning in 40 new worlds](docs/GATE-SURVEY.md).

## How the experiment works

A Windows application simulates the robot's body, motion, temperature field and obstacles. It feeds sensor readings to an emulated CH32V003, which generates its own motor control signals. The host computer does not choose actions for the robot.

The current implementation uses 18 observable states and 16 motor-signal combinations. The planning variant allocates 1024 of the available 2048 bytes to static memory, leaving the rest for the stack. Experience is currently retained through host-managed checkpoint files. Physical microcontroller operation has not yet been verified, and simulated timing is not silicon-cycle-accurate.

## Try it and explore the code

- [Windows builds and experiment reports](https://github.com/kuzminsp/VELOX-ThermoBot/actions/workflows/research.yml)
- [Firmware source](firmware/thermobot/)
- [Technical documentation and development history](firmware/thermobot/README.md)
- [Research record](docs/THERMOBOT-RESEARCH.md)

To compile the firmware yourself, use a RISC-V bare-metal GCC toolchain:

```bash
bash firmware/thermobot/build.sh out
# Build only the two-step planning variants:
bash firmware/thermobot/build.sh out paced-plan-control paced-plan
```

## Where the project came from

ThermoBot grew out of the [VELOX-EMU](https://github.com/kuzminsp/VELOX-EMU) virtual laboratory, which is based on the open-source [Renvo Emulator (remu)](https://github.com/tinyrange/renvo_emu) by tinyrange and contributors. We preserve original attribution, history and licenses. VELOX-EMU remains a separate dependency, pinned to an exact commit in [ENGINE.lock](ENGINE.lock).

The project is open for study and reproduction. See [code provenance](docs/PROVENANCE.md), [citation metadata](CITATION.cff), [licenses](LICENSE) and [third-party notices](THIRD_PARTY_LICENSES.md).

*Keywords: embedded AI, reinforcement learning, Q-learning, TinyML, adaptive robotics, autonomous agents, sensorimotor learning, CH32V003, RISC-V.*
