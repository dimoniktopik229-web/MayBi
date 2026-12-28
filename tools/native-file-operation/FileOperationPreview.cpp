// SPDX-License-Identifier: GPL-3.0-only
// Synthetic host for the unmodified File Operation Styler 1.5.0 renderer by digART.
#include "windhawk_utils.h"
#include <cstdio>
#include <cstdlib>
#include <map>
#include <string>
#include <string_view>

namespace
{
    using SettingsFrame = std::map<std::wstring, std::wstring, std::less<>>;
    const SettingsFrame defaults{
        {L"showCurrentFileProgressBar", L"1"}, {L"hideSmallControlButtons", L"0"},
        {L"hideTitleBarPercentage", L"0"}, {L"customization.enabled", L"0"},
        {L"customization.preset", L"blueDark"}, {L"customization.glassEffect", L"acrylic"},
        {L"customization.glassTint", L"#000000"}, {L"customization.glassTintStrength", L"0"},
        {L"customization.footerStyle", L"glass"}, {L"customization.footerColorPreset", L"theme"},
        {L"customization.footerColor", L""}, {L"customization.colors.backgroundOverride", L""},
        {L"customization.colors.accentOverride", L""}, {L"customization.colors.primaryTextOverride", L""},
        {L"customization.colors.secondaryTextOverride", L""}, {L"customization.colors.inactiveOverride", L""},
        {L"customization.style.circleThickness", L"7"}, {L"customization.style.progressThickness", L"8"},
        {L"customization.style.innerCircleBorder.style", L"off"}, {L"customization.style.innerCircleBorder.segments", L"5"},
        {L"customization.style.innerCircleBorder.gap", L"14"}, {L"customization.style.innerCircleBorder.spacing", L"6"},
        {L"customization.style.innerCircleBorder.rotationPeriod", L"12"}, {L"customization.style.innerCircleBorder.thickness", L"2"},
        {L"customization.style.innerCircleBorder.opacity", L"70"}, {L"customization.text.fontPreset", L"default"},
        {L"customization.text.customFont", L""}, {L"customization.text.bodySize", L"11"},
        {L"customization.text.summarySize", L"23"}, {L"customization.text.percentSize", L"26"},
        {L"preview.language", L"en"}
    };
    SettingsFrame settings = defaults;

    class SettingsPipe
    {
        std::string line;
        SettingsFrame pending;
        bool valid = true;
    public:
        bool Consume(const char* buffer, DWORD bytes)
        {
            bool updated = false;
            for (DWORD i = 0; i < bytes; ++i)
            {
                const char ch = buffer[i];
                if (ch == '\n')
                {
                    if (!line.empty() && line.back() == '\r') line.pop_back();
                    updated |= ReadLine();
                    line.clear();
                }
                else if (line.size() < 512)
                {
                    line.push_back(ch);
                }
                else valid = false;
            }
            return updated;
        }

    private:
        bool ReadLine()
        {
            if (line == "apply")
            {
                bool accepted = valid;
                if (accepted)
                {
                    settings = defaults;
                    for (auto& [name, value] : pending) settings[name] = std::move(value);
                }
                pending.clear();
                valid = true;
                return accepted;
            }
            auto tab = line.find('\t');
            if (!valid || tab == std::string::npos || pending.size() >= defaults.size())
            {
                valid = false;
                return false;
            }
            std::wstring decoded(line.size(), L'\0');
            int size = MultiByteToWideChar(CP_UTF8, MB_ERR_INVALID_CHARS, line.data(),
                static_cast<int>(line.size()), decoded.data(), static_cast<int>(decoded.size()));
            if (size <= 0)
            {
                valid = false;
                return false;
            }
            decoded.resize(size);
            auto separator = decoded.find(L'\t');
            auto name = decoded.substr(0, separator);
            auto value = decoded.substr(separator + 1);
            if (!defaults.contains(name) || pending.contains(name) ||
                value.find_first_of(L"\r\n\t") != std::wstring::npos || value.find(L'\0') != std::wstring::npos)
            {
                valid = false;
                return false;
            }
            pending.emplace(std::move(name), std::move(value));
            return false;
        }
    };
}

PCWSTR Wh_GetStringSetting(PCWSTR name)
{
    auto entry = settings.find(name);
    return entry == settings.end() ? L"" : entry->second.c_str();
}

