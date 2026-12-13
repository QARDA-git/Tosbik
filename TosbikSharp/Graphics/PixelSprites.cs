using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace TosbikSharp.Graphics;

public readonly record struct Bgra(byte B, byte G, byte R, byte A = 255)
{
    public static Bgra FromHex(string hex, byte alpha = 255)
    {
        var h = hex.AsSpan().TrimStart('#');
        byte r = Convert.ToByte(h[0..2].ToString(), 16);
        byte g = Convert.ToByte(h[2..4].ToString(), 16);
        byte b = Convert.ToByte(h[4..6].ToString(), 16);
        return new Bgra(b, g, r, alpha);
    }
}

public sealed record PixelSprite(string[] Grid, Dictionary<char, Bgra> Palette, int Dx = 0, int Dy = 0);

public static class PixelSprites
{
    public static readonly Dictionary<char, Bgra> TurtlePalette = new()
    {
        ['O'] = Bgra.FromHex("#2b3317"),
        ['L'] = Bgra.FromHex("#bbcf48"),
        ['l'] = Bgra.FromHex("#bbcf48"),
        ['H'] = Bgra.FromHex("#d5e86b"),
        ['S'] = Bgra.FromHex("#9bb132"),
        ['G'] = Bgra.FromHex("#6e823a"),
        ['P'] = Bgra.FromHex("#879d4d"),
        ['D'] = Bgra.FromHex("#4a5425"),
        ['E'] = Bgra.FromHex("#1e1f1c"),
        ['B'] = Bgra.FromHex("#f28c92"),
        ['M'] = Bgra.FromHex("#c84b58"),
        ['W'] = Bgra.FromHex("#ffffff"),
    };

