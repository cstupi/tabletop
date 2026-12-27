# UI scale up to 200 %

Issue #157. The UI scale slider goes to 200 %, and at 200 % every panel, dialog and button stays on screen and usable.

A layout works in a **view**: the window's pixels divided by the UI scale. Layouts were designed for views from 1280x720 up. Full HD
at 200 % is a 960x540 view, where the play Hud's decision box had no height left.

## The least view

- The maximum is 200 % (`ClientSettings.MaxUiScale`).
- The least view is 960x540 at text size 100 %, and grows with the text size (1248x702 at 130 %), since the panels are mostly text. In a
  window too small for it the client draws at a smaller scale than the setting (`ClientSettings.UiScaleIn`), which keeps its value: the
  scale follows as the window is resized. A window under 960x540 draws under 100 %.
- Every page, panel and dialog fits the least view.

| Window | Largest scale drawn, text 100 % | Text 130 % |
| --- | --- | --- |
| 1920x1080 | 200 % | 153 % |
| 1366x768 | 142 % | 109 % |
| 1280x720 | 133 % | 102 % |
| 640x360 | 66 % | 51 % |

Rejected: raising the maximum alone (breaks play on Full HD); a least view of 1280x720 (200 % on Full HD would silently be 150 %).

## The compact play Hud

`HudFrame.CompactPlay` is play's row table in a view under 1280 wide (`HudFrame.CompactBelow`). From 1280 up `HudFrame.Play` is unchanged.
No two solid parts overlap from 960x540 up. Against `Play`:

- **The header** has the width between the corner and Undo; the toasts stand below it instead of beside it.
- **The open log** takes the left column, 480 wide. The roster and the unit or terrain card hide while it is open: the log and a move's
  decision box do not both fit in the right column at 540 high. During deployment the roster is the list of units to place, so the log is
  closed to place one.
- **The decision box and the dice tray** are 456 wide: what the 480 card and three 8 px gaps leave of 960.
- **The loading strip** is an overlay at the left column's foot, above the replay bar. As a solid part it took 44 px from the decision
  box all the time; at the centre it would cover the box's buttons.

The toasts and the loading strip draw over the panels, and under the turn banner, the Game over message and the menus.

The bar over the acting unit takes the nearest clear corner between two panels when no place beside, above or below one is clear. Where the
panels leave no room for it at all it stays under them; the decision box has the same buttons.

### Header

In the compact frame the header has two fits past Tight (`HeaderFit`):

- **Bare**: the tiles without their activation dots (the count is in the tile's tooltip).
- **Least**: the step strip as marks only; the tiles share the line's width, each `T3` and its score, without the player icon and the ▶ (the
  acting tile's brighter border stays); `Before 1` for `Before round 1`; the Game over button's text is cut with an ellipsis.

Three or four teams draw Least at 960 wide, two teams Bare during a round.

A view from 1280 up stops at Tight: there an overlong header runs into the free room beside it and keeps the dots.

## The other pages

- **Options**: where the window leaves the rows less than their widest label and control need (560 px, more at a larger text size), the
  description goes under the rows, always two lines tall, so the rows keep their place from one row to the next.
- **Key overlay**: a column per group where the window is wide enough, else the two shortest groups stacked until the columns fit
  (`KeyOverlayView.Pack`); taller than the window, the columns scroll.
- **Key hint bar**: one line; the hints that do not fit are left out from the end. At 960 wide that is `Esc menu`, whose button is in the
  top bar.
- **Terrain tool**: its tile list still takes a tall panel's height; in a panel lower than the tool needs, the tool scrolls as the others do.
- **Top bar of lobby and setup**, with three or four teams: the team chips drop their titles, then End setup (or who takes it) is cut with
  an ellipsis. The tooltips say both.
- **Toasts in lobby and setup** (`HudFrame.CompactSetup`, a view under 1280 wide): at the table's top right, over the selected piece's card;
  beside the card and an open tool panel there is no room, and they went under the card, off the window.
- **Undo dice rolls?**: a roll too long for the window (40 dice) is cut with an ellipsis; the prompt was as wide as its longest line.

## Not covered

The 3D table draws at the view's resolution, not the window's: at 200 % on Full HD it is 960x540, stretched. It was so at 125 % and 150 % too.
