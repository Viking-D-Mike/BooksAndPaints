# Books & Paints

Long nights at sea deserve a good book. And a beautiful sunset deserves to be painted.

**Books & Paints** adds real books you can read page by page, a logbook to write and draw in, a shelf to keep them on your ship, castaway barrels with books adrift at sea, and an easel and canvas to paint and sketch what you see on your voyages.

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

The books are the complete original texts, not excerpts. Thirty more books can only be found at sea, inside castaway barrels (see below).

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
- **Export:** saves your logbook as an **.epub** book, with your handwriting, drawings and sketches, to share it with other players. You will find it in `BepInEx/config/BooksAndPaints/Exported logbooks`. Whoever gets it puts it in their `MyBooks/LogBooks` folder, and it may turn up at sea inside a castaway barrel, with the look of a real logbook (it can be read, not changed). Shared logbooks are not listed in the blank book: they are found at sea. It also opens in any e-book reader. When you press Export, write your captain's name: the logbook will be called *Your name's logbook*, or give it a title of your own. Both are remembered for next time.
- **Cover:** give each logbook its own title and leather colour (navy blue, brown, black, oxblood, green, tan, grey or purple), so you can tell them apart at a glance: one for your voyages, another for the islands you find... The title is printed in gold on the cover and the spine, instead of *Ship's Log*.
- **Esc** finishes.

The logbook is bigger than the other books, but it also goes on the bookshelf. Every logbook keeps its own pages with your save. The stains, torn edges and folded corners are only for looks: turn them off in F1 (Logbook > Worn pages).

## Castaway barrels

Now and then, while you sail in open sea far from any land, you may spot a small barrel adrift ahead of you: a pole with a red rag that waves in the wind (and hangs down when there is no wind) and a little lantern that lights up at night.

- Pick it up like a crate. Look at it, or hold it, and **right click** to break it open.
- Inside there is a book, and the barrel gives you some firewood for the stove. Other mods can add their own finds too (see *For modders* below).
- If you sail away and leave it behind, it is lost.

The books come from a collection of **30 public domain books of the sea and of the age of sail**, chosen so that you rarely find the same one twice: *Moby-Dick*, *Robinson Crusoe*, *Twenty Thousand Leagues Under the Sea*, *The Mysterious Island*, *Two Years Before the Mast*, *Captains Courageous*, *The Rime of the Ancient Mariner*, *Typhoon*, *Youth*, *Lord Jim*, *The Sea-Wolf*, *The Coral Island*, *Mr. Midshipman Easy*, *Captain Blood*, *The Swiss Family Robinson*, *Sailing Alone Around the World*, *The Narrative of Arthur Gordon Pym*, *Toilers of the Sea*, *The Voyage of the Beagle*, *Captain Cook's Journal*, *A Voyage to the South Sea* (the Bounty), *Gulliver's Travels*, *Kidnapped*, *The Odyssey*, *The Iliad*, *Around the World in Eighty Days*, *The Count of Monte Cristo*, *Don Quixote*, *Peter Pan* and *Three Men in a Boat*. Many of them come with their original illustrations.

**Logbooks from other players:** put the logbooks other players share with you (the exported .epub files) in `BepInEx/config/BooksAndPaints/MyBooks/LogBooks` (in `MyBooks` works too). From then on, castaway barrels may bring one of them instead of a book, with the cover and size of a logbook. Your own logbooks never turn up for you, and logbooks are not listed in the blank book.

Castaway barrels are rare on purpose: on average about one every four hours of sailing in open sea. You can change it in F1 (Castaway barrel).

## For modders: your own loot in castaway barrels

Other mods can put their own items in castaway barrels. The barrel always gives its firewood and its book; your item comes out as an extra, with the chance you choose. Use Books & Paints as a **soft dependency**, so your mod keeps working without it.

```csharp
using BepInEx;
using BepInEx.Bootstrap;
using System.Runtime.CompilerServices;

[BepInPlugin("you.yourmod", "Your Mod", "1.0.0")]
[BepInDependency("vikingdmike.booksandpaints", BepInDependency.DependencyFlags.SoftDependency)]
public class YourPlugin : BaseUnityPlugin
{
    private void Awake()
    {
        if (Chainloader.PluginInfos.ContainsKey("vikingdmike.booksandpaints"))
            BarrelLoot.Register();
    }
}

// In a class of its own, so Books & Paints is only needed when it is installed
internal static class BarrelLoot
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Register()
    {
        BooksAndPaints.CastawayBarrels.AddLoot(
            "you.yourmod.chart",                       // a unique id
            () => YourMod.HasSomethingToFind() ? 0.5f : 0f,   // chance (0-1), asked every time a barrel is opened
            (position, rotation) =>
            {
                // Spawn your item at position (just above the opened barrel, facing the player).
                // For a game item you can use: BooksAndPaints.CastawayBarrels.SpawnGameItem(index, position, rotation);
                return "a sea chart";                  // text for the notice; "" for none, null if nothing was spawned
            });
    }
}
```