int Wh_GetIntSetting(PCWSTR name)
{
    const wchar_t* text = Wh_GetStringSetting(name);
    wchar_t* end = nullptr;
    long value = std::wcstol(text, &end, 10);
    if (end == text || *end != L'\0') value = std::wcstol(defaults.at(name).c_str(), nullptr, 10);
    return static_cast<int>(value);
}

#include "file-operation-styler.wh.cpp"

namespace
{
    constexpr wchar_t windowClass[] = L"MayBi.FileOperationPreview.1.5.0";
    constexpr wchar_t footerClass[] = L"MayBi.FileOperationPreview.Footer.1.5.0";
    constexpr UINT_PTR previewTimer = 1;
    constexpr unsigned long long MiB = 1024ULL * 1024;
    constexpr int samplePercent = 64;
    SettingsPipe pipe;
    HANDLE input = INVALID_HANDLE_VALUE;
    HWND footer{};
    unsigned char tileIdentity{};
    bool paused = false;
    bool expanded = true;

    OperationTileElement* SyntheticTile()
    {
        // The renderer compares this identity in its state tables. All native
        // pointers and callbacks in the sample remain empty.
        return reinterpret_cast<OperationTileElement*>(&tileIdentity);
    }

    bool Russian() { return wcscmp(Wh_GetStringSetting(L"preview.language"), L"ru") == 0; }

    // The author renderer asks DirectUI for optional labels before using its
    // built-in copies. A synthetic row has no DirectUI tree to search.
    ATOM WINAPI NoDirectUiElement(PCWSTR) { return 0; }

    void SetCaption(HWND window)
    {
        std::wstring title;
        if (!g_settings.hideTitleBarPercentage)
            title = std::to_wstring(samplePercent) + L"% — ";
        title += Russian() ? L"Превью оформления операций" : L"File operation style preview";
        SetWindowTextW(window, title.c_str());
    }

    void UpdateAnimation(HWND window)
    {
        auto& circle = g_circles.front();
        BOOL animations = TRUE;
        SystemParametersInfoW(SPI_GETCLIENTAREAANIMATION, 0, &animations, 0);
        bool running = animations && IsInnerCircleAnimationEnabled() && !paused && IsWindowVisible(window) && !IsIconic(window);
        if (running != circle.innerCircleAnimation.running)
            circle.innerCircleAnimation.SetRunning(running, GetTickCount64());
    }

    void UpdateSample(HWND window)
    {
        auto& circle = g_circles.front();
        circle.progressPercent = samplePercent;
        circle.paused = paused;
        circle.pausedStateKnown = true;
        UpdateAnimation(window);
        g_transferSummaries.front().expanded = expanded;
        SetCaption(window);
        InvalidateRect(window, nullptr, FALSE);
    }

    void SizeSample(HWND window, const RECT* suggested = nullptr)
    {
        const UINT dpi = GetDpiForWindow(window);
        const int width = ScaleForDpi(ActiveLayout().windowWidth, dpi);
        const int row = ScaleForDpi(expanded ? ActiveLayout().expandedTileHeight : ActiveLayout().compactTileHeight, dpi);
        const int footerHeight = ScaleForDpi(ActiveLayout().footerReserveHeight, dpi);
        RECT bounds{0, 0, width, row + footerHeight};
        AdjustWindowRectExForDpi(&bounds, WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU, FALSE, WS_EX_TOOLWINDOW, dpi);
        SetWindowPos(window, nullptr, suggested ? suggested->left : 0, suggested ? suggested->top : 0,
            bounds.right - bounds.left, bounds.bottom - bounds.top,
            SWP_NOZORDER | SWP_NOACTIVATE | (suggested ? 0 : SWP_NOMOVE));
        // A hidden, owned child supplies the usual footer size and tile identity.
        SetWindowPos(footer, nullptr, 0, row, width, footerHeight, SWP_NOZORDER | SWP_NOACTIVATE);
    }

    void ApplySettings(HWND window)
    {
        ResetUnifiedHostChrome(window);
        LoadSettings();
        ApplyHostThemeColors(window);
        ApplyUnifiedHostChrome(window);
        UpdateSample(window);
    }

