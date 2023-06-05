//
// System.Drawing.Color.cs
//
// Author:
// Dennis Hayes (dennish@raytek.com)
// Ben Houston  (ben@exocortex.org)
//
// (C) 2002 Dennis Hayes
// Copyright (C) 2004,2006 Novell, Inc (http://www.novell.com)
//
// Permission is hereby granted, free of charge, to any person obtaining
// a copy of this software and associated documentation files (the
// "Software"), to deal in the Software without restriction, including
// without limitation the rights to use, copy, modify, merge, publish,
// distribute, sublicense, and/or sell copies of the Software, and to
// permit persons to whom the Software is furnished to do so, subject to
// the following conditions:
// 
// The above copyright notice and this permission notice shall be
// included in all copies or substantial portions of the Software.
// 
// THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND,
// EXPRESS OR IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF
// MERCHANTABILITY, FITNESS FOR A PARTICULAR PURPOSE AND
// NONINFRINGEMENT. IN NO EVENT SHALL THE AUTHORS OR COPYRIGHT HOLDERS BE
// LIABLE FOR ANY CLAIM, DAMAGES OR OTHER LIABILITY, WHETHER IN AN ACTION
// OF CONTRACT, TORT OR OTHERWISE, ARISING FROM, OUT OF OR IN CONNECTION
// WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE SOFTWARE.
//

