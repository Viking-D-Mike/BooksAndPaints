# Books & Paints

Long nights at sea deserve a good book. And a beautiful sunset deserves to be painted.

**Books & Paints** adds real books you can read page by page, a logbook to write and draw in, a shelf to keep them on your ship, and an easel and canvas to paint and sketch what you see on your voyages.

## What's inside

| Item | Where to buy it | Region |
|---|---|---|
| *Treasure Island* (R. L. Stevenson) | Fort Aestrin | Aestrin |
| *Ali Baba and the Forty Thieves* and *The Seven Voyages of Sindbad* | Gold Rock City | Al'Ankh |
| *The Art of War* (Sun Tzu) | Dragon Cliffs | Emerald Archipelago |
| Blank book (becomes any book you want, see below) | Fort Aestrin, Gold Rock City, Dragon Cliffs | all |
| Logbook (write and draw in it, see below) | Fort Aestrin, Gold Rock City, Dragon Cliffs | all |
| Wall bookshelf | Fort Aestrin, Gold Rock City, Dragon Cliffs | all |
| Easel and canvas | Fort Aestrin, Gold Rock City, Dragon Cliffs | all |

The books are the complete original texts, not excerpts.

## Reading

- Hold a book and **right click** to open or close it.
- **Mouse wheel:** turn the pages.
- **Shift + mouse wheel:** bring the book closer or move it further away.
- **+ / -** keys: bigger or smaller text. You stay at the same point of the story.
- Every book remembers its page, also when you save and load the game.
- There is no light in the pages: at night you will need a lamp, like a real sailor.

## Your own books (blank book)

Put your own books in `BepInEx/config/BooksAndPaints/MyBooks`, as **.txt** or **.epub** files (DRM-free epubs; pictures are shown too). Buy a blank book, hold it and right click: choose a book from the list and the blank book becomes that book forever, with its title on the cover. Buy more blank books for more books.

Pictures from epubs can be turned off in F1 (My books > Show pictures).

## Logbook

A blank book of 100 pages for your own voyages. Hold it, right click to open it and press **Enter** to start. Use the bar at the bottom to change between writing and drawing, on the same pages.

- **Write:** click a line and type. Drag over some words to select them, then change their size or underline them; the rest of the text stays as it was.
- **Draw:** pen, pencil and eraser. **Left click** draws, **right click** erases, **mouse wheel** changes the size, **Ctrl + Z** undoes.
- **Trace a view:** drag a box on the page, walk around until you like what you see, and **left click** to take it. Trace it on the full screen, and your drawing appears in the box. Save it for later and you can carry on tracing from anywhere.
- **Sketch a view:** the same as tracing, but the drawing makes itself, in pencil, while you watch. It is a simple image filter that runs on your computer (no AI, no internet). You can retouch it by hand afterwards.
- **Text around drawings:** the text makes room for what you draw, with a straight edge or following the shape. You can also let it run over the drawing.
- **Export:** saves your logbook as an **.epub** book, with your handwriting, drawings and sketches, to share it with other players. You will find it in `BepInEx/config/BooksAndPaints/Exported logbooks`. Whoever gets it puts it in their `MyBooks` folder and turns a blank book into it (it can be read, not changed). It also opens in any e-book reader. When you press Export, write your captain's name: the logbook will be called *Your name's logbook*, or give it a title of your own. Both are remembered for next time.
- **Esc** finishes.

The logbook is bigger than the other books, but it also goes on the bookshelf. Every logbook keeps its own pages with your save. The stains, torn edges and folded corners are only for looks: turn them off in F1 (Logbook > Worn pages).

## Bookshelf

Hold the bookshelf against a wall to hang it, like a picture (you can fix it with the hammer). Hold a book and click the shelf to put it there, standing, next to the others. To take one, just pick it up.

## Painting

1. Put the easel down where you like (on deck or ashore). It always stands upright, facing the way you held it.
2. Hold a canvas and click the easel to put it on.
3. Look at the easel and press **P** to start painting. Press **P** again to finish.

**Picture mode (trace a view):** near the easel, press **O**, frame the view you like and press **O** again. The view is frozen on screen with the canvas over it, half transparent, so you can trace it. The picture is saved with the canvas: press **Enter** near the easel to keep tracing it later, anywhere.

**Tools** (keys 1 to 9): brush, finger (blend), scrape, sponge, wax, charcoal, pastel, eraser (bread crumb) and ink (pen).

- **Left click:** paint. **Right click:** erase. **Mouse wheel:** tool size.
- **20 historical pigments.** Right click a second pigment to mix them like real paint (blue + yellow = green). The brush and the finger also blend wet paint right on the canvas, while wax and ink cover cleanly. Use the shade slider to make a colour lighter or darker. **Alt + click** picks a colour from the painting.
- **Smoothing** slider: the tool follows the mouse a little behind, for clean, steady lines.

Every canvas keeps its own painting. Take it off the easel half done and carry on later, or hang the finished painting on a wall.

Paintings are saved as PNG images in `%USERPROFILE%/AppData/LocalLow/Raw Lion Workshop/Sailwind/BooksAndPaints/slotN/`.

## Configuration

Press **F1** (ConfigurationManager): **Reading** (book distance and text size), **My books** (show pictures) and **Logbook** (worn pages).

## Installation

- **With a mod manager** (Gale, r2modman, Thunderstore Mod Manager): install Books & Paints and you are done.
- **Manually:** install [BepInExPack](https://thunderstore.io/c/sailwind/p/BepInEx/BepInExPack/), then copy the `BooksAndPaints` folder (the DLL and `pintura_bundle`) into `BepInEx/plugins`.

## Compatibility

- The items use fixed slots in the game's item list (24800 to 24809). If another mod uses the same slots, the items are not registered and a warning is written to the BepInEx log.
- The books in Fort Aestrin and Gold Rock City lie on the display table of my [Sailor's Keepsakes](https://thunderstore.io/c/sailwind/p/Viking_D_Mike/SailorsKeepsakes/). You don't need that mod: if the table is not there, Books & Paints puts the same table in its place.

## Uninstalling

**Important:** if you remove the mod, any save that contains one of these items will get stuck on the loading screen. To remove the mod safely, install **Save Cleaner** before loading those saves. Always keep a backup copy of your saves before installing or removing mods.

## Credits

- Mod by Viking D. Mike. Made with the help of Claude (AI).
- Easel and canvas modelled by Viking D. Mike.
- Mod icon: made with an AI image tool (Google Nano Banana 2).
- Book covers, books and bookshelf made by the mod.
- Texts in the public domain: *Treasure Island* by Robert Louis Stevenson (1883); *The Forty Thieves* from *The Blue Fairy Book* and *The Seven Voyages of Sindbad the Sailor* from *The Arabian Nights' Entertainments*, both edited by Andrew Lang (1889 and 1898); *The Art of War* by Sun Tzu, translated by Lionel Giles (1910).
- Logbook handwriting: *La Belle Aurore* by Kimberly Geswein, under the SIL Open Font License (included), with some capitals redrawn for this mod.
- Digital editions: [Standard Ebooks](https://standardebooks.org) (released into the public domain) for *Treasure Island*, *The Art of War* and *The Forty Thieves*; [sacred-texts.com](https://sacred-texts.com) for *Sindbad*.