    void DrawSample(HWND window, HDC dc, RECT body, bool transparent)
    {
        const int footerHeight = ScaleForDpi(ActiveLayout().footerReserveHeight, GetDpiForWindow(window));
        RECT footerBounds{0, 0, body.right, footerHeight};
        body.bottom -= footerHeight;
        if (transparent && g_settings.glassEffect == L"blur" && g_settings.glassStrength > 0)
        {
            const int strength = g_settings.glassStrength;
            Gdiplus::Graphics graphics(dc);
            Gdiplus::SolidBrush tint(Gdiplus::Color(strength * strength * 90 / 10000,
                GetRValue(g_settings.glassTint), GetGValue(g_settings.glassTint), GetBValue(g_settings.glassTint)));
            graphics.FillRectangle(&tint, 0, 0, static_cast<int>(body.right), static_cast<int>(body.bottom));
        }

        // Geometry and painting use the author's palette, typography and controls.
        g_glassTransparentInfoPanelPaint = transparent;
        DrawInfoPanelFrame(window, dc, body);
        g_glassTransparentInfoPanelPaint = false;

        const int previous = SaveDC(dc);
        if (previous != 0)
        {
            SetViewportOrgEx(dc, 0, body.bottom, nullptr);
            DrawFooterOverlayFrame(footer, dc, footerBounds, transparent && UseGlassFooter());
            RestoreDC(dc, previous);
        }
    }

    void PaintSample(HWND window)
    {
        PAINTSTRUCT paint{};
        HDC dc = BeginPaint(window, &paint);
        RECT client{};
        if (dc && GetClientRect(window, &client))
        {
            bool glass = IsGlassTheme() && GetPropW(window, kGlassEffectAppliedProperty) != nullptr;
            auto* buffered = glass ? GetGlassBufferedPaintApi() : nullptr;
            HPAINTBUFFER buffer = nullptr;
            HDC canvas = nullptr;
            if (buffered && SUCCEEDED(buffered->init()))
            {
                BP_PAINTPARAMS parameters{sizeof(parameters), BPPF_ERASE};
                buffer = buffered->begin(dc, &client, BPBF_TOPDOWNDIB, &parameters, &canvas);
                if (buffer && canvas) DrawSample(window, canvas, client, true);
                if (buffer) buffered->end(buffer, canvas != nullptr);
                buffered->uninit();
            }
            if (!canvas) DrawSample(window, dc, client, false);
        }
        EndPaint(window, &paint);
    }

    void ReadUpdates(HWND window)
    {
        char buffer[4096];
        DWORD available = 0;
        if (!PeekNamedPipe(input, nullptr, 0, nullptr, &available, nullptr))
        {
            DestroyWindow(window);
            return;
        }
        DWORD read = 0;
        if (available && !ReadFile(input, buffer, std::min<DWORD>(available, sizeof(buffer)), &read, nullptr))
        {
            DestroyWindow(window);
            return;
        }
        if (read && pipe.Consume(buffer, read)) ApplySettings(window);
        if (IsInnerCircleAnimationEnabled() && g_circles.front().innerCircleAnimation.running && !IsIconic(window))
            InvalidateRect(window, nullptr, FALSE);
    }

    void TogglePaused(HWND window)
    {
        paused = !paused;
        UpdateSample(window);
    }

    void ToggleDetails(HWND window)
    {
        expanded = !expanded;
        SizeSample(window);
        UpdateSample(window);
    }

    LRESULT CALLBACK PreviewWindowProc(HWND window, UINT message, WPARAM wParam, LPARAM lParam)
    {
        switch (message)
        {
        case WM_PAINT:
            if (footer) PaintSample(window);
            else break;
            return 0;
        case WM_ERASEBKGND:
            return 1;
        case WM_TIMER:
            if (wParam == previewTimer) ReadUpdates(window);
            return 0;
        case WM_DPICHANGED:
            if (footer) SizeSample(window, reinterpret_cast<const RECT*>(lParam));
            return 0;
        case WM_SHOWWINDOW:
        case WM_SIZE:
            if (footer) UpdateAnimation(window);
            break;
        case WM_KEYDOWN:
            if (lParam & (1L << 30)) break;
            if (wParam == VK_ESCAPE) DestroyWindow(window);
            else if (wParam == VK_SPACE) TogglePaused(window);
            else if (wParam == VK_RETURN) ToggleDetails(window);
            else if (wParam == VK_DELETE) DestroyWindow(window);
            else break;
            return 0;
        case WM_LBUTTONUP:
        {
            POINT point{static_cast<short>(LOWORD(lParam)), static_cast<short>(HIWORD(lParam))};
            RECT ring{}, pause{}, cancel{}, footerBounds{};
            GetInfoPanelCircleActionRect(window, &ring);
            GetInfoPanelPauseRect(window, &pause);
            GetInfoPanelCancelRect(window, &cancel);
            GetClientRect(window, &footerBounds);
            const int footerTop = footerBounds.bottom - ScaleForDpi(ActiveLayout().footerReserveHeight, GetDpiForWindow(window));
            if (point.y >= footerTop)
            {
                GetFooterCancelRect(footer, &cancel);
                OffsetRect(&cancel, 0, footerTop);
                if (PtInRect(&cancel, point)) DestroyWindow(window);
                else ToggleDetails(window);
            }
            else if (PtInRect(&cancel, point)) DestroyWindow(window);
            else if (PtInRect(&ring, point) || PtInRect(&pause, point)) TogglePaused(window);
            return 0;
        }
        case WM_DESTROY:
            KillTimer(window, previewTimer);
            ResetUnifiedHostChrome(window);
            PostQuitMessage(0);
            return 0;
        }
        return DefWindowProcW(window, message, wParam, lParam);
    }

