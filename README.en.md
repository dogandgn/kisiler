[Home](README.md) · [Türkçe](README.tr.md)

# KİŞİLER 1.6.5 | Path of Exile 2 | Windows x64

## Get started

1. Extract the ZIP, close any earlier copy, and open KİŞİLER.exe. The package includes .NET for Windows 10 (2004 or later) and Windows 11 x64. No administrator privileges, game installation changes, or account sign-in are needed. The executable has no Authenticode signature. Only run a copy you trust.
2. Select EN in the top right for English or TR for Turkish. The first launch defaults to Turkish. Your choice is saved on this computer and takes effect immediately. The app language controls the interface, prices, dates and notifications. Use English item names for searches and the English game interface for best recognition.
3. Choose your character’s league. The default is Conquerors of Wraeclast. Keep Auto or choose Chaos, Exalted or Divine for all prices.
4. Click Minimize and play. Use Windowed Fullscreen in PoE 2.
   The window hides while shortcuts and price refreshes keep working.
   The notification icon stays available when you reopen the window. Click the
   KİŞİLER icon near the clock or open the desktop shortcut again to restore the
   window. Check the hidden icons menu if needed. Right-click the icon and select
   Exit to quit.

## Settings, shortcuts and updates

In versions 1.4 through 1.6.4, open Settings → Check for updates. To install manually, close the old copy and extract KISILER-1.6.5-win-x64.zip into a new folder. An in-place update preserves the existing executable name and shortcuts. Keep the executable in a writable folder. From 1.4 onward, the app checks this project's GitHub Releases at launch by default. A push alone does not trigger notifications.

- Open Settings in the upper left. Click Scan or Clear, then press a key or a combination such as Ctrl+F9. Esc cancels. Reset keys restores F7 and F8. These are the defaults used in the examples below. Choose keys that do not conflict with your game controls. While PoE 2 has focus, KİŞİLER reserves those shortcuts. Some keys are reserved by the app or Windows.
- Startup checks and notifications are on by default. Automatic installation and beta releases are off. Enabling automatic installation allows KİŞİLER to download, replace its executable and restart on startup. Keep the window in focus. Switching to the game before handoff interrupts installation.
- Choose Update automatically for a one-time installation or Download manually to open the GitHub release page. Later defers until next launch. Skip this version suppresses that version. Check for updates still finds skipped versions and works even if startup checks are off.
- Updates verify a signed manifest and the SHA-256 hashes of the ZIP and executable. If the new app fails to start, the installer attempts to restore the previous executable. Settings stay in your Windows profile. The built-in updater replaces only the running executable. For the latest documentation, use the full ZIP.
- The executable has no Windows Authenticode certificate. For manual downloads, check the ZIP hash against the release notes. Use the official repository at https://github.com/dogandgn/kisiler/releases.

## Stash and Inventory

Open a panel, move the pointer away from items and wait for any tooltip to disappear. Press F7 once. Hover over a recognized item to see its name, unit price and conversions. When a stack count above one is readable, the card also shows the total.

Press F7 again after moving items, splitting stacks or changing tabs. F8 clears the results. Switching away from the game clears the overlay too.

## Trial of Chaos

Press F7 with the Trialmaster’s 2×2 reward grid visible. Prices appear beside their respective columns. Hover for details. Clicking, scrolling or pressing F8 clears the labels. Scan again each round.

KİŞİLER matches Currency and Soul Core icons against its catalog. A badge shows the stack total when the count is readable. **/ea** marks a unit price when the quantity is unclear. **Price unknown** means there is no single verified quote. **Unreadable** means the icon could not be matched. If a tooltip covers an icon, move the pointer away and scan again. F7 uses the latest available price data.

## Expedition · Runeshape Combinations

Open the list and press F7 or use Take screenshot. Windows text recognition reads each reward name and quantity. Check the price to the right or hover over a row for details. When the quantity is unclear, the badge shows the unit price. Scan again after the list changes.

Matching uses the built-in catalog and names from the current league. Use English item names and Windows English OCR for best results. The recognition catalog covers 324 [Runeshape Combinations](https://poe2db.tw/Runeshape_Combinations#RuneshapeCombinations). **Price unknown** marks a detected reward with no verified market price. **Unreadable** marks a row with no readable text. Levels and quantities are matched separately. Keep the full row visible.

## Ange and Currency Exchange

Open I Have or I Want, select a category and press F7 once with the pointer over a blank part of the panel. Small prices below the icons are for one item. Hover over an icon or name for details.

- C means Chaos Orb, E means Exalted Orb and D means Divine Orb. A dash means no price. Dots indicate possible matches. The letters k and M stand for thousand and million.
- Hold Shift while scrolling. Release Shift to refresh the visible list once.
- Scrolling without Shift hides old prices. Middle-click inside the list once to refresh. The game may also perform its own middle-click action.
- Selecting a category or releasing the scroll bar after dragging triggers one refresh.
- Esc, closing the list, choosing an item or moving away from the panel clears labels. Use F8 to clear manually.
- Press F7 again when reopening the list, after typing in the game’s search box or if labels disappear.

## Prices and troubleshooting

Auto highlights the currency with the highest observed trade volume for each item on poe.ninja. If volume data is missing, items worth at least one Divine use Divine. The rest use Exalted. Prices are estimates. Check expensive trades in Currency Exchange before selling.

Market data refreshes about once an hour. Refresh prices requests a market update. F7 only reads the visible items. The displayed time is when the data was retrieved. Requests are spaced at least five minutes apart per league. If offline, the app uses the last available prices for that league.

Press Ctrl+F in KİŞİLER to search by English item name. Esc clears the search. Open Stash, Inventory or Ange in PoE 2, then click Take screenshot in KİŞİLER. The game comes to the front. Keep the window visible and stationary for a moment. One frame of the game area opens in a local preview. Hover or use the arrow keys to browse prices. Press Esc to return. There is no image file picker.

If an item is missed, clear Stash filters, dismiss tooltips and try F7 again. The app uses local Windows text recognition and icon matching. Similar icons, small cells, unusual scaling and color filters can cause errors. Recognition was tested primarily at 1920 × 1080. The tool covers exchange items, including currency, essences, fragments and runes. It cannot appraise equipment modifiers. F7 and F8 are active only when PoE 2 is in front. Check other apps for conflicting shortcuts.

## Privacy

Each supported manual action reads at most one frame. While Ange tracking is active the app checks mouse position, button activity and specific shortcut keys locally. It does not send game inputs, access game files or memory, or use the clipboard. Screenshots stay in memory and are never uploaded. Market data comes from poe.ninja. Update checks and downloads contact GitHub. Settings and prices are saved under %LOCALAPPDATA%\HoverPrice. Closing the main window exits the app.

KİŞİLER is independent and has no endorsement from Grinding Gear Games. Compliance and account safety cannot be guaranteed.

GGG policy    https://www.pathofexile.com/developer/docs
Market data   https://poe.ninja/docs/api
