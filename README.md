# VELOX ThermoBot

<a name="english"></a>

[![English](docs/images/en-en.svg)](#english) [![Русский](docs/images/ru-en.svg)](#russian)

**How much can a robot learn with 2 KB of RAM?**

ThermoBot has two wheels, a battery and five minutes to survive. It starts somewhere in a room where one side is cold and the other is hot. It can sense the temperature and the distance to the next obstacle. It can't see the map below. You can.

[Download Genesis-03 for Windows](https://github.com/kuzminsp/VELOX-ThermoBot/raw/refs/heads/main/builds/VELOX_ThermoBot_0.15.0_Genesis-03.zip) · [Source](hil/src) · [Firmware](hil/firmware) · [Hardware logs](experiments)

![ThermoBot asleep on the upper charging pad. The white trace shows its route from the hot side of the room.](docs/images/thermobot.png)

*World 5290057, running on the PC. ThermoBot started with 16% charge. By second 127 it had travelled 687 mm, reached the upper charging pad and fallen asleep. Its battery was back up to 80%.*

## When is it worth moving?

The green strip marks air between 23 and 25 °C. The robot's body takes time to warm up or cool down. Cross the strip too quickly and the robot can be cold all the way through it. Stay put and a changing climate can bring the strip to you.

Driving costs energy. Remaining too hot or too cold costs health. If either the battery or health reaches zero, the trial ends. We count **one point per second alive and two extra points per second of comfortable body temperature**. A robot that spends all five minutes feeling miserable earns 300 points. One that spends them in comfort earns 900.

That also explains why we run a stationary robot in every test. Sometimes doing nothing works surprisingly well. A controller has to earn the energy it spends on motion.

## The chip inside the experiment

![CH32V003J4M6 in SOP-8, top view showing the pins used by ThermoBot](docs/images/ch32v003.svg)

*CH32V003J4M6, top view. The dot marks pin 1. Pins 3 and 6 are unused in this setup.*

The eight-pin RISC-V chip has 16 KB of flash and 2 KB of RAM. In hardware-in-the-loop mode, the **PC** simulates the room, wheels, battery and body. A CP2102 USB adapter carries sensor readings to the **chip**, which selects a wheel command and updates its neural network. A small LED flashes at the start of each life. The PC also calculates the expected reply and checks every response.

TinyBrain's default network has eight recurrent units. A trace of recent readings helps it tell whether conditions are changing. It chooses among 16 combinations of left and right wheel power. After each decision it uses the outcome to adjust its estimate of how useful that action was. The 144 adjustable weights occupy 288 bytes.

In Genesis-03 the controller also gets a bearing to the nearest charging beacon. Rules in the firmware can override the network to seek power or sleep. Evolution adjusts the thresholds. Sleep reduces the simulated robot's base energy use by 80%. The chip stays awake to receive the next packet.

## How we got here

| Stage | What changed |
|---|---|
| [0.8–0.9 · Emulator](docs/THERMOBOT-RESEARCH.md) | We started with a virtual chip and tried predicting the next sensor reading. Looking ahead helped in four rooms. The [40-room comparison](docs/SURVEY.md) showed no overall comfort advantage. |
| [0.10–0.11 · Survival](docs/SURVIVAL.md) | TinyBrain gained short-term memory. A finite battery, body temperature and health gave each trip a cost. |
| [0.12 · First hardware](https://github.com/kuzminsp/VELOX-ThermoBot/tree/v0.12.1/hil) | A physical CH32V003 took over decisions. The virtual room let us repeat the same trial on the PC and the chip. |
| [0.13 · Inheritance](experiments/0.13.1) | Each generation had 20 robots. Four passed their learned weights to the next generation. After 50 generations we saved the first founder, BB92. |
| [0.14 · Genesis-02](experiments/0.14.0) | Six inherited settings joined the weights. Across 1,000 training lives the chip and PC produced 999 identical final genomes. Three weights differed by one in the remaining life. Both runs produced champion 56EC. |
| [0.15 · Genesis-03](hil) | We added charging pads, sleep and three traits for energy use, risk and waking up. Each candidate now faces a second climate before selection. |

## Did evolution help?

The most interesting result came from giving the previous winner the new survival rules. We kept its weights and six original settings, then set the three new traits to their middle values. That founder, B714, outperformed its descendant C530 on the same 40 test worlds.

| Controller · 0.15 PC simulation | Mean life | Mean time comfortable | Reached 300 s |
|---|---:|---:|---:|
| Stationary | 219.82 s | 34.98 s | 16/40 |
| Founder B714 | **296.62 s** | **124.28 s** | **39/40** |
| Generation 50 finalist C530 | 263.12 s | 117.97 s | 29/40 |

At 16% starting charge, the founder finished 19 of 20 trials and its descendant finished 13. This is one evolutionary run. Both controllers remain available so you can investigate where their choices diverge. [See the results for each world](hil/PC_demo/test.csv).

**Hardware status.** We have physical runs for 0.13.1 and 0.14.0. The 0.15.0 results above come from the PC. Its firmware logic also passed a virtual serial test. A physical run is still pending.

## Replay the screenshot

1. Extract the Windows ZIP and open `VeloxHIL.exe`. The interface is in Russian. Choose `Настроить` (settings), then `ПК • TinyBrain` and 8 neurons. No board is required.
2. Set charge to 16% and world to `5290057`. Turn off `Климат` (changing climate) and leave `Инерция` (inertia) on.
3. Click `Геном` and load `Genesis-02/Founder.v15`. Select `Новый опыт` (new trial), then `Старт`. Repeat with `PC_demo/champion.v15` to compare routes.

For a full PC run, launch `Evolution_PC.cmd`. For hardware, pair the 0.15.0 application with [TinyBrain-8.hex](hil/firmware/TinyBrain-8.hex). Read the [setup guide in Russian](hil/README_RU.txt) before flashing. With the GUI closed and the CP2102 on COM4, run `Founder_COM4.cmd` and `Test_COM4.cmd` separately.

## Roots and tools

ThermoBot began in [VELOX-EMU](https://github.com/kuzminsp/VELOX-EMU), our virtual lab built on [Renvo Emulator](https://github.com/tinyrange/renvo_emu) by tinyrange and contributors. The [original research platform](firmware/thermobot) uses the [pinned engine revision](ENGINE.lock). The [HIL firmware build](hil/src/build.sh) uses [RISC-V GCC](https://github.com/riscv-collab/riscv-gnu-toolchain). We used [Mono](https://github.com/mono/mono) to test the desktop code on Linux.

[Provenance](docs/PROVENANCE.md) · [Licenses](LICENSE) · [Third-party notices](THIRD_PARTY_LICENSES.md) · [Citation](CITATION.cff) · [All builds](builds)

---

<a name="russian"></a>

[![English](docs/images/en-ru.svg)](#english) [![Русский](docs/images/ru-ru.svg)](#russian)

**Чему может научиться робот, если у него всего 2 КБ оперативной памяти?**

У ThermoBot два колеса, аккумулятор и пять минут, которые надо прожить. Он появляется в незнакомой комнате. С одной стороны холодно, с другой жарко. Робот чувствует температуру и знает, далеко ли до препятствия впереди. Карту, которую вы видите на экране, сам он не видит.

[Скачать Genesis-03 для Windows](https://github.com/kuzminsp/VELOX-ThermoBot/raw/refs/heads/main/builds/VELOX_ThermoBot_0.15.0_Genesis-03.zip) · [Исходники](hil/src) · [Прошивки](hil/firmware) · [Опыты на микросхеме](experiments)

![Робот спит на верхней зарядной площадке. Белая линия показывает его путь из жаркой части комнаты.](docs/images/thermobot.png)

*Мир № 5290057, симуляция на ПК. На старте у робота было 16% заряда. К 127-й секунде он проехал 687 мм, добрался до верхней площадки и уснул. Аккумулятор уже зарядился до 80%.*

## Зачем вообще ехать?

Зелёная полоса на карте показывает, где воздух прогрет до 23–25 °C. Тело робота нагревается и остывает постепенно. Можно пересечь всю полосу и так и не успеть согреться. А можно стоять на месте и дождаться, пока при смене климата тепло придёт само.

На движение уходит заряд. От долгого пребывания в жаре или на холоде теряется здоровье. Когда один из этих запасов иссякает, жизнь заканчивается. За каждую прожитую секунду робот получает **один балл, а за каждую секунду с комфортной температурой тела ещё два**. Прожил пять минут, всё время замерзая, и набрал 300 баллов. Провёл их в комфорте и получил 900.

Поэтому в каждом мире мы оставляем одного робота неподвижным. Иногда ему везёт с местом рождения. Сравнение с ним помогает понять, стоило ли тратить энергию на дорогу.

## Что происходит внутри микросхемы

![CH32V003J4M6 в корпусе SOP-8. Вид сверху с обозначением задействованных выводов](docs/images/ch32v003.svg)

*CH32V003J4M6, вид сверху. Точка отмечает первую ножку. Выводы 3 и 6 в нашей установке свободны.*

У этой восьминогой микросхемы с ядром RISC-V есть 16 КБ памяти программ и 2 КБ оперативной памяти. В режиме HIL **компьютер** моделирует комнату, движение колёс, аккумулятор и тело робота. Через USB-переходник CP2102 он передаёт показания датчиков **микроконтроллеру**. Тот выбирает команду для колёс и обучает нейросеть. При каждом рождении на макетной плате вспыхивает светодиод. Компьютер параллельно рассчитывает ожидаемый ответ и сверяет его с ответом чипа.

В основной версии TinyBrain восемь нейронов. В них некоторое время сохраняется след предыдущих показаний. Так робот может отличить ситуацию, когда становится теплее, от той, когда холодает. У него 16 вариантов управления двумя колёсами. После каждого действия он оценивает последствия и меняет веса сети. Все 144 обучаемых веса занимают 288 байт.

В Genesis-03 появился датчик направления на ближайшую зарядную площадку. В прошивку мы заложили правила, которые могут отменить команду сети и отправить робота на зарядку или уложить спать. Эволюция меняет пороги срабатывания этих правил. Во сне базовый расход энергии модели падает на 80%. Сам микроконтроллер продолжает принимать данные.

## Как развивался проект

| Этап | Что мы проверяли |
|---|---|
| [0.8–0.9 · Эмулятор](docs/THERMOBOT-RESEARCH.md) | Начали с виртуальной микросхемы. Пробовали предсказывать следующие показания датчиков. В четырёх комнатах планирование помогло, а [на сорока](docs/SURVEY.md) общего преимущества по комфорту уже не было. |
| [0.10–0.11 · Выживание](docs/SURVIVAL.md) | У TinyBrain появилась кратковременная память. Добавили разряд аккумулятора, температуру тела и здоровье. Теперь у каждой поездки была цена. |
| [0.12 · Первый запуск на чипе](https://github.com/kuzminsp/VELOX-ThermoBot/tree/v0.12.1/hil) | Решения начал принимать настоящий CH32V003. Комнату оставили виртуальной, чтобы повторять один и тот же опыт на чипе и на ПК. |
| [0.13 · Наследование](experiments/0.13.1) | Из 20 роботов каждого поколения четверо передавали потомкам накопленный опыт в виде весов сети. Через 50 поколений получили первого основателя линии с кодом BB92. |
| [0.14 · Genesis-02](experiments/0.14.0) | К весам добавили шесть наследуемых настроек. Из 1 000 жизней в 999 итоговые геномы на чипе и ПК совпали побайтно. В одной жизни три веса разошлись на единицу. Оба прогона дали одного победителя с кодом 56EC. |
| [0.15 · Genesis-03](hil) | Добавили сон, зарядные площадки и три наследуемые настройки, отвечающие за экономию, риск и пробуждение. Перед отбором каждого робота дополнительно проверяем в другом климате. |

## Стали ли потомки лучше?

Самый интересный результат мы получили, когда дали победителю предыдущей версии новые правила выживания. Сохранили его веса и шесть прежних настроек, а три новые выставили на средний уровень. Получился основатель B714. На одних и тех же 40 мирах он обошёл своего потомка C530.

| Кто проходил испытание на ПК | Средняя жизнь | Время в комфорте | Дожили до 300 с |
|---|---:|---:|---:|
| Неподвижный робот | 219,82 с | 34,98 с | 16 из 40 |
| Основатель B714 | **296,62 с** | **124,28 с** | **39 из 40** |
| Финалист 50-го поколения C530 | 263,12 с | 117,97 с | 29 из 40 |

При стартовом заряде 16% основатель дожил до конца в 19 опытах из 20, потомок только в 13. Это результат одной эволюционной линии. Мы сохранили обоих, чтобы можно было [сравнить отдельные миры](hil/PC_demo/test.csv) и посмотреть, где расходятся их маршруты.

**Что проверено на чипе.** Для версий 0.13.1 и 0.14.0 опубликованы журналы аппаратных испытаний. Результаты 0.15.0 в таблице получены на ПК. Код прошивки прошёл проверку через виртуальный последовательный порт. Запуск этой версии на физическом чипе ещё предстоит.

## Как повторить опыт со скриншота

1. Распакуйте архив для Windows и откройте `VeloxHIL.exe`. Нажмите «Настроить», выберите «ПК • TinyBrain» и 8 нейронов. Плата для этого опыта не нужна.
2. Установите заряд 16% и номер мира `5290057`. Снимите галочку «Климат», оставьте включённой «Инерцию».
3. Нажмите «Геном» и выберите `Genesis-02/Founder.v15`. Нажмите «Новый опыт», затем «Старт». Повторите опыт с `PC_demo/champion.v15` и сравните пути двух роботов.

Для полной эволюции на ПК запустите `Evolution_PC.cmd`. Для аппаратного опыта используйте программу 0.15.0 и прошивку [TinyBrain-8.hex](hil/firmware/TinyBrain-8.hex) из одного комплекта. Сначала прочитайте [инструкцию](hil/README_RU.txt). Если CP2102 определился как COM4, закройте окно симулятора и по очереди запустите `Founder_COM4.cmd` и `Test_COM4.cmd`.

## С чего мы начинали и чем пользовались

ThermoBot вырос из [VELOX-EMU](https://github.com/kuzminsp/VELOX-EMU), нашей виртуальной лаборатории на базе [Renvo Emulator](https://github.com/tinyrange/renvo_emu) от tinyrange и участников проекта. Для [ранних экспериментов](firmware/thermobot) сохранена [точная версия движка](ENGINE.lock). [Прошивки HIL](hil/src/build.sh) собирали с помощью [RISC-V GCC](https://github.com/riscv-collab/riscv-gnu-toolchain). Для проверки настольной программы в Linux использовали [Mono](https://github.com/mono/mono).

[Происхождение кода](docs/PROVENANCE.md) · [Лицензии](LICENSE) · [Сторонние разработки](THIRD_PARTY_LICENSES.md) · [Цитирование](CITATION.cff) · [Все сборки](builds)