    int VerifySettings()
    {
        char buffer[4096];
        DWORD read = 0;
        bool received = false;
        while (ReadFile(input, buffer, sizeof(buffer), &read, nullptr) && read)
            received |= pipe.Consume(buffer, read);
        if (!received) return 2;
        LoadSettings();
        const auto& border = g_settings.innerCircleBorder;
        const wchar_t* style = border.style == InnerCircleBorderStyle::AnimatedDashed ? L"animatedDashed" : L"other";
        std::wprintf(L"%ls %ls #%02X%02X%02X %d %d %ls %d %d %d %d\n",
            g_settings.preset.c_str(), g_settings.glassEffect.c_str(),
            GetRValue(g_settings.glassTint), GetGValue(g_settings.glassTint), GetBValue(g_settings.glassTint),
            g_settings.glassStrength, ActiveLayout().circleStroke, style, border.segments,
            g_settings.hideSmallControlButtons, g_settings.hideTitleBarPercentage, g_showCurrentFileProgressBar);
        return 0;
    }

    int VerifyRendering()
    {
        settings[L"customization.enabled"] = L"1";
        settings[L"customization.colors.backgroundOverride"] = L"#183048";
        settings[L"customization.colors.accentOverride"] = L"#27E47B";
        LoadSettings();

        Gdiplus::GdiplusStartupInput startup;
        ULONG_PTR token = 0;
        if (Gdiplus::GdiplusStartup(&token, &startup, nullptr) != Gdiplus::Ok) return 3;

        constexpr int width = 570, height = 148;
        BITMAPINFO bitmap{};
        bitmap.bmiHeader = {sizeof(BITMAPINFOHEADER), width, -height, 1, 32, BI_RGB};
        HDC dc = CreateCompatibleDC(nullptr);
        void* surface = nullptr;
        HBITMAP dib = dc ? CreateDIBSection(dc, &bitmap, DIB_RGB_COLORS, &surface, nullptr, 0) : nullptr;
        HGDIOBJ old = dib ? SelectObject(dc, dib) : nullptr;
        int result = 3;
        if (old && old != HGDI_ERROR && surface)
        {
            CircleState sample{};
            sample.tile = SyntheticTile();
            sample.progressPercent = samplePercent;
            g_circles.push_back(sample);
            TransferSummaryState summary{};
            summary.tile = sample.tile;
            summary.completedBytes = 640 * MiB;
            summary.totalBytes = 1000 * MiB;
            summary.bytesValid = summary.displayModeKnown = summary.expanded = true;
            g_transferSummaries.push_back(summary);
            RECT client{0, 0, width, height};
            DrawInfoPanelFrame(nullptr, dc, client);
            GdiFlush();
            const auto* pixels = static_cast<const DWORD*>(surface);
            constexpr DWORD rgb = 0x00FFFFFF;
            auto backgroundPixels = std::count_if(pixels, pixels + width * height,
                [](DWORD pixel) { return (pixel & rgb) == 0x183048; });
            bool hasAccent = std::any_of(pixels, pixels + width * height,
                [](DWORD pixel) { return (pixel & rgb) == 0x27E47B; });
            result = backgroundPixels > width * height / 4 && hasAccent ? 0 : 4;
            if (result != 0) std::printf("backgroundPixels=%lld accent=%d\n", static_cast<long long>(backgroundPixels), hasAccent);
            SelectObject(dc, old);
        }
        if (dib) DeleteObject(dib);
        if (dc) DeleteDC(dc);
        Gdiplus::GdiplusShutdown(token);
        return result;
    }
}

