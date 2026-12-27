#include <gio/gdesktopappinfo.h>
#include <string.h>

#define SCHEME "x-scheme-handler/osu"
#define APP_ID "io.github.frankhjwx.FruitsAtelier.desktop"

int fa_trash_item(const char *path) {
    g_autoptr(GFile) file = g_file_new_for_path(path);
    return g_file_trash(file, NULL, NULL);
}
int fa_is_default(void) {
    g_autoptr(GAppInfo) app = g_app_info_get_default_for_uri_scheme("osu");
    return app && !g_strcmp0(g_app_info_get_id(app), APP_ID);
}
int fa_set_default(const char *id) {
    g_autoptr(GDesktopAppInfo) app = g_desktop_app_info_new(id);
    return app && g_app_info_set_as_default_for_type(G_APP_INFO(app), SCHEME, NULL);
}
static gboolean fallback(GAppInfo *app) {
    const char *id = g_app_info_get_id(app);
    return id && strcmp(id, APP_ID) && G_IS_DESKTOP_APP_INFO(app) && g_app_info_supports_uris(app);
}
void fa_discover(void (*visit)(const char *, const char *, const char *)) {
    GList *list = g_app_info_get_all_for_type(SCHEME);
    for (GList *entry = list; entry; entry = entry->next) {
        GAppInfo *app = entry->data;
        if (fallback(app))
            visit(g_app_info_get_id(app), g_app_info_get_display_name(app),
                  g_desktop_app_info_get_filename(G_DESKTOP_APP_INFO(app)));
    }
    g_list_free_full(list, g_object_unref);
}
int fa_fallback(const char *id, const char *uri) {
    g_autoptr(GDesktopAppInfo) desktop = g_desktop_app_info_new(id);
    if (!desktop || !fallback(G_APP_INFO(desktop))) return 0;
    const char *const *types = g_app_info_get_supported_types(G_APP_INFO(desktop));
    if (!types || !g_strv_contains(types, SCHEME)) return 0;
    if (!uri) return 1;
    GList item = { .data = (gpointer)uri };
    return g_app_info_launch_uris(G_APP_INFO(desktop), &item, NULL, NULL);
}
