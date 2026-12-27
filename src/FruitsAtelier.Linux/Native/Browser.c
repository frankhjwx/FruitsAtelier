#include <gtk/gtk.h>
#include <gdk/gdkx.h>
#include <webkit2/webkit2.h>
#include <stdio.h>
#include <string.h>

static GtkWidget *window;
static WebKitWebView *view;
static Window parent, editor;
static Display *display;
static gboolean failed;

static gboolean valid(const char *s) {
    return s && strlen(s) <= 32768 && !strpbrk(s, "\r\n\t");
}
static gboolean website(const char *s) {
    return valid(s) && (g_str_has_prefix(s, "https://") || g_str_has_prefix(s, "http://"));
}
static void state(void) {
    const char *page = webkit_web_view_get_uri(view);
    int flags = (webkit_web_view_can_go_back(view) ? 1 : 0) |
        (webkit_web_view_can_go_forward(view) ? 2 : 0) |
        (webkit_web_view_is_loading(view) ? 4 : 0) | (failed ? 8 : 0);
    g_print("state\t%d\t%s\n", flags, website(page) ? page : "");
}
static void notify(GObject *object, GParamSpec *property, gpointer data) {
    (void)object; (void)property; (void)data;
    state();
}
static void changed(WebKitWebView *web, WebKitLoadEvent event, gpointer data) {
    (void)web; (void)data;
    if (event == WEBKIT_LOAD_STARTED) failed = FALSE;
    state();
}
static gboolean failure(WebKitWebView *web, WebKitLoadEvent event, const char *url, GError *error, gpointer data) {
    (void)web; (void)event; (void)url; (void)data;
    if (!g_error_matches(error, WEBKIT_NETWORK_ERROR, WEBKIT_NETWORK_ERROR_CANCELLED)) {
        failed = TRUE;
        state();
    }
    return TRUE;
}
static void terminated(WebKitWebView *web, WebKitWebProcessTerminationReason reason, gpointer data) {
    (void)web; (void)reason; (void)data;
    failed = TRUE;
    state();
}
static gboolean policy(WebKitWebView *web, WebKitPolicyDecision *decision, WebKitPolicyDecisionType type, gpointer data) {
    (void)data;
    if (type != WEBKIT_POLICY_DECISION_TYPE_NAVIGATION_ACTION &&
        type != WEBKIT_POLICY_DECISION_TYPE_NEW_WINDOW_ACTION) return FALSE;
    WebKitNavigationAction *action = webkit_navigation_policy_decision_get_navigation_action(
        WEBKIT_NAVIGATION_POLICY_DECISION(decision));
    const char *uri = webkit_uri_request_get_uri(webkit_navigation_action_get_request(action));
    const char *page = webkit_web_view_get_uri(web);
    gboolean clicked = webkit_navigation_action_is_user_gesture(action);
    if (clicked && valid(uri) && !g_ascii_strncasecmp(uri, "osu://edit/", 11) &&
        valid(page) && g_str_has_prefix(page, "https://osu.ppy.sh/"))
        g_print("edit\t%s\t%s\n", uri, page);
    if (website(uri) && type == WEBKIT_POLICY_DECISION_TYPE_NAVIGATION_ACTION) return FALSE;
    if (website(uri) && clicked) webkit_web_view_load_uri(web, uri);
    webkit_policy_decision_ignore(decision);
    return TRUE;
}

