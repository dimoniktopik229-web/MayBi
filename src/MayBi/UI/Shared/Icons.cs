using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace MayBi;

internal static class Icons
{
    private static readonly Dictionary<string,string> Paths=new()
    {
        ["mixer"]="M3,2 L5,2 5,8 3,8 Z M3,14 L5,14 5,22 3,22 Z M1,8 L7,8 7,14 1,14 Z M11,2 L13,2 13,13 11,13 Z M11,19 L13,19 13,22 11,22 Z M9,13 L15,13 15,19 9,19 Z M19,2 L21,2 21,6 19,6 Z M19,12 L21,12 21,22 19,22 Z M17,6 L23,6 23,12 17,12 Z",
        ["search"]="M10,2 A8,8 0 1 0 10,18 A8,8 0 1 0 10,2 Z M16,16 L22,22 23,21 17,15 Z",
        ["copy"]="M8,7 L21,7 21,22 8,22 Z M3,2 L16,2 16,5 6,5 6,17 3,17 Z",
        ["stop-filled"]="M6,6 H18 V18 H6 Z",
        ["play"]="M7,4 L20,12 7,20 Z",
        ["chevron"]="M4,7 L12,15 20,7 22,9 12,19 2,9 Z",
        ["output"]="M2,3 H22 V17 H2 Z M5,6 V14 H19 V6 Z M12,16 L18,22 H6 Z",
        ["pause"]="M6,4 L10,4 10,20 6,20 Z M14,4 L18,4 18,20 14,20 Z",
        ["next"]="M3,5 L13,12 3,19 Z M13,5 L22,12 13,19 Z",
        ["previous"]="M21,5 L11,12 21,19 Z M11,5 L2,12 11,19 Z",
        ["volume"]="M3,9 L7,9 12,5 12,19 7,15 3,15 Z M16,7 Q22,12 16,17 L15,15 Q19,12 15,9 Z",
        ["muted"]="M3,9 L7,9 12,5 12,19 7,15 3,15 Z M16,8 L19,11 22,8 23,9 20,12 23,15 22,16 19,13 16,16 15,15 18,12 15,9 Z",
        ["music"]="M10,4 L20,2 20,16 A3.5,3.5 0 1 1 18,13 L18,6 10,8 10,19 A3.5,3.5 0 1 1 8,16 L8,5 Z",
        ["activity"]="M3,9 Q3,8 4,8 Q5,8 5,9 L5,15 Q5,16 4,16 Q3,16 3,15 Z M8,5 Q8,4 9,4 Q10,4 10,5 L10,19 Q10,20 9,20 Q8,20 8,19 Z M13,7 Q13,6 14,6 Q15,6 15,7 L15,17 Q15,18 14,18 Q13,18 13,17 Z M18,10 Q18,9 19,9 Q20,9 20,10 L20,14 Q20,15 19,15 Q18,15 18,14 Z",
        ["settings"]="M12,2 L14,2 15,5 17,6 20,6 22,10 20,12 20,14 21,17 18,20 15,19 13,20 11,22 7,20 7,17 5,15 2,14 2,10 5,9 6,7 6,4 10,2 Z M12,8 A4,4 0 1 0 12,16 A4,4 0 1 0 12,8 Z",
        ["timer"]="M9,1 L15,1 15,3 9,3 Z M12,5 A8,8 0 1 1 11.99,5 Z M11,8 L11,14 16,14 16,12 13,12 13,8 Z",
        ["focus"]="M16,2 A10,10 0 1 0 22,16 A9,9 0 0 1 16,2 Z",
        ["clock"]="M12,2 A10,10 0 1 0 12.01,2 Z M11,6 L11,13 17,16 18,14 13,11.5 13,6 Z",
        ["chip"]="M6,6 L18,6 18,18 6,18 Z M9,9 L9,15 15,15 15,9 Z M8,2 L10,2 10,6 8,6 Z M14,2 L16,2 16,6 14,6 Z M8,18 L10,18 10,22 8,22 Z M14,18 L16,18 16,22 14,22 Z M2,8 L6,8 6,10 2,10 Z M2,14 L6,14 6,16 2,16 Z M18,8 L22,8 22,10 18,10 Z M18,14 L22,14 22,16 18,16 Z",
        ["arrow"]="M5,4 L20,4 20,19 17,19 17,9 6,20 4,18 15,7 5,7 Z",
        ["battery"]="M2,6 L19,6 Q21,6 21,8 L21,16 Q21,18 19,18 L2,18 Q0,18 0,16 L0,8 Q0,6 2,6 Z M3,8 L3,16 18,16 18,8 Z M22,9 L24,9 24,15 22,15 Z"
    };
    // Lucide icons, ISC license in LUCIDE-LICENSE.txt. Consistent 24px canvas.
    private static readonly Dictionary<string,string> NavigationPaths=new()
    {
        ["arrow"]="M7 4h10a3 3 0 0 1 3 3v10a3 3 0 0 1-3 3H7a3 3 0 0 1-3-3V7a3 3 0 0 1 3-3Z",
        ["external-link"]="M15 3h6v6M10 14 21 3M18 13v6a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2V8a2 2 0 0 1 2-2h6",
        ["pip"]="M21 10V6a2 2 0 0 0-2-2H5a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h4M13 13h7a1.5 1.5 0 0 1 1.5 1.5v4A1.5 1.5 0 0 1 20 20h-7a1.5 1.5 0 0 1-1.5-1.5v-4A1.5 1.5 0 0 1 13 13Z",
        ["chevron-up"]="M18 15 12 9 6 15",
        ["workspaces"]="M4 3h6a1 1 0 0 1 1 1v16a1 1 0 0 1-1 1H4a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM14 3h6a1 1 0 0 1 1 1v5a1 1 0 0 1-1 1h-6a1 1 0 0 1-1-1V4a1 1 0 0 1 1-1ZM14 14h6a1 1 0 0 1 1 1v5a1 1 0 0 1-1 1h-6a1 1 0 0 1-1-1v-5a1 1 0 0 1 1-1Z",
        ["gauge"]="M12 14 16 10M3.34 19a10 10 0 1 1 17.32 0",
        ["pinned-image"]="M13 4H5a2 2 0 0 0-2 2v12a2 2 0 0 0 2 2h14a2 2 0 0 0 2-2v-7M3 16l5-5 5 5M13 14l2-2 6 6M19 2a2 2 0 1 1 0 4 2 2 0 1 1 0-4ZM19 6v3",
        ["windows"]="M4 4h7v7H4zM13 4h7v7h-7zM13 13h7v7h-7zM4 13h7v7H4z",
        ["scan"]="M3 7V5a2 2 0 0 1 2-2h2M17 3h2a2 2 0 0 1 2 2v2M21 17v2a2 2 0 0 1-2 2h-2M7 21H5a2 2 0 0 1-2-2v-2M7 8h8M7 12h10M7 16h6",
        ["settings-cpu"]="M6 6h12v12H6zM9 9h6v6H9zM9 3v3m6-3v3m-6 12v3m6-3v3M3 9h3m-3 6h3m12-6h3m-3 6h3",
        ["settings-ram"]="M3 7h18v9H3zM6 16v3m3-3v3m6-3v3m3-3v3M6 10h3m2 0h2m2 0h3M6 13h3m2 0h2m2 0h3",
        ["settings-gpu"]="M4 6h17v11H4zM2 5v14m4-2v2h8m-2-10a2.5 2.5 0 1 0 0 5 2.5 2.5 0 1 0 0-5Zm5 0h1m-1 5h1",
        ["settings-network"]="M3 8q9-8 18 0M6 12q6-5 12 0m-9 4q3-3 6 0m-3 4h.01",
        ["settings-diskPulse"]="M3 6h18v12H3zM5 13h3l2-4 3 6 2-3h4",
        ["settings-diskSpace"]="M4 6h16l1 7v5H3v-5zm-1 7h18M6 15.5h.01M10 15.5h7",
        ["settings-mediaToggle"]="M4 5l8 7-8 7zM15 6v12m5-12v12",
        ["settings-middleClick"]="M5 10a7 7 0 0 1 14 0v4a7 7 0 0 1-14 0zM5 11h14M12 3v3M10.5 8a1.5 1.5 0 1 0 3 0 1.5 1.5 0 1 0-3 0",
        ["settings-taskCheck"]="M4 5h16v14H4zM7 12l3 3 7-7",
        ["settings-noSleep"]="M13 3C8 2.4 3 6.6 3 12a9 9 0 0 0 17.9 1.2A7 7 0 0 1 13 3ZM3 3l18 18",
        ["settings-powerMode"]="M13 2L5 13h6l-1 9 9-12h-6z",
        ["settings-cleanLink"]="M8 15l-2 2a3 3 0 0 1-4-4l4-4a3 3 0 0 1 4 0m4 0 2-2a3 3 0 0 1 4 4l-4 4a3 3 0 0 1-4 0m-5 0 3-3m7 5v4m-2-2h4",
        ["settings-controlStrip"]="M2 7h20v10H2zm4 5h.01m5 0h.01m5 0h.01",
        ["settings-capsule"]="M3 8h18v8H3zM7 12h3m3 0h4",
        ["settings-meters"]="M3 5h18v14H3zm4 10v-3m5 3V8m5 7v-5",
        ["settings-keyboard"]="M3 6h18v12H3zm4 4h.01m5 0h.01m5 0h.01M8 14h8",
        ["settings-wheel"]="M6 10V8a6 6 0 0 1 12 0v8a6 6 0 0 1-12 0zm6-6v5",
        ["settings-middleClick"]="M6 10V8a6 6 0 0 1 12 0v8a6 6 0 0 1-12 0zm5-5h2v5h-2z",
        ["settings-pin"]="M14 3.5 20.5 10l-1.6.6-3.4 3.4-.5 4.5-2 1.5-8-8 1.5-2 4.5-.5 3.4-3.4ZM9 15l-5.5 5.5",
        ["settings-capture"]="M9 4H4v5m11-5h5v5m0 6v5h-5M4 15v5h5m3-11a3 3 0 1 0 0 6 3 3 0 1 0 0-6Z",
        ["settings-ocr"]="M9 4H4v5m11-5h5v5m0 6v5h-5M4 15v5h5m0-11h6m-3 0v6",
        ["settings-phone"]="M7 3h10v18H7zm3 3h4m-2 12h.01",
        ["settings-edge"]="M3 5h18v14H3zM8 5v3h8V5m-4 10v-4m-2 2 2-2 2 2",
        ["settings-film"]="M3 4h18v16H3zM7 4v16M17 4v16M3 9h4m-4 6h4m10-6h4m-4 6h4",
        ["settings-hover"]="M3 4h18v6H3zM8 14h8v6H8zM12 10v4",
        ["settings-swipe"]="M3 12h18M7 8l-4 4 4 4m10-8 4 4-4 4",

        ["phone-messages"]="M6,4 H18 Q20,4 20,6 V13 Q20,15 18,15 H12 L8,18 V15 H6 Q4,15 4,13 V6 Q4,4 6,4 Z M8,8 H16 M8,11 H14 M20,9 H21 Q23,9 23,11 V18 Q23,20 21,20 H19 V23 L15,20 H12",
        ["phone-calls"]="M7,3 L10,8 Q10.5,9 9.5,10 L8,11.5 Q10,15 13.5,17 L15,15.5 Q16,14.5 17,15 L22,18 Q22,22 18,22 C10,21 3,14 2,6 Q2,2 6,2 Z",
        ["phone-photos"]="M5,6 H20 Q22,6 22,8 V20 Q22,22 20,22 H5 Q3,22 3,20 V8 Q3,6 5,6 Z M7,6 V3 H18 M3,17 L9,11 15,17 18,14 22,18 M17,10 H17.01",
        ["phone-files"]="M4,3 H12 L16,7 V10 M12,3 V7 H16 M4,3 V21 H5 M9,13 H22 M18,9 L22,13 18,17 M19,19 H7 M10,16 L7,19 10,22",
        ["phone"]="M7,2 H17 Q19,2 19,4 V20 Q19,22 17,22 H7 Q5,22 5,20 V4 Q5,2 7,2 Z M10,18 H14",
        ["downloads"]="M12,3 V15 M7,10 L12,15 17,10 M4,16 V21 H20 V16",
        ["windows-settings"]="M10,3 H14 L14.5,5.2 L16.3,6.3 L18.4,5.8 L20.4,9.2 L18.8,10.8 V13.2 L20.4,14.8 L18.4,18.2 L16.3,17.7 L14.5,18.8 L14,21 H10 L9.5,18.8 L7.7,17.7 L5.6,18.2 L3.6,14.8 L5.2,13.2 V10.8 L3.6,9.2 L5.6,5.8 L7.7,6.3 L9.5,5.2 Z M15.25,12 A3.25,3.25 0 1 1 8.75,12 A3.25,3.25 0 1 1 15.25,12",
        ["power"]="M12,2 V12 M6,5 A9,9 0 1 0 18,5",
        ["lock"]="M6,11 H18 V21 H6 Z M8.5,11 V7.5 A3.5,3.5 0 0 1 15.5,7.5 V11",
        ["sign-out"]="M10,4 H5 V20 H10 M14,8 L18,12 14,16 M9,12 H18",
        ["restart"]="M20,8 A9,9 0 1 0 21,16 M20,2 V8 H14",
        ["sleep"]="M20,16 A9,9 0 0 1 8,4 A9,9 0 1 0 20,16 Z",
        ["search"]="M10.5,3 A7.5,7.5 0 1 1 10.49,3 M16,16 L21,21",
        ["sun"]="M12,8 A4,4 0 1 1 11.99,8 M12,2 V4 M12,20 V22 M4.9,4.9 L6.3,6.3 M17.7,17.7 L19.1,19.1 M2,12 H4 M20,12 H22 M4.9,19.1 L6.3,17.7 M17.7,6.3 L19.1,4.9",
        ["eye"]="M2,12 C5,6 19,6 22,12 C19,18 5,18 2,12 Z M12,9 A3,3 0 1 1 11.99,9",
        ["mouse"]="M12,3 A6,6 0 0 1 18,9 V15 A6,6 0 0 1 6,15 V9 A6,6 0 0 1 12,3 Z M12,7 V10",
        ["chevron-right"]="M9,5 L16,12 9,19",
        ["sort-category"]="M4,5 H14 M4,10 H11 M4,15 H8 M18,4 V20 M14,16 L18,20 22,16",
        ["briefcase"]="M3,8 H21 V20 H3 Z M9,8 V4 H15 V8 M3,13 H21",
        ["moon"]="M20,15 A9,9 0 1 1 9,4 A7,7 0 0 0 20,15 Z",
        ["gamepad"]="M7,6 H17 Q20,6 21,10 L23,17 Q23,21 20,20 L16,17 H8 L4,20 Q1,21 1,17 L3,10 Q4,6 7,6 Z M7,10 V14 M5,12 H9 M16,11 H16.01 M19,13 H19.01",
        ["bell"]="M6,9 A6,6 0 0 1 18,9 C18,15 20.5,17 20.5,17 H3.5 C3.5,17 6,15 6,9 Z M10,20.5 A2.2,2.2 0 0 0 14,20.5",
        ["reset"]="M4,10 A8,8 0 1 1 5,18 M4,4 V10 H10",
        ["focus-dim"]="M3,4 H21 V20 H3 Z M8,9 H16 V15 H8 Z M3,9 L8,4 M3,14 L8,9 M16,20 L21,15 M16,15 L21,10",
        ["rotate-right"]="M20,10 A8,8 0 1 0 19,18 M20,4 V10 H14",
        ["crop"]="M7,3 V15 Q7,17 9,17 H21 M3,7 H15 Q17,7 17,9 V21",
        ["fit-frame"]="M8,3 H3 V8 M16,3 H21 V8 M21,16 V21 H16 M8,21 H3 V16",
        ["save-file"]="M4,3 H17 L21,7 V21 H3 V4 Q3,3 4,3 Z M7,3 V9 H16 V3 M7,21 V14 H17 V21",
        ["plus"]="M5,12 H19 M12,5 V19",
        ["weather"]="M12,3 V1 M5,5 L3,3 M19,5 L21,3 M3,12 H1 M5,17 L3,19 M7,12 A5,5 0 1 1 17,12 M9,20 H19 A4,4 0 0 0 19,12 A5,5 0 0 0 9,13 A3.5,3.5 0 0 0 9,20",
        ["share"]="M12,15 V4 M7.5,8.5 L12,4 L16.5,8.5 M5,13 V20 H19 V13",
        ["folder"]="M3,7 H10 L12,9 H21 V20 H3 Z M3,7 V4 H10 L12,6 H21 V9",
        ["notes"]="M14,2 H6 Q4,2 4,4 V20 Q4,22 6,22 H18 Q20,22 20,20 V8 Z M14,2 V8 H20 M8,13 H16 M8,17 H14",
        ["check"]="M4,12 L10,18 L20,6",
        ["tiles"]="M4,4 H10 V10 H4 Z M14,4 H20 V10 H14 Z M4,14 H10 V20 H4 Z M14,14 H20 V20 H14 Z",
        ["rows"]="M9,6 H20 M9,12 H20 M9,18 H20 M4,6 H4.1 M4,12 H4.1 M4,18 H4.1",
        ["clipboard"]="M9,5 H5 V21 H19 V5 H15 M9,3 H15 V7 H9 Z",
        ["coffee"]="M4,8 H17 V16 Q17,20 13,20 H8 Q4,20 4,16 Z M17,9 H20 Q24,13 17,15 M8,3 V5 M13,2 V5",
        ["lyrics"]="M4,5 H20 M4,10 H17 M4,15 H20 M4,20 H13",
        ["chat"]="M5,3 H19 Q21,3 21,5 V15 Q21,17 19,17 H9 L4,21 V17 Q2,17 2,15 V5 Q2,3 5,3 Z M7,8 H16 M7,12 H13",
        ["mic"]="M9,5 A3,3 0 0 1 15,5 V12 A3,3 0 0 1 9,12 Z M5,11 V12 A7,7 0 0 0 19,12 V11 M12,19 V22 M8,22 H16",
        ["mic-off"]="M3,3 L21,21 M9,8 V12 Q9,15 12,15 M15,9 V5 A3,3 0 0 0 10,3 M5,11 V12 A7,7 0 0 0 17,17 M19,12 V11 M12,19 V22 M8,22 H16",
        ["screen"]="M4,4 H20 V17 H4 Z M8,21 H16 M12,17 V21",
        ["send"]="M12,20 V4 M6,10 L12,4 18,10",
        ["trash"]="M3,6 H21 M9,6 V3 H15 V6 M6,6 L7,21 H17 L18,6 M10,10 V17 M14,10 V17",
        ["stop"]="M6,6 H18 V18 H6 Z",
        ["back"]="M15,5 L8,12 15,19",
        ["paperclip"]="M21,11 L12,20 A6,6 0 0 1 4,12 L14,2 A4,4 0 0 1 20,8 L10,18 A2,2 0 0 1 7,15 L16,6",
        ["refresh"]="M20,11 A8,8 0 0 0 5.6,7.2 L4,9 M4,4 V9 H9 M4,13 A8,8 0 0 0 18.4,16.8 L20,15 M20,20 V15 H15",
        ["target"]="M12,3 A9,9 0 1 0 12.01,3 Z M12,8 A4,4 0 1 0 12.01,8 Z M12,11.6 V12.4",
        ["shield-check"]="M12,3 L19.5,6 V11.5 C19.5,16.2 16.2,19.6 12,21 C7.8,19.6 4.5,16.2 4.5,11.5 V6 Z M8.5,12 L11,14.5 L15.5,9.8",
        ["hourglass"]="M6,3 H18 M6,21 H18 M7.5,3 V7.5 L12,12 L16.5,7.5 V3 M7.5,21 V16.5 L12,12 L16.5,16.5 V21",
        ["drive"]="M6,5 H18 L21,13 V17 Q21,19 19,19 H5 Q3,19 3,17 V13 Z M3,13 H21 M16.5,16 H17.5",
        ["error-circle"]="M12,3 A9,9 0 1 0 12.01,3 Z M12,7.5 V13 M12,16.2 V16.6",
        ["rain"]="M7,15 A4,4 0 0 1 7.4,7 A5.5,5.5 0 0 1 17.8,8.3 A3.4,3.4 0 0 1 17.5,15 Z M8.5,18 L7.5,21 M12.5,18 L11.5,21 M16.5,18 L15.5,21",
        ["file-text"]="M14,2 H6 Q4,2 4,4 V20 Q4,22 6,22 H18 Q20,22 20,20 V8 Z M14,2 V8 H20 M8,13 H16 M8,17 H14",
        ["headphones"]="M4,14 V12 Q4,4 12,4 Q20,4 20,12 V14 M4,13 H6 Q8,13 8,15 V18 Q8,20 6,20 Q4,20 4,18 Z M20,13 H18 Q16,13 16,15 V18 Q16,20 18,20 Q20,20 20,18 Z",
        ["network-speed"]="M3,17 L8,10 L12,14 L16,6 L21,12",
        ["archive"]="M3,4 H21 V8 H3 Z M5,8 V18 Q5,20 7,20 H17 Q19,20 19,18 V8 M10,12 H14",
        ["film"]="M5,4 H19 Q21,4 21,6 V18 Q21,20 19,20 H5 Q3,20 3,18 V6 Q3,4 5,4 Z M10,9 L15,12 10,15 Z",
        ["image"]="M5,3 H19 Q21,3 21,5 V19 Q21,21 19,21 H5 Q3,21 3,19 V5 Q3,3 5,3 Z M3,16 L9,10 16,17 M14,15 L17,12 21,16 M14,7 A1,1 0 1 1 13.99,7",
        ["link"]="M10,13 Q13,16 16,13 L20,9 Q23,6 20,3 Q17,0 14,3 L12,5 M14,11 Q11,8 8,11 L4,15 Q1,18 4,21 Q7,24 10,21 L12,19",
        ["x"]="M6,6 L18,18 M18,6 L6,18",
        ["minus"]="M5,12 H19",
        ["volume"]="M3,9 H7 L12,5 V19 L7,15 H3 Z M16,8 Q20,12 16,16 M19,5 Q25,12 19,19",
        ["headphones"]="M3 14h3a2 2 0 0 1 2 2v3a2 2 0 0 1-2 2H5a2 2 0 0 1-2-2v-7a9 9 0 0 1 18 0v7a2 2 0 0 1-2 2h-1a2 2 0 0 1-2-2v-3a2 2 0 0 1 2-2h3",
        ["muted"]="M3,9 H7 L12,5 V19 L7,15 H3 Z M17,9 L23,15 M23,9 L17,15",
        ["calendar"]="M8,2 V6 M16,2 V6 M3,10 H21 M5,4 H19 Q21,4 21,6 V20 Q21,22 19,22 H5 Q3,22 3,20 V6 Q3,4 5,4 Z",
        ["nav-design"]="M12,3 A9,9 0 1 0 12,21 Q15,21 14,18 Q12,14 17,14 Q22,14 21,10 Q20,3 12,3 Z M7,11 h1 M10,7 h1 M15,7 h1 M17,10 h1",
        ["nav-screen"]="M3,4 H21 V17 H3 Z M8,21 H16 M12,17 V21",
        ["nav-panels"]="M3,4 H21 V20 H3 Z M3,9 H21 M9,9 V20",
        ["nav-win"]="M3,3 H10 V10 H3 Z M14,3 H21 V10 H14 Z M3,14 H10 V21 H3 Z M14,14 H21 V21 H14 Z",
        ["nav-media"]="M12,3 A9,9 0 1 1 11.99,3 M10,8 L16,12 10,16 Z",
        ["nav-focus"]="M9,2 H15 M12,2 V5 M12,5 A8,8 0 1 1 11.99,5 M12,9 V13 L15,15 M18,6 L20,4",
        ["nav-status"]="M5,4 H19 Q21,4 21,6 V15 Q21,17 19,17 H5 Q3,17 3,15 V6 Q3,4 5,4 Z M8,21 H16 M12,17 V21 M7,12 L10,9 13,12 17,8",
        ["nav-launch"]="M 4.0 3.0 H 9.0 Q 10.0 3.0 10.0 4.0 V 9.0 Q 10.0 10.0 9.0 10.0 H 4.0 Q 3.0 10.0 3.0 9.0 V 4.0 Q 3.0 3.0 4.0 3.0 Z M 15.0 3.0 H 20.0 Q 21.0 3.0 21.0 4.0 V 9.0 Q 21.0 10.0 20.0 10.0 H 15.0 Q 14.0 10.0 14.0 9.0 V 4.0 Q 14.0 3.0 15.0 3.0 Z M 15.0 14.0 H 20.0 Q 21.0 14.0 21.0 15.0 V 20.0 Q 21.0 21.0 20.0 21.0 H 15.0 Q 14.0 21.0 14.0 20.0 V 15.0 Q 14.0 14.0 15.0 14.0 Z M 4.0 14.0 H 9.0 Q 10.0 14.0 10.0 15.0 V 20.0 Q 10.0 21.0 9.0 21.0 H 4.0 Q 3.0 21.0 3.0 20.0 V 15.0 Q 3.0 14.0 4.0 14.0 Z",
        ["nav-tools"]="M5,7 H19 Q21,7 21,9 V18 Q21,20 19,20 H5 Q3,20 3,18 V9 Q3,7 5,7 Z M8,7 V5 Q8,3 10,3 H14 Q16,3 16,5 V7 M3,12 Q12,17 21,12 M12,13 V16",
        ["layers"]="M12,3 L22,8 12,13 2,8 Z M2,12 L12,17 22,12 M2,16 L12,21 22,16",
        ["music-outline"]="M9,17 V5 L20,3 V15 M9,9 L20,7 M9,17 C9,20 3,22 3,19 C3,17 6,15 9,16 M20,15 C20,18 14,20 14,17 C14,15 17,13 20,14",
        ["sparkles"]="M10,4 Q10,10 16,12 Q10,14 10,20 Q10,14 4,12 Q10,10 10,4 Z M19,2 V8 M16,5 H22",
        ["dock-rail"]="M5,8 H19 Q22,8 22,11 V15 Q22,18 19,18 H5 Q2,18 2,15 V11 Q2,8 5,8 Z M7,12 H9 V15 H7 Z M11,12 H13 V15 H11 Z M16,12 H18 V15 H16 Z",
        ["stage-stack"]="M3,8 H8 V12 H3 Z M3,14 H8 V18 H3 Z M11,6 H21 V19 H11 Z M11,9 H21",
        ["warning-triangle"]="M12,3 L22,20 H2 Z M12,9 V13 M12,16 V16.5",
        ["wallpaper"]="M3,4 H21 V17 H3 Z M7,21 H17 M12,17 V21 M3,14 L8,10 12,14 16,9 21,14 M15,7 H15.5",
        ["widget-builder"]="M3,4 H10 V11 H3 Z M3,14 H10 V21 H3 Z M14,4 H21 V11 H14 Z M14,17.5 H21 M17.5,14 V21",
        ["widget-more"]="M5 12h.01m7 0h.01m7 0h.01",
        ["widget-grip"]="M9 5h.01m6 0h.01m-6 7h.01m6 0h.01m-6 7h.01m6 0h.01",
        ["widget-up"]="M6 15l6-6 6 6",
        ["widget-down"]="M6 9l6 6 6-6",
        ["widget-eye-off"]="M3 3l18 18M2 12q2-3 5-4m4-1q6-1 11 5-2 3-5 4m-4 1q-6 1-11-5",
        ["widget-tint"]="M12 3C8 8 6 11 6 15a6 6 0 0 0 12 0c0-4-2-7-6-12ZM10 16a2 2 0 0 0 2 2",
        ["widget-meter"]="M4 18h16M6 14v-3m4 3V8m4 6V5m4 9V9",
        ["nav-settings"]="M 14 17 H 5 M 19 7 h -9 M 20.0 17.0 A 3.0 3.0 0 1 1 14.0 17.0 A 3.0 3.0 0 1 1 20.0 17.0 M 10.0 7.0 A 3.0 3.0 0 1 1 4.0 7.0 A 3.0 3.0 0 1 1 10.0 7.0",
        ["mixer"]="M 10 5 H 3 M 12 19 H 3 M 14 3 v 4 M 16 17 v 4 M 21 12 h -9 M 21 19 h -5 M 21 5 h -7 M 8 10 v 4 M 8 12 H 3",
        ["settings"]="M 14 17 H 5 M 19 7 h -9 M 20.0 17.0 A 3.0 3.0 0 1 1 14.0 17.0 A 3.0 3.0 0 1 1 20.0 17.0 M 10.0 7.0 A 3.0 3.0 0 1 1 4.0 7.0 A 3.0 3.0 0 1 1 10.0 7.0",
        // One-colour line versions of the older filled glyphs, so capsules and panels never mix the two styles.
        // Media transport (play, pause, next, previous) stays solid on purpose.
        ["focus"]="M12 3a6 6 0 0 0 9 9 9 9 0 1 1-9-9Z",
        ["timer"]="M10 2h4M12 14l3-3M12 6a8 8 0 1 0 0 16 8 8 0 1 0 0-16Z",
        ["clock"]="M12 2a10 10 0 1 0 0 20 10 10 0 1 0 0-20ZM12 6v6l4 2",
        ["music"]="M9 18V5l12-2v13M6 15a3 3 0 1 0 0 6 3 3 0 1 0 0-6ZM18 13a3 3 0 1 0 0 6 3 3 0 1 0 0-6Z",
        ["output"]="M5 17H4a2 2 0 0 1-2-2V5a2 2 0 0 1 2-2h16a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2h-1M12 15l5 6H7Z",
        ["copy"]="M10 8h10a2 2 0 0 1 2 2v10a2 2 0 0 1-2 2H10a2 2 0 0 1-2-2V10a2 2 0 0 1 2-2ZM4 16a2 2 0 0 1-2-2V4a2 2 0 0 1 2-2h10a2 2 0 0 1 2 2",
        ["battery"]="M4 7h12a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2ZM22 11v2",
        ["chip"]="M6 6h12v12H6zM9 9h6v6H9zM9 3v3m6-3v3m-6 12v3m6-3v3M3 9h3m-3 6h3m12-6h3m-3 6h3",
        ["activity"]="M4 9v6M9 5v14M14 7v10M19 10v4",
        ["detach"]="M21 9V6a2 2 0 0 0-2-2H4a2 2 0 0 0-2 2v10a2 2 0 0 0 2 2h4M12 13h8a2 2 0 0 1 2 2v4a2 2 0 0 1-2 2h-8a2 2 0 0 1-2-2v-4a2 2 0 0 1 2-2Z"
    };
    private static readonly System.Collections.Generic.Dictionary<string,Geometry> geometries=new();
    private static Geometry IconGeometry(string data){lock(geometries){if(geometries.TryGetValue(data,out var geometry))return geometry;geometry=Geometry.Parse(data);geometry.Freeze();geometries.Add(data,geometry);return geometry;}}
    internal static bool Has(string name)=>Paths.ContainsKey(name)||NavigationPaths.ContainsKey(name);
    public static FrameworkElement Create(string name,double size=20,Brush? color=null)
    {
        if(Accessibility.HighContrast)color=SystemColors.WindowTextBrush;
        if(!Paths.ContainsKey(name) && !NavigationPaths.ContainsKey(name))name="arrow";
        if(NavigationPaths.TryGetValue(name,out var outline))
        {
            var canvas=new Canvas{Width=24,Height=24};
            var stroke=new Path{Data=IconGeometry(outline),Stroke=color??Brushes.White,StrokeThickness=1.6,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round,StrokeLineJoin=PenLineJoin.Round};
            if(Accessibility.HighContrast)stroke.Loaded+=(_,_)=>Accessibility.FollowContentForeground(stroke,Shape.StrokeProperty);
            canvas.Children.Add(stroke);
            return new Viewbox{Width=size,Height=size,Child=canvas,IsHitTestVisible=false};
        }
        var path=new Path{Data=IconGeometry(Paths.TryGetValue(name,out var data)?data:Paths["arrow"]),Fill=color??Brushes.White,Stretch=Stretch.Uniform,Width=size,Height=size};
        if(Accessibility.HighContrast)path.Loaded+=(_,_)=>Accessibility.FollowContentForeground(path,Shape.FillProperty);
        return path;
    }
    public static Button Button(string icon,string name,System.Action action,bool primary=false,double size=42)
    {
        var button=UI.CaptionButton(name,action,primary);button.Content=Create(icon,20,primary?ThemeInk.OnAccent:Brushes.White);button.Width=size;button.Height=size;button.MinHeight=size;button.Tag=new CornerRadius(size/2);button.Padding=new(System.Math.Max(4,(size-20)/2));button.ToolTip=Localization.Text(name);return button;
    }
}
