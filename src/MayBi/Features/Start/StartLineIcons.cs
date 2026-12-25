using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace MayBi;

// Start's artwork, drawn directly as contours: the old PNG masks retained their noisy
// double edges at small sizes. The filled set is Fluent UI System Icons (MIT, see
// licenses/FLUENT-ICONS-LICENSE.txt) on a 20-DIP canvas; the line set uses 24.
internal static class StartLineIcons
{
    private const double StrokeWidth=1.65;
    private static readonly Dictionary<string,string> paths=new(StringComparer.Ordinal)
    {
        ["audio"]="M4,9 H8 L13,5 V19 L8,15 H4 Z M17,8 Q21,12 17,16 M20,5 Q26,12 20,19",
        ["brand"]="M3,18 L12,5 Q13.5,3 15,4.5 Q16.5,6 15,8 L6,21 Q4.5,23 3,21.5 Q1.5,20 3,18 Z M10,18 L19,5 Q20.5,3 22,4.5 Q23.5,6 22,8 L13,21 Q11.5,23 10,21.5 Q8.5,20 10,18 Z",
        ["calendar"]="M8,3 V7 M16,3 V7 M3,10 H21 M5,5 H19 Q21,5 21,7 V20 Q21,22 19,22 H5 Q3,22 3,20 V7 Q3,5 5,5 Z M7,14 H9 M15,14 H17 M7,18 H9 M15,18 H17",
        ["calls"]="M6,3 L10,8 L7.5,10.5 Q10,15 14,17 L16.5,14.5 L21,18 Q21,21 18,21 C10,21 3,14 3,6 Q3,3 6,3 Z",
        ["clipboard"]="M8,5 H5 Q4,5 4,6 V21 H20 V6 Q20,5 19,5 H16 M8,3 H16 V7 H8 Z M8,12 H16 M8,16 H14",
        ["close"]="M5,5 L19,19 M19,5 L5,19",
        ["download"]="M12,3 V16 M7,11 L12,16 17,11 M4,17 V21 H20 V17",
        ["folder"]="M3,7 H10 L12,9 H21 V20 H3 Z M3,7 V4 H10 L12,6 H21 V9",
        ["grid"]="M5,3 H9 Q11,3 11,5 V9 Q11,11 9,11 H5 Q3,11 3,9 V5 Q3,3 5,3 Z M15,3 H19 Q21,3 21,5 V9 Q21,11 19,11 H15 Q13,11 13,9 V5 Q13,3 15,3 Z M5,13 H9 Q11,13 11,15 V19 Q11,21 9,21 H5 Q3,21 3,19 V15 Q3,13 5,13 Z M15,13 H19 Q21,13 21,15 V19 Q21,21 19,21 H15 Q13,21 13,19 V15 Q13,13 15,13 Z",
        ["home"]="M3,11 L12,3 21,11 M5,9 V21 H10 V15 H14 V21 H19 V9",
        ["messages"]="M5,4 H17 Q19,4 19,6 V13 Q19,15 17,15 H11 L7,18 V15 H5 Q3,15 3,13 V6 Q3,4 5,4 Z M7,8 H15 M7,11 H13 M19,9 H20 Q22,9 22,11 V18 Q22,20 20,20 H18 V23 L14,20 H11",
        ["notes"]="M14,3 H6 Q4,3 4,5 V20 Q4,22 6,22 H18 Q20,22 20,20 V9 Z M14,3 V9 H20 M8,13 H16 M8,17 H16",
        ["phone"]="M8,2 H16 Q18,2 18,4 V20 Q18,22 16,22 H8 Q6,22 6,20 V4 Q6,2 8,2 Z M10,18 H14",
        ["photo-style"]="M5,4 H19 Q21,4 21,6 V18 Q21,20 19,20 H5 Q3,20 3,18 V6 Q3,4 5,4 Z M3,16 L8,11 13,16 17,12 21,16 M15,8 A1.5,1.5 0 1 1 12,8 A1.5,1.5 0 1 1 15,8 M7,23 H17",
        ["photos"]="M5,6 H19 Q21,6 21,8 V20 Q21,22 19,22 H5 Q3,22 3,20 V8 Q3,6 5,6 Z M7,6 V3 H18 M3,17 L8,12 14,18 17,15 21,19 M17,10 H17.01",
        ["pin"]="M9,3 H17 M10,3 L10,9 7,12 V14 H19 V12 L16,9 V3 M13,14 V22",
        ["power"]="M12,2 V12 M6,5 A9,9 0 1 0 18,5",
        ["recent"]="M5,7 A9,9 0 1 1 3,14 M3,3 V8 H8 M12,7 V12 L16,14",
        ["search"]="M10.5,3 A7.5,7.5 0 1 1 10.5,18 A7.5,7.5 0 1 1 10.5,3 M16,16 L21,21",
        ["settings"]="M10,3 H14 L14.5,5.2 L16.3,6.3 L18.4,5.8 L20.4,9.2 L18.8,10.8 V13.2 L20.4,14.8 L18.4,18.2 L16.3,17.7 L14.5,18.8 L14,21 H10 L9.5,18.8 L7.7,17.7 L5.6,18.2 L3.6,14.8 L5.2,13.2 V10.8 L3.6,9.2 L5.6,5.8 L7.7,6.3 L9.5,5.2 Z M15.25,12 A3.25,3.25 0 1 1 8.75,12 A3.25,3.25 0 1 1 15.25,12",
        ["slabs"]="M3,6 H5 M11,6 H21 M3,18 H13 M19,18 H21 M8,3 A3,3 0 1 1 8,9 A3,3 0 1 1 8,3 M16,15 A3,3 0 1 1 16,21 A3,3 0 1 1 16,15",
        ["star"]="M12,2.5 L15,8.5 21.5,9.5 17,14 18,21 12,17.5 6,21 7,14 2.5,9.5 9,8.5 Z",
        ["timer"]="M9,2 H15 M12,2 V5 M12,5 A8,8 0 1 1 12,21 A8,8 0 1 1 12,5 M12,9 V13 L15,15 M18,6 L20,4",
        ["transfer"]="M4,3 H12 L16,7 V10 M12,3 V7 H16 M4,3 V21 H5 M9,13 H22 M18,9 L22,13 18,17 M19,19 H7 M10,16 L7,19 10,22",
        ["trash"]="M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
        ["windows"]="M3,17 V5 Q3,3 5,3 H16 Q18,3 18,5 V7 M3,7 H18 M8,9 H20 Q22,9 22,11 V20 Q22,22 20,22 H8 Q6,22 6,20 V11 Q6,9 8,9 Z M6,13 H22"
    };
    private static readonly Dictionary<string,string> solid=new(StringComparer.Ordinal)
    {
        ["home"]="F1 M11 2.39 a1.5 1.5 0 0 0 -2 0 L3.5 7.33 c-.32 .28 -.5 .69 -.5 1.12 v7.05 c0 .83 .67 1.5 1.5 1.5 h2 c.83 0 1.5 -.67 1.5 -1.5 v-4 c0 -.28 .22 -.5 .5 -.5 h3 c.28 0 .5 .22 .5 .5 v4 c0 .83 .67 1.5 1.5 1.5 h2 c.83 0 1.5 -.67 1.5 -1.5 V8.45 c0 -.43 -.18 -.84 -.5 -1.12 z",
        ["grid"]="F1 M4.5 17 A1.5 1.5 0 0 1 3 15.65 V4.5 c0 -.78 .6 -1.42 1.36 -1.5 H9 c.78 0 1.42 .6 1.5 1.36 v.4 l2.19 -2.27 a1.5 1.5 0 0 1 2 -.14 l.12 .1 2.76 2.72 c.55 .55 .6 1.42 .11 2.02 l-.1 .11 -2.31 2.2 h.23 c.78 0 1.42 .6 1.5 1.36 v4.64 c0 .78 -.6 1.42 -1.36 1.5 H4.5 m5 -6.5 H4 v5 c0 .22 .14 .4 .33 .47 l.08 .02 .09 .01 h5 z m6 0 h-5 V16 h5 a.5 .5 0 0 0 .5 -.4 V11 a.5 .5 0 0 0 -.41 -.5 z m-5 -2.79 V9.5 h1.79 z M9 4.01 H4.5 a.5 .5 0 0 0 -.5 .4 v5.1 h5.5 v-5 a.5 .5 0 0 0 -.33 -.48 l-.08 -.02 z",
        ["folder"]="F1 M2 5.5 A2.5 2.5 0 0 1 4.5 3 h2.48 c.47 0 .91 .18 1.24 .51 L9.5 4.8 7.44 6.85 a.5 .5 0 0 1 -.35 .15 H2 z M2 8 v6.5 A2.5 2.5 0 0 0 4.5 17 h11 a2.5 2.5 0 0 0 2.5 -2.5 v-7 A2.5 2.5 0 0 0 15.5 5 h-4.8 L8.16 7.56 A1.5 1.5 0 0 1 7.09 8 z",
        ["recent"]="F1 M10 4 a6 6 0 1 1 -6 5.78 .75 .75 0 1 0 -1.5 -.06 V10 A7.5 7.5 0 1 0 5 4.41 V3.25 a.75 .75 0 0 0 -1.5 0 v3 c0 .41 .34 .75 .75 .75 h3 a.75 .75 0 0 0 0 -1.5 H6.03 A6 6 0 0 1 10 4 m.5 2.25 a.75 .75 0 0 0 -1.5 0 v4 c0 .41 .34 .75 .75 .75 h3 a.75 .75 0 0 0 0 -1.5 H10.5 z",
        ["star"]="F1 M9.1 2.9 a1 1 0 0 1 1.8 0 l1.93 3.91 4.31 .63 a1 1 0 0 1 .56 1.7 l-3.12 3.05 .73 4.3 a1 1 0 0 1 -1.45 1.05 L10 15.51 l-3.86 2.03 a1 1 0 0 1 -1.45 -1.05 l.74 -4.3 L2.3 9.14 a1 1 0 0 1 .56 -1.7 l4.31 -.63 z",
        ["download"]="F1 M15.24 16.5 a.75 .75 0 0 1 .1 1.5 H4.76 a.75 .75 0 0 1 -.1 -1.5 h10.6 M10 2 c.38 0 .7 .28 .75 .65 v10.3 l2.97 -2.98 c.27 -.26 .68 -.29 .98 -.07 l.08 .07 c.27 .27 .3 .68 .07 .98 l-.07 .08 -4.24 4.25 -.07 .07 -.1 .05 -.03 .03 -.1 .03 -.11 .03 -.07 .01 H10 l-.15 -.01 -.08 -.03 a1 1 0 0 1 -.26 -.14 l-4.29 -4.29 A.75 .75 0 0 1 6.2 9.9 l.08 .07 2.97 2.97 V2.75 c0 -.41 .34 -.75 .75 -.75",
        ["trash"]="F1 M8.5 4 h3 a1.5 1.5 0 0 0 -3 0 m-1 0 a2.5 2.5 0 0 1 5 0 h5 a.5 .5 0 0 1 0 1 h-1.05 l-1.2 10.34 A3 3 0 0 1 12.27 18 H7.73 a3 3 0 0 1 -2.98 -2.66 L3.55 5 H2.5 a.5 .5 0 0 1 0 -1 z M9 8 a.5 .5 0 0 0 -1 0 v6 a.5 .5 0 0 0 1 0 z m2.5 -.5 a.5 .5 0 0 0 -.5 .5 v6 a.5 .5 0 0 0 1 0 V8 a.5 .5 0 0 0 -.5 -.5",
        ["pin"]="F1 M13.33 2.62 a2 2 0 0 0 -3.2 .52 L8.38 6.6 a1.5 1.5 0 0 1 -.78 .72 L4 8.75 a1 1 0 0 0 -.33 1.64 l2.61 2.6 L3 16.3 v.7 h.7 L7 13.72 l2.61 2.6 a1 1 0 0 0 1.64 -.33 l1.43 -3.59 q.22 -.53 .72 -.78 l3.46 -1.73 a2 2 0 0 0 .52 -3.2 z",
        ["settings"]="F1 M1.91 7.38 A8.5 8.5 0 0 1 3.7 4.3 a.5 .5 0 0 1 .54 -.13 l1.92 .68 a1 1 0 0 0 1.32 -.76 l.36 -2 a.5 .5 0 0 1 .4 -.4 9 9 0 0 1 3.55 0 q.32 .08 .38 .4 l.37 2 a1 1 0 0 0 1.32 .76 l1.92 -.68 a.5 .5 0 0 1 .54 .13 8.5 8.5 0 0 1 1.78 3.08 q.08 .31 -.15 .54 l-1.56 1.32 a1 1 0 0 0 0 1.52 l1.56 1.32 a.5 .5 0 0 1 .15 .54 8.5 8.5 0 0 1 -1.78 3.08 .5 .5 0 0 1 -.54 .13 l-1.92 -.68 a1 1 0 0 0 -1.32 .76 l-.37 2 a.5 .5 0 0 1 -.38 .4 8.5 8.5 0 0 1 -3.56 0 .5 .5 0 0 1 -.39 -.4 l-.36 -2 a1 1 0 0 0 -1.32 -.76 l-1.92 .68 a.5 .5 0 0 1 -.54 -.13 8.5 8.5 0 0 1 -1.78 -3.08 .5 .5 0 0 1 .15 -.54 l1.56 -1.32 a1 1 0 0 0 0 -1.52 L2.06 7.92 a.5 .5 0 0 1 -.15 -.54 M8 10 a2 2 0 1 0 4 0 2 2 0 0 0 -4 0",
        ["power"]="F1 M10.75 2.5 a.75 .75 0 0 0 -1.5 0 v6 a.75 .75 0 0 0 1.5 0 z m3 1.5 a.75 .75 0 1 0 -.76 1.3 A6 6 0 1 1 7 5.3 .75 .75 0 1 0 6.25 4 a7.5 7.5 0 1 0 7.5 0",
        ["search"]="F1 M13.54 14.6 a6.5 6.5 0 1 1 1.06 -1.06 l3.43 3.43 a.75 .75 0 0 1 -.98 1.13 l-.08 -.07 z m.96 -5.1 a5 5 0 1 0 -10 0 5 5 0 0 0 10 0",
        ["notes"]="F1 M14 3 a3 3 0 0 1 3 2.82 V10 h-4.18 a3 3 0 0 0 -2.81 2.82 L10 13 v4 H6 a3 3 0 0 1 -3 -2.82 V6 a3 3 0 0 1 2.82 -3 H14 m2.9 8 a2 2 0 0 1 -.36 .65 l-.13 .14 -4.62 4.62 a2 2 0 0 1 -.79 .5 v-4.06 a2 2 0 0 1 1.84 -1.84 L13 11 z",
        ["timer"]="F1 M7 2.5 c0 -.28 .22 -.5 .5 -.5 h4 a.5 .5 0 0 1 0 1 h-4 a.5 .5 0 0 1 -.5 -.5 m7.45 1.43 c.2 -.2 .51 -.2 .7 0 l1.42 1.41 a.5 .5 0 1 1 -.7 .71 l-1.42 -1.41 a.5 .5 0 0 1 0 -.71 M16.5 11 a7 7 0 1 1 -14 0 7 7 0 0 1 14 0 M9 6.5 v5 a.5 .5 0 0 0 1 0 v-5 a.5 .5 0 0 0 -1 0",
        ["clipboard"]="F1 M7.09 3 c.2 -.58 .76 -1 1.41 -1 h3 c.65 0 1.2 .42 1.41 1 h1.59 c.83 0 1.5 .67 1.5 1.5 v12 c0 .83 -.67 1.5 -1.5 1.5 h-9 A1.5 1.5 0 0 1 4 16.5 v-12 C4 3.67 4.67 3 5.5 3 z M8.5 3 a.5 .5 0 0 0 0 1 h3 a.5 .5 0 0 0 0 -1 z",
        ["close"]="F1 m3.9 4.05 .07 -.08 a.75 .75 0 0 1 .98 -.07 l.08 .07 L10 8.94 l4.97 -4.97 a.75 .75 0 0 1 .98 -.07 l.08 .07 c.27 .27 .3 .68 .07 .98 l-.07 .08 L11.06 10 l4.97 4.97 c.27 .27 .3 .68 .07 .98 l-.07 .08 a.75 .75 0 0 1 -.98 .07 l-.08 -.07 L10 11.06 l-4.97 4.97 a.75 .75 0 0 1 -.98 .07 l-.08 -.07 a.75 .75 0 0 1 -.07 -.98 l.07 -.08 L8.94 10 3.97 5.03 a.75 .75 0 0 1 -.07 -.98 l.07 -.08 z",
        ["restart"]="F1 M4 10 a6 6 0 0 1 9.97 -4.5 h-1.22 a.75 .75 0 0 0 0 1.5 h3 c.41 0 .75 -.34 .75 -.75 v-3 a.75 .75 0 0 0 -1.5 0 v1.16 a7.5 7.5 0 1 0 2.5 5.31 .75 .75 0 0 0 -1.5 .06 V10 a6 6 0 0 1 -12 0",
        ["sleep"]="F1 M16.36 14 a7.98 7.98 0 0 1 -13.48 .54 .6 .6 0 0 1 .29 -.9 c3 -1.08 4.61 -2.33 5.55 -4.11 .98 -1.88 1.24 -3.94 .55 -6.76 a.6 .6 0 0 1 .61 -.73 A7.98 7.98 0 0 1 16.36 14",
        ["lock"]="F1 M10 1 a4 4 0 0 1 4 4 v2.05 a2.5 2.5 0 0 1 2 2.45 v6 a2.5 2.5 0 0 1 -2.5 2.5 h-7 A2.5 2.5 0 0 1 4 15.5 v-6 c0 -1.2 .86 -2.22 2 -2.45 V5 a4 4 0 0 1 4 -4 m0 10.5 a1 1 0 1 0 0 2 1 1 0 0 0 0 -2 M10 2 a3 3 0 0 0 -3 3 v2 h6 V5 a3 3 0 0 0 -3 -3",
        ["sign-out"]="F1 M11 3.5 a.5 .5 0 0 0 -.58 -.5 l-7 1.08 a.5 .5 0 0 0 -.42 .49 v10.86 c0 .25 .18 .46 .42 .5 l7 1.07 a.5 .5 0 0 0 .58 -.5 V10 h5.17 l-1 .87 a.5 .5 0 0 0 .66 .76 l2 -1.75 a.5 .5 0 0 0 0 -.76 l-2 -1.75 a.5 .5 0 1 0 -.65 .76 l1 .87 H11 z m-2.5 7.75 a.75 .75 0 1 1 0 -1.5 .75 .75 0 0 1 0 1.5 m4 4.75 H12 v-5 h1 v4.5 a.5 .5 0 0 1 -.5 .5 M12 8 V4 h.5 c.28 0 .5 .22 .5 .5 V8 z",
        ["hibernate"]="F1 M3 5 c0 -1.1 .9 -2 2 -2 h1 v3.5 C6 7.33 6.67 8 7.5 8 h4 c.83 0 1.5 -.67 1.5 -1.5 V3 h.38 a2 2 0 0 1 1.41 .59 l1.62 1.62 A2 2 0 0 1 17 6.62 V15 a2 2 0 0 1 -2 2 v-5.5 c0 -.83 -.67 -1.5 -1.5 -1.5 h-7 c-.83 0 -1.5 .67 -1.5 1.5 V17 a2 2 0 0 1 -2 -2 z m9 -2 H7 v3.5 c0 .28 .22 .5 .5 .5 h4 a.5 .5 0 0 0 .5 -.5 z m2 8.5 V17 H6 v-5.5 c0 -.28 .22 -.5 .5 -.5 h7 c.28 0 .5 .22 .5 .5",
        ["open"]="F1 M6.25 4.5 c-.97 0 -1.75 .78 -1.75 1.75 v7.5 c0 .97 .78 1.75 1.75 1.75 h7.5 c.97 0 1.75 -.78 1.75 -1.75 v-2 a.75 .75 0 0 1 1.5 0 v2 c0 1.8 -1.46 3.25 -3.25 3.25 h-7.5 A3.25 3.25 0 0 1 3 13.75 v-7.5 C3 4.45 4.46 3 6.25 3 h2 a.75 .75 0 0 1 0 1.5 z m4.25 -.75 c0 -.41 .34 -.75 .75 -.75 h5 c.41 0 .75 .34 .75 .75 v5 a.75 .75 0 0 1 -1.5 0 V5.56 l-3.72 3.72 a.75 .75 0 1 1 -1.06 -1.06 l3.72 -3.72 h-3.19 a.75 .75 0 0 1 -.75 -.75",
        ["remind"]="F1 M7.76 3.37 A3.16 3.16 0 0 0 2 5.19 c0 1.08 .53 2.03 1.35 2.61 a7 7 0 0 0 1.36 6.78 l-1.56 1.57 a.5 .5 0 0 0 .7 .7 l1.57 -1.56 a7 7 0 0 0 9.16 0 l1.57 1.56 a.5 .5 0 0 0 .7 -.7 l-1.56 -1.57 a7 7 0 0 0 1.35 -6.8 3.17 3.17 0 1 0 -4.41 -4.42 7 7 0 0 0 -4.47 0 M5.16 3 c.66 0 1.25 .3 1.65 .77 a7 7 0 0 0 -3.06 3.07 A2.2 2.2 0 0 1 5.17 3 m8.02 .76 A2.16 2.16 0 0 1 17 5.18 c0 .66 -.3 1.25 -.76 1.65 a7 7 0 0 0 -3.06 -3.07 M9.5 6 c.28 0 .5 .22 .5 .5 V10 h2.5 a.5 .5 0 0 1 0 1 h-3 a.5 .5 0 0 1 -.5 -.5 v-4 c0 -.28 .22 -.5 .5 -.5",
        ["document"]="F1 M10 2 v4.5 c0 .83 .67 1.5 1.5 1.5 H16 v8.5 c0 .83 -.67 1.5 -1.5 1.5 h-9 A1.5 1.5 0 0 1 4 16.5 v-13 C4 2.67 4.67 2 5.5 2 z m1 .25 V6.5 c0 .28 .22 .5 .5 .5 h4.25 z",
        ["picture"]="F1 M6 3 a3 3 0 0 0 -3 3 v8 q.01 .99 .56 1.74 l5.39 -5.3 a1.5 1.5 0 0 1 2.1 0 l5.4 5.3 c.34 -.49 .55 -1.1 .55 -1.74 V6 a3 3 0 0 0 -3 -3 z m0 14 q-.99 -.01 -1.73 -.55 l5.38 -5.3 c.2 -.2 .5 -.2 .7 0 l5.38 5.3 q-.75 .54 -1.73 .55 z m6.5 -8.25 a1.25 1.25 0 1 1 0 -2.5 1.25 1.25 0 0 1 0 2.5",
        ["music"]="F1 M15.99 3.02 a1 1 0 0 0 -1.29 -.8 l-7 2.2 a1 1 0 0 0 -.7 .95 v8.13 q-.64 -.48 -1.5 -.5 A2.5 2.5 0 1 0 8 15.5 V8.37 l7 -2.19 v5.32 q-.64 -.48 -1.5 -.5 a2.5 2.5 0 1 0 2.5 2.5 V3.18 z",
        ["video"]="F1 M2 7 a3 3 0 0 1 3 -3 h5 a3 3 0 0 1 3 3 v6 a3 3 0 0 1 -3 3 H5 a3 3 0 0 1 -3 -3 z m14.04 7.78 L14 13.37 V6.63 l2.04 -1.4 c.83 -.58 1.96 .01 1.96 1.02 v7.5 c0 1 -1.13 1.6 -1.96 1.03",
        ["archive"]="F1 M2 4.25 C2 3.56 2.56 3 3.25 3 h13.5 c.69 0 1.25 .56 1.25 1.25 v1.5 C18 6.44 17.44 7 16.75 7 H3.25 C2.56 7 2 6.44 2 5.75 z M3 8 h14 v6 a3 3 0 0 1 -3 3 H6 a3 3 0 0 1 -3 -3 z m5.5 2 a.5 .5 0 0 0 0 1 h3 a.5 .5 0 0 0 0 -1 z"
    };
    private static readonly Dictionary<string,Geometry> geometries=new(StringComparer.Ordinal);
    private static Geometry GeometryFor(string name)
    {
        if(geometries.TryGetValue(name,out var geometry))return geometry;
        geometry=Geometry.Parse(solid.TryGetValue(name,out var filled)?filled:paths[name]);geometry.Freeze();geometries.Add(name,geometry);return geometry;
    }
    private static Pen Outline(Brush ink)=>new(ink,StrokeWidth){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round,LineJoin=PenLineJoin.Round};

