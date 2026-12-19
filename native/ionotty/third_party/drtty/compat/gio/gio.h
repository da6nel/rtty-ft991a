/* gio.h — GResource for the built-in weights only (see glue.c). Not GIO.
 * Part of IonoTTY. GPL-3.0-or-later. */
#ifndef IONOTTY_GIO_SHIM_H
#define IONOTTY_GIO_SHIM_H
#include <glib.h>
typedef struct GResource GResource;
typedef struct { const guint8 *data; gsize len; } GBytes;
#define G_RESOURCE_LOOKUP_FLAGS_NONE 0
GBytes *g_resource_lookup_data(GResource *r, const char *path, int flags, GError **error);
const void *g_bytes_get_data(GBytes *b, gsize *len);
void g_bytes_unref(GBytes *b);
#endif
