#!/usr/bin/python3
"""GTK shell. The private pipe carries the local document and typed UI events."""
import json
import subprocess
import threading
from pathlib import Path

import gi

gi.require_version("Gtk", "3.0")
gi.require_version("WebKit2", "4.1")
from gi.repository import GLib, Gtk, WebKit2

ROOT = Path(__file__).resolve().parent


class Window(Gtk.Window):
    def __init__(self):
        super().__init__(title="LunaConnect")
        self.set_default_size(1240, 805)
        self.set_size_request(850, 590)
        self.set_icon_from_file(str(ROOT / "LunaConnect.png"))
        self.connect("delete-event", self.shutdown)
        manager = WebKit2.UserContentManager()
        manager.connect("script-message-received::luna", self.message)
        manager.register_script_message_handler("luna")
        self.web = WebKit2.WebView(user_content_manager=manager,
                                   web_context=WebKit2.WebContext.new_ephemeral())
        self.web.get_settings().set_enable_developer_extras(False)
        self.web.connect("context-menu", lambda *_: True)
        self.web.connect("decide-policy", self.policy)
        self.web.connect("permission-request", self.deny)
        self.web.connect("web-process-terminated", self.shutdown)
        self.loaded = False
        self.closing = False
        self.add(self.web)
        self.engine = subprocess.Popen(
            [ROOT / "runtime/dotnet", ROOT / "core/LunaConnect.Core.dll"],
            stdin=subprocess.PIPE, stdout=subprocess.PIPE, text=True, encoding="utf-8")
        threading.Thread(target=self.read, daemon=True).start()

    def policy(self, view, decision, kind):
        if kind == WebKit2.PolicyDecisionType.RESPONSE:
            return False
        if kind == WebKit2.PolicyDecisionType.NAVIGATION_ACTION and not self.loaded:
            if decision.get_navigation_action().get_request().get_uri() == "about:blank":
                self.loaded = True
                decision.use()
                return True
        decision.ignore()
        return True

    @staticmethod
    def deny(view, request):
        request.deny()
        return True

    def send(self, line):
        try:
            self.engine.stdin.write(line + "\n")
            self.engine.stdin.flush()
        except (BrokenPipeError, OSError):
            self.exit()

    def message(self, manager, result):
        if self.closing or self.web.get_uri() != "about:blank":
            return
        try:
            data = json.loads(result.get_js_value().to_string())
            if isinstance(data, dict):
                self.send(json.dumps(data, separators=(",", ":")))
        except (ValueError, RecursionError):
            return

    def shutdown(self, *_):
        if not self.closing:
            self.closing = True
            self.send("!close")
        return True

    def read(self):
        try:
            for line in self.engine.stdout:
                GLib.idle_add(self.receive, json.loads(line))
        finally:
            self.engine.wait()
            GLib.idle_add(self.exit)

    def exit(self):
        if not self.closing and self.engine.returncode:
            dialog = Gtk.MessageDialog(transient_for=self, message_type=Gtk.MessageType.ERROR,
                                       buttons=Gtk.ButtonsType.CLOSE,
                                       text="LunaConnect — démarrage impossible / engine stopped")
            dialog.run()
            dialog.destroy()
        Gtk.main_quit()

    def receive(self, event):
        kind, value = event["type"], event["value"]
        if self.closing or kind == "closed":
            return
        if kind == "document":
            self.web.load_html(value, "about:blank")
        elif kind in ("pick", "approve"):
            self.send("!" + json.dumps(self.dialog(kind, value)))
        elif kind == "explore":
            Gtk.show_uri_on_window(self, Path(value).as_uri(), 0)
        elif kind == "wifi":
            for tool in (["/usr/bin/gnome-control-center", "wifi"],
                         ["/usr/bin/systemsettings", "kcm_networkmanagement"],
                         ["/usr/bin/nm-connection-editor"]):
                if Path(tool[0]).is_file():
                    subprocess.Popen(tool)
                    return
            self.receive({"type": "error", "value": "networkNeeded"})
        else:
            script = "window.lunaReceive(" + json.dumps(event) + ")"
            self.web.evaluate_javascript(script, -1, None, None, None, None, None)

    def dialog(self, kind, value):
        en = value["language"] == "en"
        if kind == "pick":
            title = ("Default folder" if en else "Dossier par défaut") if value["standard"] else (
                "Transfer destination" if en else "Destination du transfert")
            dialog = Gtk.FileChooserNative.new(title, self, Gtk.FileChooserAction.SELECT_FOLDER,
                                               "Choose" if en else "Choisir", "Cancel" if en else "Annuler")
            dialog.set_current_folder(value["folder"])
            result = dialog.get_filename() if dialog.run() == Gtk.ResponseType.ACCEPT else None
        else:
            dialog = Gtk.MessageDialog(transient_for=self, modal=True, text=value["text"],
                                       message_type=Gtk.MessageType.QUESTION,
                                       buttons=Gtk.ButtonsType.YES_NO)
            dialog.set_default_response(Gtk.ResponseType.NO)
            result = "yes" if dialog.run() == Gtk.ResponseType.YES else None
        dialog.destroy()
        return result


if __name__ == "__main__":
    window = Window()
    window.show_all()
    Gtk.main()
    raise SystemExit(window.engine.returncode or 0)
