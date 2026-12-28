#include <windows.h>
#include <roapi.h>
#include <algorithm>
#include <filesystem>
#include <iostream>
#include <map>
#include <memory>
#include <string>
#include <string_view>
#include <vector>
#include <wrl/wrappers/corewrappers.h>
#include <nlohmann/json.hpp>

#include "lvt_api.h"
#include "module_util.h"
#include "ExplorerNavigationStyle.h"

namespace {
using Json = nlohmann::json;
namespace fs = std::filesystem;
using Microsoft::WRL::Wrappers::HandleT;
using Microsoft::WRL::Wrappers::HandleTraits::HANDLENullTraits;
using Handle = HandleT<HANDLENullTraits>;

struct Rule {
    const char* name;
    const char* className;
    const char* parent;
    const char* color;
    bool multiple = false;
};

constexpr Rule rules[] = {
    {"TabViewItem", "Microsoft.UI.Xaml.Controls.TabViewItem", "TabView", "#FF575E63", true},
    {"NormalModeGrid", "Microsoft.UI.Xaml.Controls.Grid", "AddressBarControl", "#FF464C50"},
    {"FileExplorerCommandBar", "Microsoft.UI.Xaml.Controls.CommandBar", "CommandBarControl", "#FF34383D"}
};

struct ExplorerWindow {
    HWND handle = nullptr;
    DWORD pid = 0;
};

std::wstring processPath(HANDLE process)
{
    std::wstring path(32768, L'\0');
    DWORD length = static_cast<DWORD>(path.size());
    if (!QueryFullProcessImageNameW(process, 0, path.data(), &length))
        return {};
    path.resize(length);
    return path;
}

bool equalPath(const fs::path& first, const fs::path& second)
{
    return _wcsicmp(first.c_str(), second.c_str()) == 0;
}

fs::path windowsExplorer()
{
    wchar_t directory[MAX_PATH]{};
    const UINT length = GetWindowsDirectoryW(directory, ARRAYSIZE(directory));
    return length && length < ARRAYSIZE(directory) ? fs::path(directory) / L"explorer.exe" : fs::path{};
}

bool sameUser(HANDLE process)
{
    HANDLE rawCurrent = nullptr, rawTarget = nullptr;
    if (!OpenProcessToken(GetCurrentProcess(), TOKEN_QUERY, &rawCurrent))
        return false;
    Handle current(rawCurrent);
    if (!OpenProcessToken(process, TOKEN_QUERY, &rawTarget))
        return false;
    Handle target(rawTarget);
    auto user = [](HANDLE token) {
        DWORD length = 0;
        GetTokenInformation(token, TokenUser, nullptr, 0, &length);
        std::vector<BYTE> bytes(length);
        if (!length || !GetTokenInformation(token, TokenUser, bytes.data(), length, &length))
            bytes.clear();
        return bytes;
    };
    const auto caller = user(current.Get());
    const auto owner = user(target.Get());
    return !caller.empty() && !owner.empty() &&
        EqualSid(reinterpret_cast<const TOKEN_USER*>(caller.data())->User.Sid,
                 reinterpret_cast<const TOKEN_USER*>(owner.data())->User.Sid);
}

bool verifiedVersion()
{
    DWORD build = 0, revision = 0;
    DWORD size = sizeof(revision);
    wchar_t text[32]{};
    constexpr auto version = L"SOFTWARE\\Microsoft\\Windows NT\\CurrentVersion";
    DWORD textSize = sizeof(text);
    if (RegGetValueW(HKEY_LOCAL_MACHINE, version, L"CurrentBuildNumber",
                     RRF_RT_REG_SZ | RRF_SUBKEY_WOW6464KEY, nullptr, text, &textSize) != ERROR_SUCCESS)
        return false;
    build = wcstoul(text, nullptr, 10);
    return build == 26300 &&
        RegGetValueW(HKEY_LOCAL_MACHINE, version, L"UBR", RRF_RT_REG_DWORD | RRF_SUBKEY_WOW6464KEY,
                     nullptr, &revision, &size) == ERROR_SUCCESS &&
        revision == 9974;
}

bool supportsColors()
{
    HIGHCONTRASTW contrast{sizeof(contrast)};
    if (!SystemParametersInfoW(SPI_GETHIGHCONTRAST, sizeof(contrast), &contrast, 0) ||
        (contrast.dwFlags & HCF_HIGHCONTRASTON))
        return false;
    DWORD light = 0;
    DWORD size = sizeof(light);
    constexpr auto personalize = L"Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize";
    const auto read = RegGetValueW(HKEY_CURRENT_USER, personalize, L"AppsUseLightTheme",
                                   RRF_RT_REG_DWORD, nullptr, &light, &size);
    return read == ERROR_FILE_NOT_FOUND || (read == ERROR_SUCCESS && light == 0);
}

ExplorerWindow checkWindow(HWND window, bool visible = true)
{
    wchar_t className[64]{};
    if (!IsWindow(window) || (visible && !IsWindowVisible(window)) || GetWindow(window, GW_OWNER) ||
        !GetClassNameW(window, className, ARRAYSIZE(className)) || wcscmp(className, L"CabinetWClass"))
        return {};
    DWORD pid = 0, shell = 0;
    GetWindowThreadProcessId(window, &pid);
    GetWindowThreadProcessId(GetShellWindow(), &shell);
    if (!pid || pid == shell)
        return {};
    Handle process(OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, FALSE, pid));
    if (!process.IsValid() || !equalPath(processPath(process.Get()), windowsExplorer()) || !sameUser(process.Get()))
        return {};
    DWORD callerSession = 0, targetSession = 0;
    if (!ProcessIdToSessionId(GetCurrentProcessId(), &callerSession) ||
        !ProcessIdToSessionId(pid, &targetSession) || callerSession != targetSession)
        return {};
    return {window, pid};
}