    public static readonly Dictionary<string, string[]> TurtleFrames = new()
    {
        ["idle"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO..OO",
            ".OHLEELLEEOOGGGGGGDDGGGGDO.OLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOOLLO",
            ".OLLLLLLLLODDDDDDDDDDDDDDOLLLO",
            ".OLLLELLLELDDDDDDDDDDDDDOLLLO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OLLLLOOSSSSSSSOLLLO......",
            ".....OSSSSO.OOOOOOO.OSSO......",
            "......OOOO...........OOO......",
            "..............................",
        ],
        ["blink"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO..OO",
            ".OHLLLLLLLOOGGGGGGDDGGGGDO.OLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOOLLO",
            ".OLLLLLLLLODDDDDDDDDDDDDDOLLLO",
            ".OLLLELLLELDDDDDDDDDDDDDOLLLO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OLLLLOOSSSSSSSOLLLO......",
            ".....OSSSSO.OOOOOOO.OSSO......",
            "......OOOO...........OOO......",
            "..............................",
        ],
        ["walk1"] = [
            "..............................",
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO..OO",
            "..OHLLLLLOOGGGGGGGGGDGGDGO.OLO",
            ".OHLEELLEEOOGGGGGGDDGGGGDOOLLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOLLLO",
            ".OLLLLLLLLODDDDDDDDDDDDDDOLLO.",
            ".OLLLELLLELDDDDDDDDDDDDDOLLSO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOSSSO....",
            "....OLLLLLLLLLLLLLLLLLLLO.....",
            "....OLLLLOOSSSSSSSSOOLLLO.....",
            "....OSSSSO.OOOOOOOO..OSSO.....",
            ".....OOOO.............OOO.....",
            "..............................",
        ],
        ["walk2"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO..OO",
            ".OHLEELLEEOOGGGGGGDDGGGGDO.OLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOOLLO",
            ".OLLLLLLLLODDDDDDDDDDDDDDOLLLO",
            ".OLLLELLLELDDDDDDDDDDDDDOLLLO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            "......OLLLLOOLLLLLOLLLO.......",
            "......OLLLLOOSSSSSOLLLO.......",
            "......OSSSSO.OOOOO.OSSO.......",
            ".......OOOO.........OOO.......",
            "..............................",
        ],
        ["eat"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO..OO",
            ".OHLEELLEEOOGGGGGGDDGGGGDO.OLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOOLLO",
            ".OBLLLLLLBODDDDDDDDDDDDDDOLLLO",
            ".OLLLEMMELDDDDDDDDDDDDDDOLLLO.",
            "..OLLLEMMLLLODDDDDDDDDDOLLSO..",
            "..OLLLLEELLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OLLLLOOSSSSSSSOLLLO......",
            ".....OSSSSO.OOOOOOO.OSSO......",
            "......OOOO...........OOO......",
            "..............................",
        ],
        ["happy"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO...OO",
            "...OHHHHLODGGGGGGGGGDGGDGO.OLO",
            "..OHHHHLLODGGGGGGGGGDGGDGOOLLO",
            "..OHLELLLOOGGGGGGGGGDGGDGOLLLO",
            ".OHLEELELEOOGGGGGGDDGGGGDOLLO.",
            ".OLLLLLLLLODGGGGGDGGGGGGDOLLO.",
            ".OBLLLLLLBODDDDDDDDDDDDDDOLLSO",
            ".OLLLELLLELDDDDDDDDDDDDDOLLSO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOSSSO....",
            "....OLLLLLLLLLLLLLLLLLLLO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OSSSSOOSSSSSSSOSSSO......",
            "......OOOO..OOOOOOO.OOO.......",
            "..............................",
            "..............................",
        ],
        ["full"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO..OO",
            ".OHLEELLEEOOGGGGGGDDGGGGDO.OLO",
            ".OLLEELLEEODGGGGGDGGGGGGDOOLLO",
            ".OBBLLLLBBODDDDDDDDDDDDDDOLLLO",
            ".OLLLLLLLLLDDDDDDDDDDDDDOLLLO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OLLLLOOSSSSSSSOLLLO......",
            ".....OSSSSO.OOOOOOO.OSSO......",
            "......OOOO...........OOO......",
            "..............................",
        ],
        ["sleep"] = [
            "..............................",
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO.....",
            "...OHHHHLODGGGGGGGGGDGGDGO....",
            "..OHHHHLLODGGGGGGGGGDGGDGO....",
            "..OHLLLLLOOGGGGGGGGGDGGDGO....",
            ".OHLLLLLLLOOGGGGGGDDGGGGDO..OO",
            ".OLLEELLEEODGGGGGDGGGGGGDO.OLO",
            ".OLLLLLLLLODDDDDDDDDDDDDDOOLLO",
            ".OBLLLLLLBLDDDDDDDDDDDDDOLLLO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOSSSO....",
            "....OLLLLLLLLLLLLLLLLLLLO.....",
            ".....OSSSSOOSSSSSSSOSSSO......",
            "......OOOO..OOOOOOO.OOO.......",
            "..............................",
            "..............................",
        ],
        ["wink"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            "....OOOOOGGDGGGGGGGDGGGGO...OO",
            "...OHHHHLODGGGGGGGGGDGGDGO.OLO",
            "..OHHHHLLODGGGGGGGGGDGGDGOOLLO",
            "..OHLLLLLOOGGGGGGGGGDGGDGOLLLO",
            ".OHLWELLELOOGGGGGGDDGGGGDOLLO.",
            ".OLLEELLEEODGGGGGDGGGGGGDOLLO.",
            ".OBLLLLLLBODDDDDDDDDDDDDDOLLSO",
            ".OLLLELLLELDDDDDDDDDDDDDOLLSO.",
            "..OLLLEEELLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOLLSO...",
            "...OLLLLLLLLLLOOOOOOOOLLSO....",
            "....OLLLLLLLLLLLLLLLLSSSO.....",
            ".....OLLLLOOLLLLLLLOLLLO......",
            ".....OLLLLOOSSSSSSSOLLLO......",
            ".....OSSSSO.OOOOOOO.OSSO......",
            "......OOOO...........OOO......",
            "..............................",
        ],
        ["excited"] = [
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO...OO",
            "....OOOOOGGDGGGGGGGDGGGGO..OLO",
            "...OHHHHLODGGGGGGGGGDGGDGOOLLO",
            "..OHHHHLLODGGGGGGGGGDGGDGOLLLO",
            "..OHLWLLWLOGGGGGGGGGDGGDGOLLO.",
            ".OHLEELLEEOOGGGGGGDDGGGGDOLLO.",
            ".OBLLLLLLBODGGGGGDGGGGGGDOLLSO",
            ".OLLLLMMLLODDDDDDDDDDDDDDOLLSO",
            ".OLLLLMMLLLDDDDDDDDDDDDDOLLSO.",
            "..OLLLEELLLLODDDDDDDDDDOLLSO..",
            "..OLLLLLLLLLSODDDDDDDDOSSSO...",
            "...OLLLLLLLLLLOOOOOOOOLLLO....",
            "....OLLLLLOOLLLLLLLOLLLO......",
            "....OSSSSOOSSSSSSSSOSSO.......",
            ".....OOOO..OOOOOOOO.OO........",
            "..............................",
            "..............................",
            "..............................",
        ],
        ["shell_hide"] = [
            "..............................",
            "..............................",
            "..............OOOOOOO.........",
            "...........OOOPPPDPPOOO.......",
            "..........OPPPPPGDPPPPDO......",
            ".........OPPPGGGGDGGPPPO......",
            "........OGGGDDDDDDDDGGGOO.....",
            ".......OOGGDGGGGGGGDGGGGO.....",
            "......OHLODGGGGGGGGGDGGDGO....",
            ".....OHLLODGGGGGGGGGDGGDGO....",
            "....OHLELOOGGGGGGGGGDGGDGO....",
            "....OLLELOOGGGGGGGDDGGGGDO....",
            "....OBLLLODGGGGGGDGGGGGGDOO...",
            ".....OLLLLODDDDDDDDDDDDDDOO...",
            "......OLLLLDDDDDDDDDDDDDDO....",
            ".......OOOOODDDDDDDDDDDDO.....",
            "........OLLLLOOOOOOOOLLO......",
            "........OSSSSO......OSSO......",
            ".........OOOO........OO.......",
            "..............................",
            "..............................",
            "..............................",
        ],
    };

