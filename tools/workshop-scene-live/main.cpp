// SPDX-License-Identifier: GPL-2.0-only
// Separate experimental companion using WPE Baker's GPL scene engine.
#define NOMINMAX
#include <windows.h>
#include <shellapi.h>
#include <fcntl.h>
#include <io.h>
#include <cstdio>
#include <chrono>
#include <thread>
#include <filesystem>
#include <CLI11.hpp>
#include <new>
#include "JsonNlohmann.hpp"
import rstd;
import rstd.cppstd;
import rstd.log;
import wescene.offline_session;
using namespace rstd::prelude;
using namespace rstd::literals;
struct LiveLogger {
    rstd::log::EnvLogger sink { "warn"_str };
    mutable std::atomic<unsigned> lines { 0 };
    mutable std::atomic<unsigned> errors { 0 };
    bool enabled(const rstd::log::Metadata& m) const { return sink.enabled(m); }
    void log(const rstd::log::Record& r) const { if (r.lvl() == rstd::log::Level::Error) errors.fetch_add(1); if (lines.fetch_add(1) < 100) sink.log(r); }
    void flush() const { sink.flush(); }
};
namespace rstd {
template<> struct Impl<log::Log, LiveLogger> : ImplBase<LiveLogger> {
    bool enabled(log::Metadata const& v) const { return this->self().enabled(v); }
    void log(log::Record const& v) const { this->self().log(v); }
    void flush() const { this->self().flush(); }
};
}
int main(int argc, char** argv) {
    try {
        LiveLogger logger;
        rstd::log::set_logger(logger);
        rstd::log::set_max_level(rstd::log::LevelFilter::Warn);
        std::string scene, assets;
        bool properties_stdin = false;
        unsigned width = 640, height = 360, fps = 30;
        double epoch_ms = std::chrono::duration<double,std::milli>(std::chrono::system_clock::now().time_since_epoch()).count();
        CLI::App app { "MayBi separate experimental live scene companion" };
        app.add_option("--scene", scene)->required();
        app.add_option("--assets", assets);
        app.add_option("--width", width)->check(CLI::Range(16u, 8192u));
        app.add_option("--height", height)->check(CLI::Range(16u, 8192u));
        app.add_option("--fps", fps)->check(CLI::Range(1u, 120u));
        app.add_flag("--properties-stdin", properties_stdin, "Read one bounded author-property JSON object from stdin before starting");
        app.add_option("--epoch-ms", epoch_ms, "Fixed clock origin for repeatable isolated diagnostics")->check(CLI::Range(0.0, 32503680000000.0));
        int wideCount = 0;
        auto** wide = CommandLineToArgvW(GetCommandLineW(), &wideCount);
        if (!wide) throw std::runtime_error("command line unavailable");
        std::vector<std::string> args;
        for (int i = 0; i < wideCount; ++i) {
            const int bytes = WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, wide[i], -1, nullptr, 0, nullptr, nullptr);
            if (bytes <= 0) { LocalFree(wide); throw std::runtime_error("invalid command-line Unicode"); }
            std::string value(bytes, '\0');
            WideCharToMultiByte(CP_UTF8, WC_ERR_INVALID_CHARS, wide[i], -1, value.data(), bytes, nullptr, nullptr);
            value.pop_back(); args.push_back(std::move(value));
        }
        LocalFree(wide);
        std::vector<const char*> pointers;
        for (const auto& arg : args) pointers.push_back(arg.c_str());
        app.parse(static_cast<int>(pointers.size()), pointers.data());
        if (_setmode(_fileno(stdout), _O_BINARY) < 0) throw std::runtime_error("binary stdout unavailable");
        setvbuf(stdout, nullptr, _IONBF, 0);
        owe::SessionConfig config;
        config.source_pkg_path = scene;
        if (assets.empty()) {
            const auto parent = std::filesystem::u8path(scene).parent_path().generic_u8string();
            assets.assign(reinterpret_cast<const char*>(parent.data()), parent.size());
        }
        config.assets_dir = assets;
        config.cache_dir = ""; // no shader/pipeline cache persisted by this host
        config.muted = true;
        if (properties_stdin) {
            // This pipe accepts data only. Do not interpret paths, commands, HTML,
            // or script supplied by a property as host actions.
            std::string json;
            for (int c; (c = fgetc(stdin)) != EOF && c != '\n';) {
                if (json.size() >= 48 * 1024) throw std::runtime_error("scene properties exceed 48 KiB");
                json.push_back(static_cast<char>(c));
            }
            auto parsed = owe::ParseNJson(json);
            if (parsed.is_err()) throw std::runtime_error("invalid scene property JSON");
            config.user_properties = parsed.unwrap();
            if (!config.user_properties.is_object() || config.user_properties.size() > 512)
                throw std::runtime_error("scene properties must be a bounded object");
            for (const auto& [key, value] : config.user_properties.items()) {
                if (key.empty() || key.size() > 256 ||
                    !(value.is_boolean() || value.is_number() || value.is_string()) ||
                    (value.is_string() && value.get_ref<const std::string&>().size() > 16384))
                    throw std::runtime_error("unsupported scene property value");
            }
        }
        owe::RenderInitInfo info;
        info.width = static_cast<uint16_t>(width);
        info.height = static_cast<uint16_t>(height);
        info.max_readback_bytes = uint64_t(width) * height * 4;
        info.borrow_cpu_readback = true;
        owe::OfflineOptions options;
        options.fps_num = fps; options.fps_den = 1;
        options.epoch_ms = epoch_ms;
        owe::OfflineSession session;
        if (!session.init(std::move(config), std::move(info), options)) throw std::runtime_error(session.error());
        if (logger.errors.load()) throw std::runtime_error("renderer reported initialization errors");
        std::vector<uint8_t> bgra(uint64_t(width) * height * 4);
        const double dt = 1.0 / fps;
        auto deadline = std::chrono::steady_clock::now();
        const auto period = std::chrono::duration_cast<std::chrono::steady_clock::duration>(std::chrono::duration<double>(dt));
        for (uint64_t n = 0;; ++n) {
            if (!session.step(n, dt)) throw std::runtime_error(session.error());
            if (logger.errors.load() || !session.sourceScriptErrors().empty()) throw std::runtime_error("renderer or scene script reported errors");
            {
                const auto& frame = session.readback();
                const auto rgba = frame.pixelBytes();
                if (frame.width != width || frame.height != height || frame.row_pitch < width * 4 || rgba.size() < uint64_t(frame.row_pitch) * height)
                    throw std::runtime_error("unexpected scene frame layout");
                for (size_t y = 0; y < height; ++y)
                    for (size_t x = 0; x < width; ++x) {
                        const size_t src = y * frame.row_pitch + x * 4, dst = (y * width + x) * 4;
                        bgra[dst] = rgba[src+2]; bgra[dst+1] = rgba[src+1]; bgra[dst+2] = rgba[src]; bgra[dst+3] = rgba[src+3];
                    }
            }
            // Release the mapped frame before the output pipe can block.
            if (!session.releaseBorrowedPixels()) throw std::runtime_error("could not release borrowed scene frame");
            if (fwrite(bgra.data(), 1, bgra.size(), stdout) != bgra.size()) return 0;
            deadline += period;
            const auto now = std::chrono::steady_clock::now();
            if (deadline < now) deadline = now; // bounded catch-up, no burst backlog
            std::this_thread::sleep_until(deadline);
        }
    } catch (const std::exception& e) {
        fprintf(stderr, "MayBi live: %.2048s\n", e.what());
        return 1;
    }
}