- The notice then reads: *Inside the barrel: "Moby-Dick" and a sea chart*.
- `RemoveLoot(id)` takes your loot out again. `ApiVersion` goes up if this API ever changes.
- If your code throws an error, it is written to the log and the barrel gives its book as usual.
- In your project, reference `BibliotecaMod.dll` from Books & Paints (with *Copy Local* off).

## For modders: following what players draw in their logbooks

Other mods can follow the sketches and traces players make in their logbooks (for example, to reward drawings of the sea life they see). It is **read only**: nothing here changes a logbook. Use Books & Paints as a **soft dependency**, as in the barrels example above.

```csharp
// In a class of its own, called only when Books & Paints is installed (see the barrels example)
internal static class LogbookWatch
{
    [MethodImpl(MethodImplOptions.NoInlining)]
    public static void Register()
    {
        // Right after the player takes the view for a Sketch or a Trace, while the camera is still on it
        BooksAndPaints.Logbooks.PhotoTaken += photo =>
        {
            // photo.LogbookId, photo.Sketch, photo.Page, photo.AutoSketch (Sketch or Trace), photo.Camera
            // photo.ScreenRect: the frame, in screen pixels with (0,0) at the bottom left (as Camera.ScreenPointToRay uses them)
            UnityEngine.Ray ray = photo.Camera.ScreenPointToRay(photo.ScreenRect.center);
        };
        // When a sketch is deleted
        BooksAndPaints.Logbooks.SketchRemoved += (logbookId, sketch) => { };
    }

    // For example, when the player shows the logbook they hold
    public static void Check(ShipItem held)
    {
        int id = BooksAndPaints.Logbooks.GetLogbookId(held);   // -1 if it is not a logbook
        if (id < 0) return;
        for (int page = 1; page <= BooksAndPaints.Logbooks.PageCount; page++)
        {
            BooksAndPaints.Logbooks.PageInfo info = BooksAndPaints.Logbooks.GetPage(id, page);
            // info.Text: the typed text of the page; info.Sketches: Number, Box and Finished of each sketch
        }
    }
}
```

- The logbook id and the sketch numbers stay the same with the save. Taking a new view for the same sketch sends its number again.
- A sketch is *Finished* when the player pressed Finished (Trace) or the Sketch has drawn itself.
- `GetPage` also works with logbooks that are not loaded (it reads them from the save folder).
- If your code throws an error, it is written to the log and the logbook works as usual.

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

Press **F1** (ConfigurationManager): **Reading** (book distance and text size), **My books** (show pictures), **Logbook** (worn pages) and **Castaway barrel** (how often they appear, and how often they bring a logbook from another player).

## Installation

- **With a mod manager** (Gale, r2modman, Thunderstore Mod Manager): install Books & Paints and you are done.
- **Manually:** install [BepInExPack](https://thunderstore.io/c/sailwind/p/BepInEx/BepInExPack/), then copy the `BooksAndPaints` folder (the DLL, `pintura_bundle` and the `Sea books` folder) into `BepInEx/plugins`.

## Compatibility

- The items use fixed slots in the game's item list (24800 to 24810). If another mod uses the same slots, the items are not registered and a warning is written to the BepInEx log.
- The books in Fort Aestrin and Gold Rock City lie on the display table of my [Sailor's Keepsakes](https://thunderstore.io/c/sailwind/p/Viking_D_Mike/SailorsKeepsakes/). You don't need that mod: if the table is not there, Books & Paints puts the same table in its place.

## Uninstalling

**Important:** if you remove the mod, any save that contains one of these items will get stuck on the loading screen. To remove the mod safely, install **Save Cleaner** before loading those saves. Always keep a backup copy of your saves before installing or removing mods.

## Credits

- Mod by Viking D. Mike. Made with the help of Claude (AI).
- Easel, canvas and castaway barrel modelled by Viking D. Mike. The body of the castaway barrel is the game's own barrel, made smaller.
- Mod icon: made with an AI image tool (Google Nano Banana 2).
- Book covers, books and bookshelf made by the mod.
- Texts in the public domain: *Treasure Island* by Robert Louis Stevenson (1883); *The Forty Thieves* from *The Blue Fairy Book* and *The Seven Voyages of Sindbad the Sailor* from *The Arabian Nights' Entertainments*, both edited by Andrew Lang (1889 and 1898); *The Art of War* by Sun Tzu, translated by Lionel Giles (1910).
- Logbook handwriting: *La Belle Aurore* by Kimberly Geswein, under the SIL Open Font License (included), with some capitals redrawn for this mod.
- The 30 books of the castaway barrels are public domain texts from Project Gutenberg (gutenberg.org), with their illustrations made smaller to save space.
- Digital editions: [Standard Ebooks](https://standardebooks.org) (released into the public domain) for *Treasure Island*, *The Art of War* and *The Forty Thieves*; [sacred-texts.com](https://sacred-texts.com) for *Sindbad*.

## License

- The source code is under the **MIT License** (see `LICENSE`): feel free to learn from it and reuse it, crediting Viking D. Mike. It is on [GitHub](https://github.com/Viking-D-Mike/BooksAndPaints).
- The 3D models made for this mod (easel, canvas and castaway barrel) are not covered by the MIT License: please ask before reusing them.
- The books are in the public domain and the logbook handwriting is under the SIL Open Font License, as listed above.