    private static Dictionary<char, Bgra> Pal(params (char K, string Hex)[] items) =>
        items.ToDictionary(x => x.K, x => Bgra.FromHex(x.Hex));

    public static readonly Dictionary<string, PixelSprite> FoodSprites = new()
    {
        ["marul"] = new([
            "...OOOO...", "..OLLLLOO.", ".OLWLLGGLO", ".OLGLLGGDO", "OLGGWLGGDO",
            "OGGLLGGGDO", ".OGGDDGDO.", "..ODWDDDO.", "...OODDO..", ".....OO..."
        ], Pal(('O', "#1f3b1a"), ('G', "#58b947"), ('L', "#8be05f"), ('D', "#388730"), ('W', "#c9f59d"))),

        ["cilek"] = new([
            "...OOOO...", "..OGLLGO..", ".OOOGGOOO.", ".ORHYRHRDO", "ORHRRRYRDO",
            "ORYRRHRRDO", ".ORRYRRDO.", "..ORRYDO..", "...ORDO...", "....OO...."
        ], Pal(('O', "#3b171b"), ('R', "#e63946"), ('H', "#ff6b6b"), ('D', "#b51f2d"), ('Y', "#ffe066"), ('G', "#4ea832"), ('L', "#7fd64f"))),

        ["salatalik"] = new([
            "..OOOOOO..", ".ODGGGGDO.", "ODGLLLLGDO", "OGLWLLWLGO", "OGLLWWLLGO",
            "OGLLWWLLGO", "OGLWLLWLGO", "ODGLLLLGDO", ".ODGGGGDO.", "..OOOOOO.."
        ], Pal(('O', "#1c381c"), ('D', "#2f7d32"), ('G', "#66bb6a"), ('L', "#c8e6a0"), ('W', "#eef8d5"))),

        ["havuc"] = new([
            ".....OGLO.", "....OGGGO.", "....OOGOO.", "...OHCCDO.", "..OHCCCDO.",
            "..OHCCDO..", ".OHCCDO...", ".OCCDO....", "OCCO......", ".OO......."
        ], Pal(('O', "#3b2314"), ('G', "#4caf50"), ('L', "#81c784"), ('C', "#ff8c24"), ('H', "#ffb347"), ('D', "#d9620f"))),

        ["karpuz"] = new([
            "..........", "....OO....", "...ORRO...", "..OHSRRO..", ".OHRRSRRO.",
            ".ORSRRRRO.", "OWWWWWWWWO", "OGGGGGGGGO", ".OOOOOOOO.", ".........."
        ], Pal(('O', "#24331d"), ('G', "#388e3c"), ('W', "#e8f5e9"), ('R', "#ff4d5a"), ('H', "#ff7a84"), ('S', "#262121"))),

        ["yaban_mersini"] = new([
            "...OOGOO..", "..OOOBOOO.", ".OBHBBHBBO", ".OBBBDDBBO", "OOBBBOOBBO",
            "OBHBOBHBBO", "OBBBOBBBDO", "ODBBOODDBO", ".OO...OOO.", ".........."
        ], Pal(('O', "#191c36"), ('B', "#3f51b5"), ('H', "#7986cb"), ('D', "#283593"), ('G', "#4ea832"))),

        ["karahindiba"] = new([
            "...OOOO...", "..OYHYDO..", ".OYHHHYDO.", "..OYDYDO..", "...OOGO...",
            ".OOOGGOOO.", "OLGGOGGGLO", ".OOGOGGOO.", "...OOGO...", "....OO...."
        ], Pal(('O', "#2e3315"), ('Y', "#ffd54f"), ('H', "#fff176"), ('D', "#f9a825"), ('G', "#4ea832"), ('L', "#7ed957"))),

        ["domates"] = new([
            "....OO....", "..OOGGOO..", ".ORRGGRRO.", "ORWWRRRRDO", "ORWHRRRRDO",
            "ORRRRRRRDO", "ORRRRRRRDO", ".ORRRRRDO.", "..ODDDDO..", "...OOOO..."
        ], Pal(('O', "#3b1717"), ('G', "#4ea832"), ('R', "#e53935"), ('H', "#ff8a80"), ('D', "#b71c1c"), ('W', "#ffffff"))),
    };