bool isFixture(HWND window)
{
    wchar_t title[384]{};
    return GetWindowTextW(window, title, ARRAYSIZE(title)) &&
        std::wstring_view(title).starts_with(L"MayBi style ");
}

std::string keyOf(const Json& node)
{
    const auto properties = node.value("properties", Json::object());
    return properties.value("name", node.value("type", std::string{}));
}

void findElements(const Json& node, const Rule& rule, bool underParent, std::vector<std::string>& elements,
                  bool visible = true)
{
    const auto name = keyOf(node);
    if (underParent && name == rule.name && node.value("className", "") == rule.className &&
        node.value("framework", "") == "winui3" && node.contains("key")) {
        const auto bounds = node.value("bounds", Json::object());
        if (!visible || (bounds.value("width", 0) > 0 && bounds.value("height", 0) > 0))
            elements.push_back(node.at("key").get<std::string>());
    }
    for (const auto& child : node.value("children", Json::array()))
        findElements(child, rule, underParent || name == rule.parent, elements, visible);
}

Json call(const char* method, const Json& args, bool change = false)
{
    char* raw = nullptr;
    const auto payload = args.dump();
    const int status = lvt_api_call(method, payload.c_str(), change ? 1 : 0, &raw);
    const std::unique_ptr<char, decltype(&lvt_api_free)> response(raw, lvt_api_free);
    if (!response)
        throw std::runtime_error("Missing diagnostics reply.");
    auto result = Json::parse(response.get());
    if (status || !result.value("ok", true))
        throw std::runtime_error(result.value("error", "Explorer diagnostics failed."));
    return result;
}

struct Brush {
    std::string descriptor;
    std::string value;
    std::string source;
    bool writable = false;
};

enum class ApplyResult { Applied, Refused, RestoreUnconfirmed };

Brush background(const std::string& session, const std::string& element)
{
    const auto result = call("get_editable_properties", {{"session", session}, {"element", element}});
    for (const auto& descriptor : result.at("descriptors")) {
        if (descriptor.value("name", "") != "Background")
            continue;
        const auto id = descriptor.at("descriptorId").get<std::string>();
        for (const auto& current : result.at("values")) {
            if (current.value("descriptorId", "") == id)
                return {id, current.value("value", ""), current.value("source", ""),
                        descriptor.value("writable", false) && descriptor.value("supportsClear", false)};
        }
    }
    throw std::runtime_error("Explorer background property is unavailable.");
}

class Theme {
public:
    explicit Theme(ExplorerWindow window) : window_(window), navigation_(window.handle, window.pid) {}
    Theme(const Theme&) = delete;
    Theme& operator=(const Theme&) = delete;
    ~Theme() { restore(); }

