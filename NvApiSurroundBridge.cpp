#include <windows.h>
#include <wincrypt.h>
#include <iostream>
#include <string>
#include <vector>
#include "nvapi.h"

#pragma comment(lib, "Crypt32.lib")

static const DWORD kMagic = 0x3156534E; // "NSV1"

static std::string ToBase64(const std::vector<unsigned char>& data)
{
    DWORD chars = 0;
    if (!CryptBinaryToStringA(data.data(), (DWORD)data.size(), CRYPT_STRING_BASE64 | CRYPT_STRING_NOCRLF, NULL, &chars)) return "";
    std::vector<char> text(chars);
    if (!CryptBinaryToStringA(data.data(), (DWORD)data.size(), CRYPT_STRING_BASE64 | CRYPT_STRING_NOCRLF, text.data(), &chars)) return "";
    return std::string(text.data());
}

static bool FromBase64(const char* text, std::vector<unsigned char>& data)
{
    DWORD bytes = 0;
    if (!CryptStringToBinaryA(text, 0, CRYPT_STRING_BASE64, NULL, &bytes, NULL, NULL)) return false;
    data.resize(bytes);
    return CryptStringToBinaryA(text, 0, CRYPT_STRING_BASE64, data.data(), &bytes, NULL, NULL) != FALSE;
}

static void PutU32(std::vector<unsigned char>& data, DWORD value)
{
    for (int i = 0; i != 4; ++i) data.push_back((unsigned char)(value >> (i * 8)));
}
static DWORD GetU32(const unsigned char* data)
{
    return (DWORD)data[0] | ((DWORD)data[1] << 8) | ((DWORD)data[2] << 16) | ((DWORD)data[3] << 24);
}
static int Fail(const char* message, NvAPI_Status status = NVAPI_ERROR)
{
    NvAPI_ShortString error = {};
    NvAPI_GetErrorMessage(status, error);
    std::cout << "ERROR " << message << " (" << status << ": " << error << ")" << std::endl;
    return 1;
}

static int Capture()
{
    NvU32 count = 0;
    NvAPI_Status status = NvAPI_Mosaic_EnumDisplayGrids(NULL, &count);
    if (status != NVAPI_OK) return Fail("cannot enumerate NVIDIA display grids", status);
    if (count == 0) return Fail("NVIDIA reported no active display grids", NVAPI_NOT_SUPPORTED);

    std::vector<NV_MOSAIC_GRID_TOPO> grids(count);
    for (NvU32 i = 0; i < count; ++i) grids[i].version = NV_MOSAIC_GRID_TOPO_VER;
    status = NvAPI_Mosaic_EnumDisplayGrids(grids.data(), &count);
    if (status != NVAPI_OK) return Fail("cannot read NVIDIA display grids", status);

    std::vector<unsigned char> saved;
    PutU32(saved, kMagic); PutU32(saved, (DWORD)sizeof(NV_MOSAIC_GRID_TOPO)); PutU32(saved, count);
    const unsigned char* raw = reinterpret_cast<const unsigned char*>(grids.data());
    saved.insert(saved.end(), raw, raw + ((size_t)count * sizeof(NV_MOSAIC_GRID_TOPO)));
    std::string encoded = ToBase64(saved);
    if (encoded.empty()) return Fail("cannot encode the NVIDIA display grids");
    std::cout << "OK " << encoded << std::endl;
    return 0;
}

static bool SameGrid(const NV_MOSAIC_GRID_TOPO& left, const NV_MOSAIC_GRID_TOPO& right)
{
    if (left.rows != right.rows || left.columns != right.columns || left.displayCount != right.displayCount || left.applyWithBezelCorrect != right.applyWithBezelCorrect) return false;
    if (left.displaySettings.width != right.displaySettings.width || left.displaySettings.height != right.displaySettings.height || left.displaySettings.bpp != right.displaySettings.bpp || left.displaySettings.freq != right.displaySettings.freq) return false;
    for (NvU32 i = 0; i < left.displayCount; ++i)
        if (left.displays[i].displayId != right.displays[i].displayId || left.displays[i].overlapX != right.displays[i].overlapX || left.displays[i].overlapY != right.displays[i].overlapY || left.displays[i].rotation != right.displays[i].rotation) return false;
    return true;
}