    public static readonly Dictionary<string, PixelSprite> PropSprites = new()
    {
        ["heart"] = new([".OO.OO.", "ORRORRO", "OHRRRRO", "ORRRRRO", ".ORRRO.", "..ORO..", "...O..."],
            Pal(('O', "#5e1526"), ('R', "#ff4d6d"), ('H', "#ff9eb0"))),
        ["sparkle"] = new(["...Y...", "...W...", "..YWY..", "YWWWWWY", "..YWY..", "...W...", "...Y..."],
            Pal(('Y', "#ffe66d"), ('W', "#ffffff"))),
        ["star"] = new(["...O...", "..OYO..", "OOYHYOO", "OYHWYHO", ".OOYOO.", ".OYOYO.", ".O...O."],
            Pal(('O', "#6b470c"), ('Y', "#ffd43b"), ('H', "#fff3a1"), ('W', "#ffffff"))),
        ["music"] = new(["...OOOO", "..OCCHO", "..OCOOO", "..OC...", ".OOC...", "OCHC...", "OCCC...", ".OO...."],
            Pal(('O', "#13293d"), ('C', "#4ce0f5"), ('H', "#b8f7ff"))),
        ["flower"] = new(["..OOO..", ".OPHPO.", "OPHYHPO", ".OPPPO.", "..OGO..", ".OGOGO.", "...O..."],
            Pal(('O', "#4a1930"), ('P', "#ff85b3"), ('H', "#ffc4dc"), ('Y', "#ffe066"), ('G', "#52b748"))),
        ["bulb"] = new(["..OOO..", ".OYWYO.", "OYWYYYO", "OYYYYYO", ".OYYYO.", "..OGO..", "..OGO..", "...O..."],
            Pal(('O', "#332914"), ('Y', "#ffe066"), ('W', "#ffffff"), ('G', "#9ca3af"))),
        ["snowman"] = new([
            "....OOOO....", "...OEEEEO...", "..OOOOOOOO..", "...OWWWWO...", "..OWEWWEWO..",
            "..OWWCCWWO..", "...ORRRRO...", "..OWWWWWWO..", ".OWWWEWWWWO.", ".OWWWWWWSSO.",
            ".OWWWEWWSSO.", "..OWWWWSSO..", "..OSSSSSSO..", "...OOOOOO..."
        ], Pal(('O', "#2a3548"), ('W', "#f4f8ff"), ('S', "#cbd9ec"), ('R', "#e63946"), ('C', "#ff8c24"), ('E', "#1e2430"))),
        ["lantern"] = new(["..OOO..", ".OMMMO.", "..OYO..", ".OYWYO.", ".OYWYO.", ".OMMMO.", "...M...", "...M...", "...M...", "..OOO.."],
            Pal(('O', "#29231f"), ('M', "#574b45"), ('Y', "#ffd166"), ('W', "#fff8d6"))),
    };

