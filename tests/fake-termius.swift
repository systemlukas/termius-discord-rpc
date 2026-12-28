// A window that looks like Termius, for trying the Mac version: fake-termius TITLE. Has to be called "Termius" when built.
import AppKit
let app = NSApplication.shared
app.setActivationPolicy(.regular)
let window = NSWindow(contentRect: NSRect(x: 100, y: 100, width: 400, height: 300), styleMask: [.titled, .closable], backing: .buffered, defer: false)
window.title = CommandLine.arguments[1]
window.orderFrontRegardless()
app.run()