static void resize(int width, int height) {
    int scale = gtk_widget_get_scale_factor(window);
    gtk_window_resize(GTK_WINDOW(window), MAX(1, width / scale), MAX(1, height / scale));
}
static GdkFilterReturn configure(GdkXEvent *raw, GdkEvent *event, gpointer data) {
    (void)event; (void)data;
    XEvent *x = raw;
    if (x->xany.window == parent) {
        if (x->type == ConfigureNotify) resize(x->xconfigure.width, x->xconfigure.height);
        if (x->type == DestroyNotify) gtk_main_quit();
    }
    return GDK_FILTER_CONTINUE;
}
static gboolean focus(GtkWidget *widget, GdkEventButton *event, gpointer data) {
    (void)event; (void)data;
    XSetInputFocus(display, GDK_WINDOW_XID(gtk_widget_get_window(window)), RevertToParent, CurrentTime);
    gtk_widget_grab_focus(widget);
    return FALSE;
}
static gboolean command(GIOChannel *channel, GIOCondition condition, gpointer data) {
    (void)data;
    g_autofree char *line = NULL;
    if (!(condition & G_IO_IN) || g_io_channel_read_line(channel, &line, NULL, NULL, NULL) != G_IO_STATUS_NORMAL) {
        gtk_main_quit();
        return G_SOURCE_REMOVE;
    }
    g_strchomp(line);
    if (!strcmp(line, "back")) webkit_web_view_go_back(view);
    else if (!strcmp(line, "forward")) webkit_web_view_go_forward(view);
    else if (!strcmp(line, "focus")) XSetInputFocus(display, editor, RevertToParent, CurrentTime);
    else if (g_str_has_prefix(line, "open ") && website(line + 5)) webkit_web_view_load_uri(view, line + 5);
    return G_SOURCE_CONTINUE;
}
int main(int argc, char **argv) {
    if (argc != 4 || !gtk_init_check(&argc, &argv)) return 1;
    setvbuf(stdout, NULL, _IOLBF, 0);
    parent = g_ascii_strtoull(argv[1], NULL, 10);
    editor = g_ascii_strtoull(argv[2], NULL, 10);
    display = GDK_DISPLAY_XDISPLAY(gdk_display_get_default());
    g_autofree char *cache = g_build_filename(argv[3], "cache", NULL);
    g_autofree char *cookies = g_build_filename(argv[3], "cookies.sqlite", NULL);
    if (g_mkdir_with_parents(argv[3], 0700) != 0) return 1;
    WebKitWebsiteDataManager *manager = webkit_website_data_manager_new("base-data-directory", argv[3],
        "base-cache-directory", cache, NULL);
    webkit_cookie_manager_set_persistent_storage(webkit_website_data_manager_get_cookie_manager(manager),
        cookies, WEBKIT_COOKIE_PERSISTENT_STORAGE_SQLITE);
    WebKitWebContext *context = webkit_web_context_new_with_website_data_manager(manager);
    view = WEBKIT_WEB_VIEW(webkit_web_view_new_with_context(context));
    g_object_unref(context);
    g_object_unref(manager);
    g_signal_connect(view, "load-changed", G_CALLBACK(changed), NULL);
    g_signal_connect(view, "notify::uri", G_CALLBACK(notify), NULL);
    g_signal_connect(view, "notify::is-loading", G_CALLBACK(notify), NULL);
    g_signal_connect(view, "load-failed", G_CALLBACK(failure), NULL);
    g_signal_connect(view, "web-process-terminated", G_CALLBACK(terminated), NULL);
    g_signal_connect(view, "decide-policy", G_CALLBACK(policy), NULL);
    g_signal_connect(view, "button-press-event", G_CALLBACK(focus), NULL);

    // Avalonia owns the X11 host window. Keep GTK's event loop in this process
    // and follow the host's physical bounds even when the dock is hidden.
    window = gtk_window_new(GTK_WINDOW_POPUP);
    gtk_container_add(GTK_CONTAINER(window), GTK_WIDGET(view));
    gtk_widget_realize(window);
    XReparentWindow(display, GDK_WINDOW_XID(gtk_widget_get_window(window)), parent, 0, 0);
    XSelectInput(display, parent, StructureNotifyMask);
    gdk_window_add_filter(NULL, configure, NULL);
    XWindowAttributes attr;
    if (!XGetWindowAttributes(display, parent, &attr)) return 1;
    resize(attr.width, attr.height);
    gtk_widget_show_all(window);
    GIOChannel *input = g_io_channel_unix_new(0);
    g_io_add_watch(input, G_IO_IN | G_IO_HUP | G_IO_ERR, command, NULL);
    g_io_channel_unref(input);
    gtk_main();
    return 0;
}