static bool RequestedGridsAreActive(const std::vector<NV_MOSAIC_GRID_TOPO>& requested)
{
    NvU32 count = 0;
    if (NvAPI_Mosaic_EnumDisplayGrids(NULL, &count) != NVAPI_OK || count != requested.size()) return false;
    std::vector<NV_MOSAIC_GRID_TOPO> active(count);
    for (NvU32 i = 0; i < count; ++i) active[i].version = NV_MOSAIC_GRID_TOPO_VER;
    if (NvAPI_Mosaic_EnumDisplayGrids(active.data(), &count) != NVAPI_OK || count != requested.size()) return false;
    std::vector<bool> matched(active.size(), false);
    for (size_t i = 0; i < requested.size(); ++i) {
        bool found = false;
        for (size_t j = 0; j < active.size(); ++j) if (!matched[j] && SameGrid(requested[i], active[j])) { matched[j] = true; found = true; break; }
        if (!found) return false;
    }
    return true;
}

static bool WaitForRequestedGrids(const std::vector<NV_MOSAIC_GRID_TOPO>& requested, DWORD timeoutMilliseconds)
{
    ULONGLONG started = GetTickCount64();
    do { if (RequestedGridsAreActive(requested)) return true; Sleep(250); } while (GetTickCount64() - started < timeoutMilliseconds);
    return false;
}

static int Apply(const char* encoded)
{
    std::vector<unsigned char> saved;
    if (!FromBase64(encoded, saved) || saved.size() < 12) return Fail("invalid saved NVIDIA topology");
    DWORD magic = GetU32(saved.data()), structSize = GetU32(saved.data() + 4), count = GetU32(saved.data() + 8);
    if (magic != kMagic || structSize != sizeof(NV_MOSAIC_GRID_TOPO) || count == 0 || count > 32 || saved.size() != 12 + ((size_t)count * structSize)) return Fail("incompatible saved NVIDIA topology");

    std::vector<NV_MOSAIC_GRID_TOPO> grids(count);
    memcpy(grids.data(), saved.data() + 12, (size_t)count * sizeof(NV_MOSAIC_GRID_TOPO));
    std::vector<NV_MOSAIC_DISPLAY_TOPO_STATUS> topologyStatus(count);
    for (DWORD i = 0; i < count; ++i) topologyStatus[i].version = NV_MOSAIC_DISPLAY_TOPO_STATUS_VER;
    NvAPI_Status status = NvAPI_Mosaic_ValidateDisplayGrids(0, grids.data(), topologyStatus.data(), count);
    if (status != NVAPI_OK) return Fail("saved NVIDIA topology is no longer valid", status);
    for (DWORD i = 0; i < count; ++i) if (topologyStatus[i].errorFlags != 0) return Fail("saved NVIDIA topology has a display or GPU validation error", NVAPI_TOPO_NOT_POSSIBLE);

    status = NvAPI_Mosaic_SetDisplayGrids(grids.data(), count, 0);
    // The driver may finish a topology-changing mode set after returning NVAPI_TIMEOUT.
    // Do not declare failure until the requested physical display grid has had time to appear.
    if (status != NVAPI_OK && status != NVAPI_TIMEOUT) return Fail("NVIDIA refused the requested Surround topology", status);
    if (!WaitForRequestedGrids(grids, 30000)) return Fail("the requested Surround topology did not become active within 30 seconds", status == NVAPI_OK ? NVAPI_TIMEOUT : status);
    std::cout << "OK" << std::endl;
    return 0;
}

int main(int argc, char** argv)
{
    if (argc < 2 || (strcmp(argv[1], "capture") != 0 && strcmp(argv[1], "apply") != 0)) { std::cout << "ERROR usage: NvApiSurroundBridge capture|apply <saved-topology>" << std::endl; return 2; }
    NvAPI_Status status = NvAPI_Initialize();
    if (status != NVAPI_OK) return Fail("could not initialize NVIDIA driver API", status);
    int result = strcmp(argv[1], "capture") == 0 ? Capture() : (argc == 3 ? Apply(argv[2]) : Fail("missing saved NVIDIA topology"));
    NvAPI_Unload();
    return result;
}
