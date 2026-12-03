# Music Desktop Widget

A small, good-looking music player widget for Windows. It shows what is playing (cover, title, artist), has playback buttons and a volume control, and can sit on your desktop or float above your windows.

It reads the current track from Windows, so it works with anything that appears in the Windows media controls: browsers, Spotify, Yandex Music, and so on.

[PASTE THE PREVIEW SCREENSHOT HERE]

[PASTE THE VINYL SCREENSHOT HERE]

[PASTE THE CD SCREENSHOT HERE]

[PASTE THE STRIP SCREENSHOT HERE]

## Features

- **Two modes.** On the desktop, or floating above all windows (the pin button).
- **Three cover styles.** Preview, vinyl record or CD with sides A/B. Switch between them with the bar that appears at the top of the cover when you hover it.
- **Equalizer** and springy "jelly" buttons. The equalizer follows the sound that plays on your PC; nothing is recorded or sent anywhere.
- **Colors from the cover.** The background and buttons follow the cover automatically, or choose a ready theme: Dark, Ocean, Sunset, Forest, Rose, Monochrome. Colors can also be set by hand in the advanced settings.
- **Slim strip.** In floating mode the widget folds into a thin strip with the cover and the title.
- **Screen-edge tab.** Optionally the widget can dock to the left or right edge of the screen as a tiny tab.
- **Click-through.** Empty parts of the widget let clicks pass to the windows below, or you can make the whole widget click-through.
- **Fully adjustable.** Resize the widget, change size and place of every button, and keep up to 5 saved button layouts.
- **English and Russian.**

## Install

1. Download the latest `music-widget.exe` from the [Releases](../../releases) page.
2. Run it. The widget appears on your desktop.
3. Use the gear button for the settings.

**Requirements:** 64-bit Windows 10 (version 1809 or newer) or Windows 11. You do not need to install .NET: the program already contains everything it needs.

## How to use it

| What | How |
|---|---|
| Float above windows | Press the pin button. Press it again to put the widget back on the desktop. |
| Move the widget | Hold the left mouse button on it and drag (the cursor becomes a closed fist). On the desktop use the small move handle at the top right corner of the card. |
| Cover style | Hover the cover, then use the three buttons that appear above it. |
| Volume | The slider on the left side (it appears on hover), or the mouse wheel over it. |
| Fold into a strip | Double-click the preview, or just move the cursor away (depending on the "Fold into a strip" setting). |
| Strip: previous / pause / next | One click on the strip shows a small plate with the three buttons. It hides again after 3 seconds. |
| Strip: open the full widget | Two quick clicks on the strip. |
| Strip: menu | Right-click the strip (or the tab): Settings and "Click through everything". |
| Dock to the edge | Turn on "Snap to screen corners" in the settings, then drop the widget at the left or right edge of the screen. Click the tab (or pull it away from the edge) to open the full widget. |
| Click through everything | Tray icon or the right-click menu of the strip. How to turn it off again: see below. |
| Resize | Settings, then "Resize the widget". Drag the white frame, press "Done" when finished. |

### Click through everything: how to turn it off

This mode lets every click pass through the widget to the windows below. It is meant for a strip (or a tab) that you do not want to touch. To get the clicks back:

- **Strip or tab:** right-click its **cover** (the small picture on the left of the strip). A small menu opens; choose **Click through everything** (it has a check mark while the mode is on). The cover is the only part of the widget that still reacts to the mouse in this mode.
- **Any mode:** right-click the widget's icon in the system tray (it can be hidden behind the `^` arrow) and choose **Click through everything**.

[PASTE THE SCREENSHOT OF THE STRIP AT THE TOP OF THE SCREEN HERE]

[PASTE THE SCREENSHOT OF THE TAB AT THE EDGE OF THE SCREEN HERE]

## Browser extension (better covers, optional)

Windows often gives only a tiny or cropped picture of the cover. The included Chrome extension sends the real cover to the widget, in a size that fits. It works in the browser with:

YouTube Music, YouTube, Spotify, Yandex Music, Apple Music, Deezer, VK and SoundCloud.

It can also stop YouTube from asking "Continue?" during long listening (this is experimental and can be switched off in the advanced settings).

The widget works without the extension, exactly as before. The desktop apps of Spotify and Yandex Music do not need it.

**Install:**

1. The widget creates an `extension` folder next to the program on the first start. There is also a button for this in the settings (**Browser extension: open the folder**).
2. In Chrome open `chrome://extensions` and turn on **Developer mode**.
3. Click **Load unpacked** and choose that folder.
4. Reload the tabs with your music.

The extension talks only to the widget on your own computer (`127.0.0.1`). It does not send anything to the internet, except that it downloads the cover from the music service, as the browser does anyway.

## Settings

- **General:** language, start with Windows, reset.
- **Look and cover:** theme, cover picture mode, background picture, equalizer.
- **Behavior:** how the widget folds into a strip, the CD side, snapping to the screen edges.
- **Buttons and layouts:** resize the widget, edit sizes and places of the buttons, 5 slots for saved layouts.
- **Browser extension:** opens the extension folder.
- **Advanced settings:** a separate window with sizes, corner radius, opacity, colors, jelly buttons and more.

## Build from source

You need the .NET 10 SDK and Windows. The project file already sets everything up (64-bit, single file, with .NET included).

