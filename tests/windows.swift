// Lists the windows of TermiusRPC with their size, for checking the Mac version.
import CoreGraphics
for w in CGWindowListCopyWindowInfo([.optionAll], kCGNullWindowID) as! [[String: Any]] where w["kCGWindowOwnerName"] as? String == "TermiusRPC" {
    print("\(w["kCGWindowName"] ?? "-") | layer \(w["kCGWindowLayer"]!) | visible \(w["kCGWindowIsOnscreen"] ?? 0) | \(w["kCGWindowBounds"]!)".split(separator: "\n").map { $0.trimmingCharacters(in: .whitespaces) }.joined(separator: " "))
}