    public static readonly Dictionary<string, PixelSprite> AccessorySprites = new()
    {
        // All coordinates are pixel-aligned to Tosbik's 30x22 head/eyes/neck (facing LEFT)
        ["glasses"] = new([
            "OOOOOOOOO",
            "OWAOOWAO.",
            "OAGOOAGO.",
            ".OO..OO.."
        ], Pal(('O', "#141923"), ('G', "#1f3045"), ('A', "#5ce1ff"), ('W', "#ffffff")), 3, 8),

        ["beanie"] = new([
            "...OOO...",
            "..OWWWO..",
            "..OOROO..",
            ".ORHRHRO.",
            ".ORDRDRO.",
            "OWWSSWWWO",
            ".OOOOOOO."
        ], Pal(('O', "#3b1018"), ('R', "#d93644"), ('H', "#ff6b78"), ('D', "#a31e2c"), ('W', "#fff8f0"), ('S', "#dfd3c3")), 2, 0),

        ["scarf"] = new([
            ".OOOOOOO.",
            "ORHWRHRWO",
            "ORDRRDRRO",
            ".OORROOO.",
            "..ORWRO..",
            "..O.O.O.."
        ], Pal(('O', "#3b1018"), ('R', "#d93644"), ('H', "#ff6b78"), ('D', "#9e1c28"), ('W', "#fff6eb")), 4, 13),

        ["flower"] = new([
            "..OOOO..",
            ".OPHHPO.",
            "OPHYHYPO",
            ".OPPPPO.",
            "OGGOOGGO",
            ".OO..OO."
        ], Pal(('O', "#3b1526"), ('P', "#ff7eb3"), ('H', "#ffd0e5"), ('Y', "#ffe066"), ('G', "#4eb849")), 3, 1),

        ["leaf"] = new([
            "...OO...",
            ".OOHHOO.",
            "OHCCHCCO",
            ".OCCDDO.",
            "..ODDO..",
            "...OS...",
            "...OO..."
        ], Pal(('O', "#421d0c"), ('H', "#ffd166"), ('C', "#f77f00"), ('D', "#d62828"), ('S', "#7f4f24")), 3, 0),

        ["crown"] = new([
            "O..OOO..O",
            "OYOHYHOYO",
            "OYBYRYBYO",
            "OYYHYYHYO",
            "ODDDDDDDO",
            ".OOOOOOO."
        ], Pal(('O', "#4a3004"), ('Y', "#ffd43b"), ('H', "#fff6b3"), ('D', "#d99b16"), ('R', "#e63946"), ('B', "#38bdf8")), 2, 0),

        ["party_hat"] = new([
            "...YY...",
            "..OYYO..",
            "..OPPO..",
            ".OPCCPO.",
            ".ORPPYO.",
            "OCPRRPCO",
            "OYYYYYYO",
            ".OOOOOO."
        ], Pal(('O', "#24133d"), ('P', "#9b5de5"), ('C', "#00d4ff"), ('Y', "#ffe44d"), ('R', "#ff5ca8")), 3, -2),

        ["headphones"] = new([
            ".OOOOOO..",
            "OCCCCCCOO",
            "OO....OCO",
            "......OMO",
            ".....OMHO",
            ".....OMCO",
            ".....OMMO",
            "......OOO"
        ], Pal(('O', "#151d26"), ('C', "#5ce1e6"), ('H', "#e0fbff"), ('M', "#2e3d4f")), 3, 3),

        ["bow"] = new([
            ".OO..OO.",
            "OPHOOHPO",
            "OPPRRPPO",
            ".OORROO.",
            "..O..O.."
        ], Pal(('O', "#4a1228"), ('P', "#ff6ea1"), ('H', "#ffc4dc"), ('R', "#d92b6b")), 3, 1),
    };