```
dotnet publish -c Release -o out
```

The result is `out\music-widget.exe`.

## Known limitations

- Without the extension, covers come from Windows and can be small or cropped.
- The extension is distributed as a folder (not through the Chrome Web Store) and needs Developer mode.
- This is an early release, so some bugs are possible.

---

<details>
<summary><b>Русская версия</b></summary>

# Music Desktop Widget

Небольшой красивый виджет плеера для Windows. Показывает обложку, название и исполнителя, есть кнопки управления и громкость. Живёт на рабочем столе или поверх всех окон. Работает с любым плеером, который виден в системных медиа-кнопках Windows: браузеры, Spotify, Яндекс Музыка и другие.

## Возможности

- **Два режима:** на рабочем столе и поверх всех окон (кнопка «закрепить»).
- **Три стиля обложки:** превью, виниловая пластинка и CD со сторонами A/B. Переключаются кнопками, которые появляются над обложкой при наведении.
- **Эквалайзер** и упругие «желейные» кнопки. Эквалайзер следит за звуком, который играет на ПК; ничего не записывается и никуда не отправляется.
- **Цвета из обложки:** фон и кнопки подстраиваются автоматически, либо готовые темы (Тёмная, Океан, Закат, Лес, Роза, Монохром). Цвета можно задать вручную в расширенных настройках.
- **Узкая полоска:** в режиме «поверх окон» виджет сворачивается в тонкую полоску с обложкой и названием.
- **Квадратик у края экрана:** по желанию виджет прилипает к левому или правому краю экрана.
- **Клики сквозь виджет:** пустые места пропускают клики, либо весь виджет можно сделать сквозным.
- **Всё настраивается:** размер виджета, размер и место каждой кнопки, 5 ячеек для шаблонов расстановки.
- **Русский и английский языки.**

## Установка

1. Скачайте последний `music-widget.exe` со страницы [Releases](../../releases).
2. Запустите. Виджет появится на рабочем столе.
3. Настройки открываются кнопкой с шестерёнкой.

**Требования:** 64-битная Windows 10 (версия 1809 или новее) или Windows 11. Устанавливать .NET не нужно: всё необходимое уже внутри программы.

## Как пользоваться

- **Поверх окон:** кнопка «закрепить». Нажмите ещё раз, чтобы вернуть виджет на рабочий стол.
- **Перемещение:** зажмите левую кнопку мыши на виджете и тащите (курсор станет сжатым кулачком). На рабочем столе используйте ручку перемещения в правом верхнем углу карточки.
- **Стиль обложки:** наведите на обложку и нажмите одну из трёх кнопок над ней.
- **Громкость:** ползунок слева (появляется при наведении) или колесо мыши над ним.
- **Свернуть в полоску:** двойной клик по превью, либо просто уберите курсор (зависит от настройки «Сворачивать в полоску»).
- **Полоска:** один клик показывает «назад / пауза / вперёд», два быстрых клика открывают полный виджет, правый клик открывает меню («Настройки» и «Клики сквозь всё»).
- **Прилипание к краю:** включите «Прилипание к углам экрана» в настройках и отпустите виджет у левого или правого края. Клик по квадратику (или вытягивание от края) раскрывает полный виджет.
- **Клики сквозь всё:** значок в трее или меню правого клика по полоске. Режим пропускает все клики сквозь виджет к окнам под ним. **Как выключить:** если виджет в виде полоски или квадратика, нажмите **правой кнопкой мыши на его превью** (маленькая картинка слева на полоске) и выберите «Клики сквозь всё» (пока режим включён, рядом стоит галочка). Превью единственное, что в этом режиме ещё реагирует на мышь. В любом режиме можно также нажать правой кнопкой на значок виджета в трее (он может прятаться за стрелкой `^`) и выбрать «Клики сквозь всё».
- **Изменение размера:** «Настройки», затем «Изменить размер виджета». Тяните белую рамку, по окончании нажмите «Готово».

## Расширение для браузера (лучшие обложки, необязательно)

Windows часто отдаёт крошечную или обрезанную обложку. Расширение для Chrome присылает настоящую обложку нужного размера. Работает в браузере с YouTube Music, YouTube, Spotify, Яндекс Музыкой, Apple Music, Deezer, VK и SoundCloud. Может также не давать YouTube спрашивать «Продолжить?» (экспериментально, отключается в расширенных настройках). Без расширения виджет работает как раньше. Приложениям Spotify и Яндекс Музыки для Windows расширение не нужно.

**Установка:**

1. При первом запуске виджет создаёт папку `extension` рядом с программой (в настройках есть кнопка «Расширение для браузера: открыть папку»).
2. В Chrome откройте `chrome://extensions` и включите **режим разработчика**.
3. Нажмите **«Загрузить распакованное расширение»** и выберите эту папку.
4. Перезагрузите вкладки с музыкой.

Расширение общается только с виджетом на вашем компьютере (`127.0.0.1`) и ничего не отправляет в интернет, кроме загрузки обложки с сервера музыкального сервиса, как это делает сам браузер.

## Сборка из исходников

Нужны .NET 10 SDK и Windows. Файл проекта уже всё настраивает (64 бита, один файл, .NET внутри).

```
dotnet publish -c Release -o out
```

Результат: `out\music-widget.exe`.

</details>

---

Made by Claude.
