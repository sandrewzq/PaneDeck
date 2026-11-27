#ifndef PANEDECK_NATIVE_H
#define PANEDECK_NATIVE_H

#include <stdint.h>

#ifdef __cplusplus
extern "C" {
#endif

/// ABI version. C# must reject unknown major versions.
int32_t pd_abi_version(void);

/// PNG icon for a file path, base64-encoded. Free with pd_free_string.
char *pd_icon_for_path(const char *path);

/// Frees a string returned by this library. NULL is safe.
void pd_free_string(char *value);

/// Volume available capacity in bytes, or -1 on failure.
int64_t pd_free_bytes(const char *path);

/// Moves an item to Trash. 0 = success, 1 = bad argument, 2 = system failure.
int32_t pd_trash_item(const char *path);

/// Moves an item to Trash and returns the resulting path, or NULL. Free with pd_free_string.
char *pd_trash_item_path(const char *path);

#ifdef __cplusplus
}
#endif

#endif