    // Keep Border.Background as the ink contract used by theme and rail selection.
    // Rendering directly also avoids an intermediate opacity-mask bitmap.
    private sealed class LineIcon(Geometry geometry,bool filled):Border
    {
        protected override void OnRender(DrawingContext drawing)
        {
            if(Background==null)return;
            double canvas=filled?20:24,scale=Math.Min(ActualWidth,ActualHeight)/canvas;
            if(scale<=0)return;
            drawing.PushTransform(new MatrixTransform(scale,0,0,scale,(ActualWidth-canvas*scale)/2,(ActualHeight-canvas*scale)/2));
            if(filled)drawing.DrawGeometry(Background,null,geometry);else drawing.DrawGeometry(null,Outline(Background),geometry);
            drawing.Pop();
        }
    }
    internal static FrameworkElement Create(string name,double size,Brush? ink=null)
    {
        bool filled=solid.ContainsKey(name);
        if(!filled&&!paths.ContainsKey(name))return Icons.Create(name,size,ink??MayFinderAppearance.Ink);
        var icon=new LineIcon(GeometryFor(name),filled){Width=size,Height=size,Background=ink??MayFinderAppearance.Ink,IsHitTestVisible=false,Tag="StartLineIcon",UseLayoutRounding=true};
        MayFinderAppearance.Preserve(icon);return icon;
    }
    // Artwork on a coloured tile keeps its own ink when the theme changes.
    internal static FrameworkElement Fixed(string name,double size,Brush ink)
    {
        var icon=Create(name,size,ink);icon.Tag=null;icon.HorizontalAlignment=HorizontalAlignment.Center;icon.VerticalAlignment=VerticalAlignment.Center;return icon;
    }
    internal static void Apply(FrameworkElement root,MayFinderAppearance.Palette palette)
    {
        var seen=new HashSet<DependencyObject>();
        void Visit(DependencyObject item)
        {
            if(!seen.Add(item))return;
            if(item is Border {Tag:"StartLineIcon"} icon)icon.Background=palette.Ink;
            if(item is Visual)for(int i=0;i<VisualTreeHelper.GetChildrenCount(item);i++)Visit(VisualTreeHelper.GetChild(item,i));
            foreach(var child in LogicalTreeHelper.GetChildren(item))if(child is DependencyObject next)Visit(next);
        }
        Visit(root);
    }
    internal static Button Button(string name,string label,Action action,MayFinderAppearance.Palette palette,double size=29)
    {
        var button=UI.CaptionButton(label,action);button.Content=Create(name,19,palette.Ink);
        button.Width=button.Height=size;button.MinHeight=0;button.Padding=new(4);button.Margin=new(0);
        button.Background=Brushes.Transparent;button.Tag=new CornerRadius(7);button.ToolTip=Localization.Text(label);
        return button;
    }
    internal static string Tool(string kind)=>kind;
}