int main(int argc, char** argv)
{
    input = GetStdHandle(STD_INPUT_HANDLE);
    if (GetFileType(input) != FILE_TYPE_PIPE) return 2;
    StrToID_Original = NoDirectUiElement;
    if (argc == 2 && std::string_view(argv[1]) == "--verify-config") return VerifySettings();
    if (argc == 2 && std::string_view(argv[1]) == "--verify-render") return VerifyRendering();
    if (argc != 1) return 2;

    SetProcessDpiAwarenessContext(DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2);
    HINSTANCE instance = GetModuleHandleW(nullptr);
    Gdiplus::GdiplusStartupInput startup;
    ULONG_PTR token = 0;
    if (Gdiplus::GdiplusStartup(&token, &startup, nullptr) != Gdiplus::Ok) return 3;

    WNDCLASSW hostClass{};
    hostClass.hInstance = instance;
    hostClass.lpfnWndProc = PreviewWindowProc;
    hostClass.lpszClassName = windowClass;
    hostClass.hCursor = LoadCursorW(nullptr, IDC_ARROW);
    WNDCLASSW syntheticFooter{};
    syntheticFooter.hInstance = instance;
    syntheticFooter.lpfnWndProc = DefWindowProcW;
    syntheticFooter.lpszClassName = footerClass;

    int exitCode = 3;
    if (RegisterClassW(&hostClass) && RegisterClassW(&syntheticFooter))
    {
        HWND window = CreateWindowExW(WS_EX_TOOLWINDOW, windowClass, L"", WS_OVERLAPPED | WS_CAPTION | WS_SYSMENU,
            CW_USEDEFAULT, CW_USEDEFAULT, 600, 320, nullptr, nullptr, instance, nullptr);
        if (window)
            footer = CreateWindowExW(0, footerClass, L"", WS_CHILD, 0, 0, 1, 1, window, nullptr, instance, nullptr);
        if (footer)
        {
            auto* tile = SyntheticTile();
            SetWindowLongPtrW(footer, GWLP_USERDATA, reinterpret_cast<LONG_PTR>(tile));
            CircleState circle{};
            circle.tile = tile;
            circle.hostWindow = circle.infoWindow = window;
            circle.currentFileAnimation.identityValid = true;
            circle.currentFileAnimation.fileSize = 48 * MiB;
            circle.currentFileAnimation.displayedPercent = 55;
            g_circles.push_back(circle);

            TransferSummaryState sample{};
            sample.tile = tile;
            sample.bytesValid = sample.itemsValid = sample.currentFileProgressValid = sample.nativeDisplayRateValid = true;
            sample.displayModeKnown = sample.expanded = true;
            sample.completedBytes = 640 * MiB;
            sample.totalBytes = 1000 * MiB;
            sample.currentFileSize = 48 * MiB;
            sample.currentFileCompletedBytes = 27 * MiB;
            sample.completedItems = 22;
            sample.totalItems = 36;
            sample.nativeDisplayRate = 68 * MiB;
            for (int rate : {29, 35, 35, 43, 59, 63, 56, 45, 56, 68, 65, 68})
                sample.nativeRateHistory.push_back(static_cast<double>(rate * MiB));
            g_transferSummaries.push_back(std::move(sample));

            LoadSettings();
            SizeSample(window);
            ShowWindow(window, SW_SHOWNORMAL);
            ReadUpdates(window);
            if (IsWindow(window))
            {
                UpdateSample(window);
                if (SetTimer(window, previewTimer, 40, nullptr))
                {
                    MSG message{};
                    BOOL result = 0;
                    while ((result = GetMessageW(&message, nullptr, 0, 0)) > 0)
                    {
                        TranslateMessage(&message);
                        DispatchMessageW(&message);
                    }
                    exitCode = result == 0 ? static_cast<int>(message.wParam) : 3;
                }
            }
        }
        if (window && IsWindow(window)) DestroyWindow(window);
    }
    ShutdownGlassBufferedPaintApi();
    ShutdownDwmApi();
    Gdiplus::GdiplusShutdown(token);
    return exitCode;
}
