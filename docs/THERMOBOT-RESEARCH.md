# VELOX ThermoBot — research record / Карточка исследования

[English](../README.md) | [Русский](../README.ru.md)

Project identifier: VELOX-THERMOBOT. Maintainer: kuzminsp / VELOX Lab. Public code: https://github.com/kuzminsp/VELOX-ThermoBot . Upstream: https://github.com/tinyrange/renvo_emu . No DOI or external registration assigned. Cite exact commit and run ID.

## Experimental contract
Agent receives temperature and forward range (10-bit ADC), acts through two GPIO PWM outputs. No geometry, coordinates or phase flags enter guest decisions. Host integrates a virtual world at abstract instruction ticks. Reward is programmed; action values are learned. Controls share starting worlds and timing budget. Report comfort fraction, mean thermal deficit, contact duration, prediction error versus zero-change, decision count and memory bounds. Preserve negative results; do not tune on test cases and then claim independent validation.

## Version ledger
| Version | Contribution | Evidence |
|---|---|---|
| 0.8.5 | Continuous adaptation | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50213218268) |
| 0.8.6 | Surprise and selective attenuation | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50218388414) |
| 0.8.7 | Timer-paced GPIO PWM | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50222336594) |
| 0.8.8 | Truncated eligibility history | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50229757458) |
| 0.8.9 | Sensorimotor forecasts | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50234824472) |
| 0.9.0 | Independent reliability | [run](https://github.com/kuzminsp/VELOX-EMU/actions/runs/50240833203) |
| 0.9.1-dev | Bounded two-step lookahead | [verified standalone run](https://github.com/kuzminsp/VELOX-ThermoBot/actions/runs/50252782991) |
| 0.9.2-dev | Fixed 40-world paired survey | Pending CI |

## Independent repository
Migrated from VELOX-EMU commit b63517206cf0bbc38304fe2e22d4a499ee6ae0c9. Source engine pinned in ENGINE.lock. Original history remains upstream. Initial integrated 0.9.1 build failed with undefined memcpy/memset; standalone firmware supplies freestanding implementations. Standalone CI passed after fixing the Windows source paths. No external DOI yet.

## Expanded survey
See [survey v1 protocol](SURVEY.md). Firmware unchanged; evaluation expanded to 40 matched worlds.