namespace BugseePlugin.Internals
{
    /// <summary>
    /// Enumeration of known colors (named colors)
    /// </summary>
    public enum KnownColor
    {
        /// <summary>
        /// ActiveBorder color
        /// </summary>
        ActiveBorder = 1,
        /// <summary>
        /// ActiveCaption color
        /// </summary>
        ActiveCaption = 2,
        /// <summary>
        /// ActiveCaptionText color
        /// </summary>
        ActiveCaptionText = 3,
        /// <summary>
        /// AppWorkspace color
        /// </summary>
        AppWorkspace = 4,
        /// <summary>
        /// Control color
        /// </summary>
        Control = 5,
        /// <summary>
        /// ControlDark color
        /// </summary>
        ControlDark = 6,
        /// <summary>
        /// ControlDarkDark color
        /// </summary>
        ControlDarkDark = 7,
        /// <summary>
        /// ControlLight color
        /// </summary>
        ControlLight = 8,
        /// <summary>
        /// ControlLightLight color
        /// </summary>
        ControlLightLight = 9,
        /// <summary>
        /// ControlText color
        /// </summary>
        ControlText = 10,
        /// <summary>
        /// Desktop color
        /// </summary>
        Desktop = 11,
        /// <summary>
        /// GrayText color
        /// </summary>
        GrayText = 12,
        /// <summary>
        /// Highlight color
        /// </summary>
        Highlight = 13,
        /// <summary>
        /// HighlightText color
        /// </summary>
        HighlightText = 14,
        /// <summary>
        /// HotTrack color
        /// </summary>
        HotTrack = 15,
        /// <summary>
        /// InactiveBorder color
        /// </summary>
        InactiveBorder = 16,
        /// <summary>
        /// InactiveCaption color
        /// </summary>
        InactiveCaption = 17,
        /// <summary>
        /// InactiveCaptionText color
        /// </summary>
        InactiveCaptionText = 18,
        /// <summary>
        /// Info color
        /// </summary>
        Info = 19,
        /// <summary>
        /// InfoText color
        /// </summary>
        InfoText = 20,
        /// <summary>
        /// Menu color
        /// </summary>
        Menu = 21,
        /// <summary>
        /// MenuText color
        /// </summary>
        MenuText = 22,
        /// <summary>
        /// ScrollBar color
        /// </summary>
        ScrollBar = 23,
        /// <summary>
        /// Window color
        /// </summary>
        Window = 24,
        /// <summary>
        /// WindowFrame color
        /// </summary>
        WindowFrame = 25,
        /// <summary>
        /// WindowText color
        /// </summary>
        WindowText = 26,
        /// <summary>
        /// Transparent color
        /// </summary>
        Transparent = 27,
        /// <summary>
        /// AliceBlue color
        /// </summary>
        AliceBlue = 28,
        /// <summary>
        /// AntiqueWhite color
        /// </summary>
        AntiqueWhite = 29,
        /// <summary>
        /// Aqua color
        /// </summary>
        Aqua = 30,
        /// <summary>
        /// Aquamarine color
        /// </summary>
        Aquamarine = 31,
        /// <summary>
        /// Azure color
        /// </summary>
        Azure = 32,
        /// <summary>
        /// Beige color
        /// </summary>
        Beige = 33,
        /// <summary>
        /// Bisque color
        /// </summary>
        Bisque = 34,
        /// <summary>
        /// Black color
        /// </summary>
        Black = 35,
        /// <summary>
        /// BlanchedAlmond color
        /// </summary>
        BlanchedAlmond = 36,
        /// <summary>
        /// Blue color
        /// </summary>
        Blue = 37,
        /// <summary>
        /// BlueViolet color
        /// </summary>
        BlueViolet = 38,
        /// <summary>
        /// Brown color
        /// </summary>
        Brown = 39,
        /// <summary>
        /// BurlyWood color
        /// </summary>
        BurlyWood = 40,
        /// <summary>
        /// CadetBlue color
        /// </summary>
        CadetBlue = 41,
        /// <summary>
        /// Chartreuse color
        /// </summary>
        Chartreuse = 42,
        /// <summary>
        /// Chocolate color
        /// </summary>
        Chocolate = 43,
        /// <summary>
        /// Coral color
        /// </summary>
        Coral = 44,
        /// <summary>
        /// CornflowerBlue color
        /// </summary>
        CornflowerBlue = 45,
        /// <summary>
        /// Cornsilk color
        /// </summary>
        Cornsilk = 46,
        /// <summary>
        /// Crimson color
        /// </summary>
        Crimson = 47,
        /// <summary>
        /// Cyan color
        /// </summary>
        Cyan = 48,
        /// <summary>
        /// DarkBlue color
        /// </summary>
        DarkBlue = 49,
        /// <summary>
        /// DarkCyan color
        /// </summary>
        DarkCyan = 50,
        /// <summary>
        /// DarkGoldenrod color
        /// </summary>
        DarkGoldenrod = 51,
        /// <summary>
        /// DarkGray color
        /// </summary>
        DarkGray = 52,
        /// <summary>
        /// DarkGreen color
        /// </summary>
        DarkGreen = 53,
        /// <summary>
        /// DarkKhaki color
        /// </summary>
        DarkKhaki = 54,
        /// <summary>
        /// DarkMagenta color
        /// </summary>
        DarkMagenta = 55,
        /// <summary>
        /// DarkOliveGreen color
        /// </summary>
        DarkOliveGreen = 56,
        /// <summary>
        /// DarkOrange color
        /// </summary>
        DarkOrange = 57,
        /// <summary>
        /// DarkOrchid color
        /// </summary>
        DarkOrchid = 58,
        /// <summary>
        /// DarkRed color
        /// </summary>
        DarkRed = 59,
        /// <summary>
        /// DarkSalmon color
        /// </summary>
        DarkSalmon = 60,
        /// <summary>
        /// DarkSeaGreen color
        /// </summary>
        DarkSeaGreen = 61,
        /// <summary>
        /// DarkSlateBlue color
        /// </summary>
        DarkSlateBlue = 62,
        /// <summary>
        /// DarkSlateGray color
        /// </summary>
        DarkSlateGray = 63,
        /// <summary>
        /// DarkTurquoise color
        /// </summary>
        DarkTurquoise = 64,
        /// <summary>
        /// DarkViolet color
        /// </summary>
        DarkViolet = 65,
        /// <summary>
        /// DeepPink color
        /// </summary>
        DeepPink = 66,
        /// <summary>
        /// DeepSkyBlue color
        /// </summary>
        DeepSkyBlue = 67,
        /// <summary>
        /// DimGray color
        /// </summary>
        DimGray = 68,
        /// <summary>
        /// DodgerBlue color
        /// </summary>
        DodgerBlue = 69,
        /// <summary>
        /// Firebrick color
        /// </summary>
        Firebrick = 70,
        /// <summary>
        /// FloralWhite color
        /// </summary>
        FloralWhite = 71,
        /// <summary>
        /// ForestGreen color
        /// </summary>
        ForestGreen = 72,
        /// <summary>
        /// Fuchsia color
        /// </summary>
        Fuchsia = 73,
        /// <summary>
        /// Gainsboro color
        /// </summary>
        Gainsboro = 74,
        /// <summary>
        /// GhostWhite color
        /// </summary>
        GhostWhite = 75,
        /// <summary>
        /// Gold color
        /// </summary>
        Gold = 76,
        /// <summary>
        /// Goldenrod color
        /// </summary>
        Goldenrod = 77,
        /// <summary>
        /// Gray color
        /// </summary>
        Gray = 78,
        /// <summary>
        /// Green color
        /// </summary>
        Green = 79,
        /// <summary>
        /// GreenYellow color
        /// </summary>
        GreenYellow = 80,
        /// <summary>
        /// Honeydew color
        /// </summary>
        Honeydew = 81,
        /// <summary>
        /// HotPink color
        /// </summary>
        HotPink = 82,
        /// <summary>
        /// IndianRed color
        /// </summary>
        IndianRed = 83,
        /// <summary>
        /// Indigo color
        /// </summary>
        Indigo = 84,
        /// <summary>
        /// Ivory color
        /// </summary>
        Ivory = 85,
        /// <summary>
        /// Khaki color
        /// </summary>
        Khaki = 86,
        /// <summary>
        /// Lavender color
        /// </summary>
        Lavender = 87,
        /// <summary>
        /// LavenderBlush color
        /// </summary>
        LavenderBlush = 88,
        /// <summary>
        /// LawnGreen color
        /// </summary>
        LawnGreen = 89,
        /// <summary>
        /// LemonChiffon color
        /// </summary>
        LemonChiffon = 90,
        /// <summary>
        /// LightBlue color
        /// </summary>
        LightBlue = 91,
        /// <summary>
        /// LightCoral color
        /// </summary>
        LightCoral = 92,
        /// <summary>
        /// LightCyan color
        /// </summary>
        LightCyan = 93,
        /// <summary>
        /// LightGoldenrodYellow color
        /// </summary>
        LightGoldenrodYellow = 94,
        /// <summary>
        /// LightGray color
        /// </summary>
        LightGray = 95,
        /// <summary>
        /// LightGreen color
        /// </summary>
        LightGreen = 96,
        /// <summary>
        /// LightPink color
        /// </summary>
        LightPink = 97,
        /// <summary>
        /// LightSalmon color
        /// </summary>
        LightSalmon = 98,
        /// <summary>
        /// LightSeaGreen color
        /// </summary>
        LightSeaGreen = 99,
        /// <summary>
        /// LightSkyBlue color
        /// </summary>
        LightSkyBlue = 100,
        /// <summary>
        /// LightSlateGray color
        /// </summary>
        LightSlateGray = 101,
        /// <summary>
        /// LightSteelBlue color
        /// </summary>
        LightSteelBlue = 102,
        /// <summary>
        /// LightYellow color
        /// </summary>
        LightYellow = 103,
        /// <summary>
        /// Lime color
        /// </summary>
        Lime = 104,
        /// <summary>
        /// LimeGreen color
        /// </summary>
        LimeGreen = 105,
        /// <summary>
        /// Linen color
        /// </summary>
        Linen = 106,
        /// <summary>
        /// Magenta color
        /// </summary>
        Magenta = 107,
        /// <summary>
        /// Maroon color
        /// </summary>
        Maroon = 108,
        /// <summary>
        /// MediumAquamarine color
        /// </summary>
        MediumAquamarine = 109,
        /// <summary>
        /// MediumBlue color
        /// </summary>
        MediumBlue = 110,
        /// <summary>
        /// MediumOrchid color
        /// </summary>
        MediumOrchid = 111,
        /// <summary>
        /// MediumPurple color
        /// </summary>
        MediumPurple = 112,
        /// <summary>
        /// MediumSeaGreen color
        /// </summary>
        MediumSeaGreen = 113,
        /// <summary>
        /// MediumSlateBlue color
        /// </summary>
        MediumSlateBlue = 114,
        /// <summary>
        /// MediumSpringGreen color
        /// </summary>
        MediumSpringGreen = 115,
        /// <summary>
        /// MediumTurquoise color
        /// </summary>
        MediumTurquoise = 116,
        /// <summary>
        /// MediumVioletRed color
        /// </summary>
        MediumVioletRed = 117,
        /// <summary>
        /// MidnightBlue color
        /// </summary>
        MidnightBlue = 118,
        /// <summary>
        /// MintCream color
        /// </summary>
        MintCream = 119,
        /// <summary>
        /// MistyRose color
        /// </summary>
        MistyRose = 120,
        /// <summary>
        /// Moccasin color
        /// </summary>
        Moccasin = 121,
        /// <summary>
        /// NavajoWhite color
        /// </summary>
        NavajoWhite = 122,
        /// <summary>
        /// Navy color
        /// </summary>
        Navy = 123,
        /// <summary>
        /// OldLace color
        /// </summary>
        OldLace = 124,
        /// <summary>
        /// Olive color
        /// </summary>
        Olive = 125,
        /// <summary>
        /// OliveDrab color
        /// </summary>
        OliveDrab = 126,
        /// <summary>
        /// Orange color
        /// </summary>
        Orange = 127,
        /// <summary>
        /// OrangeRed color
        /// </summary>
        OrangeRed = 128,
        /// <summary>
        /// Orchid color
        /// </summary>
        Orchid = 129,
        /// <summary>
        /// PaleGoldenrod color
        /// </summary>
        PaleGoldenrod = 130,
        /// <summary>
        /// PaleGreen color
        /// </summary>
        PaleGreen = 131,
        /// <summary>
        /// PaleTurquoise color
        /// </summary>
        PaleTurquoise = 132,
        /// <summary>
        /// PaleVioletRed color
        /// </summary>
        PaleVioletRed = 133,
        /// <summary>
        /// PapayaWhip color
        /// </summary>
        PapayaWhip = 134,
        /// <summary>
        /// PeachPuff color
        /// </summary>
        PeachPuff = 135,
        /// <summary>
        /// Peru color
        /// </summary>
        Peru = 136,
        /// <summary>
        /// Pink color
        /// </summary>
        Pink = 137,
        /// <summary>
        /// Plum color
        /// </summary>
        Plum = 138,
        /// <summary>
        /// PowderBlue color
        /// </summary>
        PowderBlue = 139,
        /// <summary>
        /// Purple color
        /// </summary>
        Purple = 140,
        /// <summary>
        /// Red color
        /// </summary>
        Red = 141,
        /// <summary>
        /// RosyBrown color
        /// </summary>
        RosyBrown = 142,
        /// <summary>
        /// RoyalBlue color
        /// </summary>
        RoyalBlue = 143,
        /// <summary>
        /// SaddleBrown color
        /// </summary>
        SaddleBrown = 144,
        /// <summary>
        /// Salmon color
        /// </summary>
        Salmon = 145,
        /// <summary>
        /// SandyBrown color
        /// </summary>
        SandyBrown = 146,
        /// <summary>
        /// SeaGreen color
        /// </summary>
        SeaGreen = 147,
        /// <summary>
        /// SeaShell color
        /// </summary>
        SeaShell = 148,
        /// <summary>
        /// Sienna color
        /// </summary>
        Sienna = 149,
        /// <summary>
        /// Silver color
        /// </summary>
        Silver = 150,
        /// <summary>
        /// SkyBlue color
        /// </summary>
        SkyBlue = 151,
        /// <summary>
        /// SlateBlue color
        /// </summary>
        SlateBlue = 152,
        /// <summary>
        /// SlateGray color
        /// </summary>
        SlateGray = 153,
        /// <summary>
        /// Snow color
        /// </summary>
        Snow = 154,
        /// <summary>
        /// SpringGreen color
        /// </summary>
        SpringGreen = 155,
        /// <summary>
        /// SteelBlue color
        /// </summary>
        SteelBlue = 156,
        /// <summary>
        /// Tan color
        /// </summary>
        Tan = 157,
        /// <summary>
        /// Teal color
        /// </summary>
        Teal = 158,
        /// <summary>
        /// Thistle color
        /// </summary>
        Thistle = 159,
        /// <summary>
        /// Tomato color
        /// </summary>
        Tomato = 160,
        /// <summary>
        /// Turquoise color
        /// </summary>
        Turquoise = 161,
        /// <summary>
        /// Violet color
        /// </summary>
        Violet = 162,
        /// <summary>
        /// Wheat color
        /// </summary>
        Wheat = 163,
        /// <summary>
        /// White color
        /// </summary>
        White = 164,
        /// <summary>
        /// WhiteSmoke color
        /// </summary>
        WhiteSmoke = 165,
        /// <summary>
        /// Yellow color
        /// </summary>
        Yellow = 166,
        /// <summary>
        /// YellowGreen color
        /// </summary>
        YellowGreen = 167,
        /// <summary>
        /// ButtonFace color
        /// </summary>
        ButtonFace = 168,
        /// <summary>
        /// ButtonHighlight color
        /// </summary>
        ButtonHighlight = 169,
        /// <summary>
        /// ButtonShadow color
        /// </summary>
        ButtonShadow = 170,
        /// <summary>
        /// GradientActiveCaption color
        /// </summary>
        GradientActiveCaption = 171,
        /// <summary>
        /// GradientInactiveCaption color
        /// </summary>
        GradientInactiveCaption = 172,
        /// <summary>
        /// MenuBar color
        /// </summary>
        MenuBar = 173,
        /// <summary>
        /// MenuHighlight color
        /// </summary>
        MenuHighlight = 174
    }
}