    // Colorful hand-crafted pixel-art UI icons (rendered crisp with NearestNeighbor)
    public static readonly Dictionary<string, PixelSprite> UiIcons = new()
    {
        ["close"] = new([
            "...........",
            ".HH.....HH.",
            ".HRR...RRH.",
            "..HRR.RRD..",
            "...HRRRD...",
            "....RRD....",
            "...HRRRD...",
            "..HRR.RRD..",
            ".HRR...RRD.",
            ".DD.....DD.",
            "..........."
        ], Pal(('H', "#ffd6d6"), ('R', "#ff6b6b"), ('D', "#d93b3b"))),

        ["mic"] = new([
            "....SSSS....",
            "...SWWWBS...",
            "...SWSBBS...",
            "...SWBBBB...",
            "...SRRRRS...",
            ".M..SSSS..M.",
            ".M........M.",
            "..MM....MM..",
            "...MMMMMM...",
            ".....MM.....",
            "...MMMMMM...",
            "............"
        ], Pal(('W', "#ffffff"), ('S', "#e2f0fa"), ('B', "#7ec8ff"), ('R', "#ff5e6c"), ('M', "#b4c9d9"))),

        ["chat"] = new([
            "............",
            "..LLLLLLLLL.",
            ".LGGGGGGGGGL",
            ".LGWGGWGGWGL",
            ".LGGGGGGGGGL",
            ".LDDDDDDDDDL",
            "..DDGGGGDDD.",
            "..DG........",
            ".DD.........",
            "............"
        ], Pal(('L', "#e4f58c"), ('G', "#a8d444"), ('D', "#719929"), ('W', "#1c2912"))),

        ["settings"] = new([
            ".....HH.....",
            "..H..HH..H..",
            ".HSSSHHSSSH.",
            "..SSYYYYSS..",
            "..SYHYYHYS..",
            "HHHYH..HYHHH",
            "SSSYD..DYSSS",
            "..SYDYYDYS..",
            "..SSYYYYSS..",
            ".DSSSDDSSSD.",
            "..D..DD..D..",
            ".....DD....."
        ], Pal(('H', "#edf6fc"), ('S', "#a9bfd1"), ('D', "#73899e"), ('Y', "#ffd43b"))),

        ["eye_off"] = new([
            "............",
            "...OOOOOO...",
            ".OOWWWWWWOO.",
            "OWWWIBWIWWWO",
            "OWWWIBBIWWWO",
            ".OOWWWWWWOO.",
            "...OOOOOO...",
            "............"
        ], Pal(('O', "#8ba380"), ('W', "#dce6d4"), ('I', "#556e48"), ('B', "#161f10"))),

        ["eye_on"] = new([
            "............",
            "...OOOOOO...",
            ".OOWWWWWWOO.",
            "OWWWIBWIWWWO",
            "OWWWIBBIWWWO",
            ".OOWWWWWWOO.",
            "...OOOOOO...",
            "............"
        ], Pal(('O', "#ffd43b"), ('W', "#fffce6"), ('I', "#f59e0b"), ('B', "#2b1900"))),
    };

    public static BitmapSource RenderUiIcon(string key)
    {
        var sp = UiIcons[key];
        int h = sp.Grid.Length;
        int w = sp.Grid[0].Length;
        var buf = new byte[w * h * 4];
        for (int r = 0; r < h; r++)
        {
            var row = sp.Grid[r];
            for (int c = 0; c < w; c++)
            {
                char ch = row[c];
                if (ch is '.' or ' ') continue;
                if (!sp.Palette.TryGetValue(ch, out var col)) continue;
                int idx = (r * w + c) * 4;
                buf[idx] = col.B;
                buf[idx + 1] = col.G;
                buf[idx + 2] = col.R;
                buf[idx + 3] = col.A;
            }
        }
        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), buf, w * 4, 0);
        wb.Freeze();
        return wb;
    }
}
