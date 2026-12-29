// Microsoft Store updates for the campus app, with the same rules as SiliconScope's UpdateService.
// Only a copy installed from the Store can update itself; every other copy reports Unsupported. All calls come from Unity's main thread.
#include <windows.h>
#include <shobjidl_core.h>
#include <atomic>
#include <mutex>
#include <algorithm>
#include <winrt/Windows.Foundation.h>
#include <winrt/Windows.Foundation.Collections.h>
#include <winrt/Windows.ApplicationModel.h>
#include <winrt/Windows.Networking.Connectivity.h>
#include <winrt/Windows.Services.Store.h>
using namespace winrt; using namespace Windows::Services::Store; using namespace Windows::Foundation; using namespace Windows::Foundation::Collections;

enum Stage { Unsupported, Idle, Checking, UpToDate, Available, Ready, Downloading, Installing, CheckFailed, Offline, Failed };
static std::atomic<int> stage{ Unsupported }, result{ -1 }, must{ 0 }; static std::atomic<double> progress{ 0 }; static std::atomic<bool> busy{ false };
static std::mutex lock_; static IVectorView<StorePackageUpdate> updates{ nullptr }; static StoreContext context{ nullptr };

static bool Online() { try { auto p = Windows::Networking::Connectivity::NetworkInformation::GetInternetConnectionProfile(); return p && p.GetNetworkConnectivityLevel() == Windows::Networking::Connectivity::NetworkConnectivityLevel::InternetAccess; } catch (...) { return true; } }
static void End(int s) { stage = s; busy = false; }
static void Report(StorePackageUpdateStatus const& p)
{   // 0 to 0.8 while downloading, 0.8 to 1 while installing
    if (!busy) return; double v = std::clamp(p.PackageDownloadProgress, 0.0, 1.0); progress = v; if (p.PackageUpdateState == StorePackageUpdateState::Deploying || v > .8) stage = Installing;
}

extern "C" {
__declspec(dllexport) int __stdcall CampusStoreInit(HWND window)
{
    if (context) return 1;
    try
    {
        if (Windows::ApplicationModel::Package::Current().SignatureKind() != Windows::ApplicationModel::PackageSignatureKind::Store) return 0;
        context = StoreContext::GetDefault(); check_hresult(context.as<IInitializeWithWindow>()->Initialize(window)); stage = Idle; return 1;       // the window owns the Store's dialogs
    }
    catch (...) { context = nullptr; return 0; }
}
__declspec(dllexport) int __stdcall CampusStoreOnline() { return Online(); }
__declspec(dllexport) void __stdcall CampusStoreRead(int* s, int* r, int* m, double* p) { *s = stage; *r = result; *m = must; *p = progress; }

__declspec(dllexport) void __stdcall CampusStoreCheck()
{
    if (!context || busy.exchange(true)) return;
    progress = 0; stage = Checking; if (!Online()) { End(Offline); return; }
    try
    {
        context.GetAppAndOptionalStorePackageUpdatesAsync().Completed([](auto const& op, AsyncStatus st)
        {
            try
            {
                if (st != AsyncStatus::Completed) { End(CheckFailed); return; }
                auto found = op.GetResults(); { std::lock_guard g(lock_); updates = found; }
                int m = 0; for (auto const& u : found) if (u.Mandatory()) m = 1; must = m;
                if (found.Size() == 0) { End(UpToDate); return; }
                if (m || !context.CanSilentlyDownloadStorePackageUpdates()) { End(Available); return; }
                stage = Downloading;       // quietly; installing closes the app, so that always waits for the person
                auto down = context.TrySilentDownloadStorePackageUpdatesAsync(found); down.Progress([](auto const&, StorePackageUpdateStatus const& p) { if (busy) progress = std::clamp(p.PackageDownloadProgress, 0.0, 1.0); });
                down.Completed([](auto const& d, AsyncStatus s2) { try { End(s2 == AsyncStatus::Completed && d.GetResults().OverallState() == StorePackageUpdateState::Completed ? Ready : Available); } catch (...) { End(Available); } });
            }
            catch (...) { End(CheckFailed); }
        });
    }
    catch (...) { End(CheckFailed); }
}

__declspec(dllexport) void __stdcall CampusStoreInstall()
{
    if (!context || busy.exchange(true)) return;
    IVectorView<StorePackageUpdate> list{ nullptr }; { std::lock_guard g(lock_); list = updates; }
    if (!list || list.Size() == 0) { busy = false; CampusStoreCheck(); return; }
    progress = 0; result = -1; stage = Downloading; if (!Online()) { result = 100; End(Failed); return; }
    try
    {
        RegisterApplicationRestart(nullptr, 0);      // lets Windows open the app again after the update
        auto op = context.RequestDownloadAndInstallStorePackageUpdatesAsync(list); op.Progress([](auto const&, StorePackageUpdateStatus const& p) { Report(p); });
        op.Completed([](auto const& d, AsyncStatus st)
        {
            try
            {
                auto state = st == AsyncStatus::Completed ? d.GetResults().OverallState() : StorePackageUpdateState::OtherError; result = (int)state;
                if (state == StorePackageUpdateState::Completed) { { std::lock_guard g(lock_); updates = nullptr; } must = 0; End(UpToDate); } else End(Failed);
            }
            catch (...) { result = (int)StorePackageUpdateState::OtherError; End(Failed); }
        });
    }
    catch (...) { result = (int)StorePackageUpdateState::OtherError; End(Failed); }
}
}
BOOL WINAPI DllMain(HINSTANCE, DWORD, LPVOID) { return TRUE; }
