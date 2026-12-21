import Cocoa
import WebKit

final class Desktop: NSObject, NSApplicationDelegate, WKScriptMessageHandler, WKNavigationDelegate, NSWindowDelegate {
    private let process = Process()
    private let input = Pipe()
    private let output = Pipe()
    private var window: NSWindow!
    private var view: WKWebView!
    private var loaded = false
    private var closing = false
    private var finished = false

    func applicationDidFinishLaunching(_ note: Notification) {
        let config = WKWebViewConfiguration()
        config.websiteDataStore = .nonPersistent()
        // The Play button requests a local stream asynchronously from the core.
        config.mediaTypesRequiringUserActionForPlayback = []
        config.userContentController.add(self, name: "luna")
        config.preferences.javaScriptCanOpenWindowsAutomatically = false
        view = WKWebView(frame: .zero, configuration: config)
        view.navigationDelegate = self
        window = NSWindow(contentRect: NSRect(x: 0, y: 0, width: 1240, height: 805),
                          styleMask: [.titled, .closable, .miniaturizable, .resizable],
                          backing: .buffered, defer: false)
        window.title = "LunaConnect"
        window.contentMinSize = NSSize(width: 850, height: 590)
        window.contentView = view
        window.delegate = self
        window.isReleasedWhenClosed = false
        let menu = NSMenu()
        let appMenu = NSMenu()
        appMenu.addItem(withTitle: "Quit LunaConnect", action: #selector(NSApplication.terminate(_:)), keyEquivalent: "q")
        let first = NSMenuItem()
        first.submenu = appMenu
        menu.addItem(first)
        let edit = NSMenu(title: "Edit")
        for (label, action, key) in [("Cut","cut:","x"),("Copy","copy:","c"),("Paste","paste:","v"),("Select All","selectAll:","a")] {
            edit.addItem(withTitle: label, action: Selector(action), keyEquivalent: key)
        }
        let second = NSMenuItem()
        second.submenu = edit
        menu.addItem(second)
        NSApp.mainMenu = menu
#if HARNESS
        window.setFrameOrigin(NSPoint(x: -16000, y: -16000))
        window.orderBack(nil)
#else
        window.center()
        window.setFrameAutosaveName("LunaConnect")
        window.makeKeyAndOrderFront(nil)
        NSApp.activate(ignoringOtherApps: true)
#endif
        guard let root = Bundle.main.resourceURL else { exit(1) }
        process.executableURL = root.appendingPathComponent("runtime/dotnet")
        process.arguments = [root.appendingPathComponent("core/LunaConnect.Core.dll").path]
        process.standardInput = input
        process.standardOutput = output
        do { try process.run() } catch { failure(); return }
        DispatchQueue.global(qos: .userInitiated).async {
            let stream = self.output.fileHandleForReading
            var buffer = Data()
            while true {
                let part = stream.availableData
                if part.isEmpty { break }
                buffer.append(part)
                while let end = buffer.firstIndex(of: 10) {
                    let line = Data(buffer[..<end])
                    buffer.removeSubrange(...end)
                    DispatchQueue.main.async { self.receive(line) }
                }
            }
            DispatchQueue.main.async {
                #if HARNESS
                self.process.waitUntilExit()
                exit(self.process.terminationStatus)
#else
                if self.closing { self.finish() } else { self.failure() }
#endif
            }
        }
    }

    private func failure() {
#if HARNESS
        exit(1)
#else
        let alert = NSAlert()
        alert.messageText = "LunaConnect"
        alert.informativeText = "Le moteur s’est arrêté. / The transfer engine stopped."
        alert.runModal()
        finish()
#endif
    }

    private func finish() {
        finished = true
        NSApp.terminate(nil)
    }

    func windowShouldClose(_ sender: NSWindow) -> Bool {
        requestClose()
        return false
    }

    func applicationShouldTerminate(_ sender: NSApplication) -> NSApplication.TerminateReply {
        if finished { return .terminateNow }
        requestClose()
        return .terminateCancel
    }

    private func requestClose() {
        if !closing {
            closing = true
            send("!close")
        }
    }

    private func send(_ line: String) {
        do { try input.fileHandleForWriting.write(contentsOf: Data((line + "\n").utf8)) }
        catch { finish() }
    }

    func webViewWebContentProcessDidTerminate(_ webView: WKWebView) { requestClose() }

    func webView(_ webView: WKWebView, decidePolicyFor action: WKNavigationAction,
                 decisionHandler: @escaping (WKNavigationActionPolicy) -> Void) {
        guard !loaded, action.targetFrame?.isMainFrame == true,
              action.request.url?.absoluteString == "about:blank" else { decisionHandler(.cancel); return }
        loaded = true
        decisionHandler(.allow)
    }

    func userContentController(_ controller: WKUserContentController, didReceive message: WKScriptMessage) {
        guard !closing, message.frameInfo.isMainFrame, view.url?.absoluteString == "about:blank",
              let line = message.body as? String, line.first == "{",
              !line.contains("\n"), !line.contains("\r") else { return }
        send(line)
    }

    private func receive(_ data: Data) {
        guard !closing, let obj = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
              let kind = obj["type"] as? String else { return }
        let value = obj["value"]
        switch kind {
        case "document":
            if let html = value as? String { view.loadHTMLString(html, baseURL: nil) }
        case "pick", "approve":
            guard let request = value as? [String: Any] else { send("!null"); return }
            let en = request["language"] as? String == "en"
            if kind == "approve" {
                let alert = NSAlert()
                alert.messageText = "LunaConnect"
                alert.informativeText = request["text"] as? String ?? ""
                alert.addButton(withTitle: en ? "Cancel" : "Annuler")
                alert.addButton(withTitle: en ? "Connect" : "Se connecter")
                send(alert.runModal() == .alertSecondButtonReturn ? "!\"yes\"" : "!null")
            } else {
                let panel = NSOpenPanel()
                panel.canChooseDirectories = true
                panel.canChooseFiles = false
                panel.canCreateDirectories = true
                panel.directoryURL = URL(fileURLWithPath: request["folder"] as? String ?? "/")
                panel.prompt = en ? "Choose" : "Choisir"
                panel.message = request["standard"] as? Bool == true ?
                    (en ? "Default folder" : "Dossier par défaut") :
                    (en ? "Transfer destination" : "Destination du transfert")
                if panel.runModal() == .OK, let path = panel.url?.path,
                   let json = try? JSONEncoder().encode(path) {
                    send("!" + String(decoding: json, as: UTF8.self))
                } else { send("!null") }
            }
        case "wifi":
            if let url = URL(string:"x-apple.systempreferences:com.apple.wifi-settings-extension") {
                NSWorkspace.shared.open(url)
            }
        case "explore":
            if let path = value as? String {
                NSWorkspace.shared.selectFile(nil, inFileViewerRootedAtPath: path)
            }
        case "closed": closing = true
        default:
            view.callAsyncJavaScript("window.lunaReceive(event)", arguments: ["event": obj],
                                     in: nil, in: .page, completionHandler: nil)
        }
    }
}

signal(SIGPIPE, SIG_IGN)
let app = NSApplication.shared
let delegate = Desktop()
app.delegate = delegate
#if HARNESS
app.setActivationPolicy(.accessory)
#else
app.setActivationPolicy(.regular)
#endif
app.run()