    ApplyResult apply()
    {
        try {
            if (checkWindow(window_.handle).pid != window_.pid)
                return ApplyResult::Refused;
            session_ = call("connect", {{"hwnd", std::to_string(reinterpret_cast<UINT_PTR>(window_.handle))},
                                        {"mode", "visual"}}).at("session").get<std::string>();
            const auto tree = call("get_visual_tree", {{"session", session_}, {"fast", true}}).at("root");
            struct Pending {
                std::string element;
                const Rule* rule;
                Brush original;
            };
            std::vector<Pending> pending;
            for (const auto& rule : rules) {
                std::vector<std::string> matches;
                findElements(tree, rule, false, matches);
                if (matches.empty() || (!rule.multiple && matches.size() != 1) || matches.size() > 100)
                    throw std::runtime_error("File Explorer layout does not match the supported version.");
                for (const auto& element : matches) {
                    auto original = background(session_, element);
                    if (!original.writable || original.value == rule.color)
                        throw std::runtime_error("File Explorer surface has an incompatible style.");
                    pending.push_back({element, &rule, std::move(original)});
                }
            }
            for (const auto& item : pending) {
                auto current = background(session_, item.element);
                if (item.rule->multiple && current.value == item.rule->color && current.source == "Local")
                    continue;
                if (!current.writable || current.value != item.original.value || current.source != item.original.source)
                    throw std::runtime_error("File Explorer style changed while applying.");
                changes_.push_back({item.element, item.original, item.rule->color, item.rule->multiple});
                call("set_property", {{"session", session_}, {"element", item.element},
                     {"descriptorId", current.descriptor}, {"value", item.rule->color}}, true);
                if (background(session_, item.element).value != item.rule->color)
                    throw std::runtime_error("File Explorer style could not be read back.");
            }
            if (!navigation_.refresh())
                throw std::runtime_error("File Explorer navigation background could not be read back.");
            return ApplyResult::Applied;
        } catch (const std::exception& error) {
            std::cerr << error.what() << '\n';
            return restore() ? ApplyResult::Refused : ApplyResult::RestoreUnconfirmed;
        }
    }

    bool restore() noexcept
    {
        bool result = navigation_.restore();
        if (session_.empty())
            return result;
        if (checkWindow(window_.handle, false).pid == window_.pid) {
            for (auto it = changes_.rbegin(); it != changes_.rend(); ++it) {
                try {
                    const auto current = background(session_, it->element);
                    if (current.value == it->color && current.source == "Local")
                        call("clear_property", {{"session", session_}, {"element", it->element},
                             {"descriptorId", current.descriptor}}, true);
                    const auto restored = background(session_, it->element);
                    result = (restored.value == it->previous.value && restored.source == it->previous.source) && result;
                } catch (const std::exception&) {
                    // A closed tab may no longer have an element handle. The library
                    // also cleans up any surviving tabs when it disconnects.
                    if (!it->tab)
                        result = false;
                }
            }
            if (std::any_of(changes_.begin(), changes_.end(), [](const Change& change) { return change.tab; }))
                result = restoreLiveTabs() && result;
        } else if (IsWindow(window_.handle)) {
            DWORD current = 0;
            GetWindowThreadProcessId(window_.handle, &current);
            if (current == window_.pid) result = false;
        }
        try { call("disconnect", {{"session", session_}}); }
        catch (const std::exception&) { result = false; }
        changes_.clear();
        session_.clear();
        return result;
    }

    ExplorerWindow window() const { return window_; }
    bool refreshNavigation() noexcept { return navigation_.refresh(); }

private:
    bool restoreLiveTabs() noexcept
    {
        try {
            const auto tree = call("get_visual_tree", {{"session", session_}, {"fast", true}}).at("root");
            const auto& rule = rules[0];
            std::vector<std::string> tabs;
            findElements(tree, rule, false, tabs, false);
            if (tabs.empty()) return false;
            for (const auto& element : tabs) {
                const auto current = background(session_, element);
                if (current.value == rule.color && current.source == "Local")
                    call("clear_property", {{"session", session_}, {"element", element},
                         {"descriptorId", current.descriptor}}, true);
            }
            for (const auto& element : tabs) {
                const auto current = background(session_, element);
                if (current.value == rule.color && current.source == "Local")
                    return false;
            }
            return true;
        } catch (const std::exception& error) {
            std::cerr << error.what() << '\n';
            return false;
        }
    }

    struct Change {
        std::string element;
        Brush previous;
        std::string color;
        bool tab;
    };
    ExplorerWindow window_;
    maybi::explorer::NavigationStyle navigation_;
    std::string session_;
    std::vector<Change> changes_;
};

bool restoreRequested(HANDLE input)
{
    DWORD ready = 0;
    if (!PeekNamedPipe(input, nullptr, 0, nullptr, &ready, nullptr))
        return true;
    if (!ready)
        return false;
    char buffer[32]{};
    DWORD read = 0;
    if (!ReadFile(input, buffer, sizeof(buffer), &read, nullptr) || !read)
        return true;
    return true; // The controller writes to this pipe only to request restoration.
}

BOOL CALLBACK collectExplorer(HWND window, LPARAM context)
{
    auto* candidates = reinterpret_cast<std::vector<ExplorerWindow>*>(context);
    if (const auto candidate = checkWindow(window); candidate.pid)
        candidates->push_back(candidate);
    return TRUE;
}

int run(HANDLE parent, HWND fixture)
{
    const auto input = GetStdHandle(STD_INPUT_HANDLE);
    if (GetFileType(input) != FILE_TYPE_PIPE) {
        std::cout << "ERROR" << std::endl;
        return 2;
    }
    std::cout << "READY" << std::endl;
    std::map<DWORD, std::unique_ptr<Theme>> themes;
    std::map<DWORD, ULONGLONG> retries;
    bool active = false;
    bool first = true;
    bool stopping = false;
    bool restored = true;
    bool unsupportedTheme = false;
    while (!stopping && WaitForSingleObject(parent, 0) == WAIT_TIMEOUT && !restoreRequested(input)) {
        if (!supportsColors()) {
            unsupportedTheme = true;
            break;
        }
        for (auto it = themes.begin(); it != themes.end();) {
            if (checkWindow(it->second->window().handle).pid == it->first) {
                if (!it->second->refreshNavigation()) {
                    restored = it->second->restore() && restored;
                    retries[it->first] = GetTickCount64() + 9000;
                    it = themes.erase(it);
                } else {
                    ++it;
                }
            } else {
                restored = it->second->restore() && restored;
                it = themes.erase(it);
            }
        }
        if (!restored) break;
        std::vector<ExplorerWindow> candidates;
        if (fixture) {
            if (auto window = checkWindow(fixture); window.pid)
                candidates.push_back(window);
        } else {
            EnumWindows(collectExplorer, reinterpret_cast<LPARAM>(&candidates));
        }
        const auto now = GetTickCount64();
        for (const auto candidate : candidates) {
            if (themes.contains(candidate.pid) || retries[candidate.pid] > now)
                continue;
            if (restoreRequested(input)) {
                stopping = true;
                break;
            }
            auto theme = std::make_unique<Theme>(candidate);
            const auto result = theme->apply();
            if (result == ApplyResult::RestoreUnconfirmed) {
                restored = false;
                stopping = true;
                break;
            } else if (result == ApplyResult::Applied) {
                themes.emplace(candidate.pid, std::move(theme));
            } else {
                retries[candidate.pid] = now + 9000;
            }
        }
        const bool enabled = !themes.empty();
        if (first || enabled != active) {
            std::cout << (enabled ? "ACTIVE" : "WAITING") << std::endl;
            first = false;
            active = enabled;
        }
        if (!stopping) WaitForSingleObject(parent, 650);
    }
    for (const auto& [pid, theme] : themes)
        restored = theme->restore() && restored;
    std::cout << (!restored ? "ERROR" : unsupportedTheme ? "THEME_UNAVAILABLE" : "RESTORED") << std::endl;
    return restored && !unsupportedTheme ? 0 : 1;
}
}

int wmain(int argc, wchar_t** argv)
{
    const auto refuse = [] {
        std::cout << "ERROR" << std::endl;
        return 2;
    };
    if ((argc != 3 && argc != 5) || std::wstring_view(argv[1]) != L"--parent" ||
        (argc == 5 && std::wstring_view(argv[3]) != L"--fixture-window"))
        return refuse();
    if (!verifiedVersion()) {
        std::cout << "UNSUPPORTED" << std::endl;
        return 2;
    }
    if (!supportsColors()) {
        std::cout << "THEME_UNAVAILABLE" << std::endl;
        return 2;
    }
    const DWORD parentId = wcstoul(argv[2], nullptr, 10);
    Handle parent(OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, FALSE, parentId));
    const auto fixture = argc == 5 ? reinterpret_cast<HWND>(
        static_cast<UINT_PTR>(_wcstoui64(argv[4], nullptr, 10))) : nullptr;
    if (!parent.IsValid() || (argc == 5 && (!fixture || !isFixture(fixture) || !checkWindow(fixture).pid)) ||
        (argc == 3 && _wcsicmp(fs::path(processPath(parent.Get())).filename().c_str(), L"MayBi.exe") != 0))
        return refuse();
    Handle guard(CreateMutexW(nullptr, TRUE, L"Local\\MayBi.ExplorerStyle"));
    if (!guard.IsValid() || GetLastError() == ERROR_ALREADY_EXISTS)
        return refuse();
    wchar_t executable[32768]{};
    const DWORD length = GetModuleFileNameW(nullptr, executable, ARRAYSIZE(executable));
    if (!length || length >= ARRAYSIZE(executable))
        return refuse();
    lvt::set_tap_directory(fs::path(executable).parent_path().wstring());
    if (FAILED(RoInitialize(RO_INIT_MULTITHREADED)))
        return refuse();
    const int status = run(parent.Get(), fixture);
    RoUninitialize();
    return status;
}
