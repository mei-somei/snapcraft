import AppKit
import Combine

/// One entry in the capture history: the pixels, a display caption, when it was
/// taken, and the PNG on disk that backs it across launches.
struct HistoryItem: Identifiable {
    let id: UUID
    let image: NSImage
    let caption: String
    let date: Date
    let fileURL: URL

    /// Rebuild an editable capture from this entry (no in-place screen frame, so
    /// it opens in the standard editor).
    var asCapture: CapturedImage {
        CapturedImage(image: image, caption: caption)
    }
}

/// A rolling gallery of recent captures. Every capture is recorded here (raw,
/// before annotation) and mirrored to a PNG under Application Support so the
/// history survives relaunches. Oldest entries past `maxItems` are pruned.
@MainActor
final class ClipboardHistory: ObservableObject {

    static let shared = ClipboardHistory()

    @Published private(set) var items: [HistoryItem] = []

    /// How many captures to keep. Older ones are deleted from memory and disk.
    private let maxItems = 24

    /// Disk store: ~/Library/Application Support/SnapCraft/History.
    private let dir: URL

    init() {
        let base = FileManager.default
            .urls(for: .applicationSupportDirectory, in: .userDomainMask).first
            ?? URL(fileURLWithPath: NSTemporaryDirectory())
        dir = base.appendingPathComponent("SnapCraft/History", isDirectory: true)
        try? FileManager.default.createDirectory(at: dir, withIntermediateDirectories: true)
        load()
    }

    // MARK: Mutation

    /// Add a capture to the front of the history and mirror it to disk. The
    /// entry is keyed by the capture's id so a later `update(...)` can replace
    /// it with the annotated version.
    func record(_ capture: CapturedImage) {
        let date = Date()
        let caption = displayCaption(capture.caption)
        let url = dir.appendingPathComponent(fileName(date: date, caption: caption))
        if let data = Exporter.pngData(capture.image) { try? data.write(to: url) }

        items.insert(HistoryItem(id: capture.id, image: capture.image,
                                 caption: caption, date: date, fileURL: url), at: 0)
        trim()
    }

    /// Replace a recorded capture's pixels (and caption) with the annotated
    /// version once the user finishes editing, keeping its place in the gallery.
    /// No-op if the id isn't in the current session's history.
    func update(id: UUID, image: NSImage, caption rawCaption: String) {
        guard let idx = items.firstIndex(where: { $0.id == id }) else { return }
        let old = items[idx]
        let caption = displayCaption(rawCaption)
        // Rewrite the backing PNG; the filename encodes the (possibly renamed) caption.
        try? FileManager.default.removeItem(at: old.fileURL)
        let url = dir.appendingPathComponent(fileName(date: old.date, caption: caption))
        if let data = Exporter.pngData(image) { try? data.write(to: url) }

        items[idx] = HistoryItem(id: old.id, image: image, caption: caption,
                                 date: old.date, fileURL: url)
    }

    func remove(_ item: HistoryItem) {
        try? FileManager.default.removeItem(at: item.fileURL)
        items.removeAll { $0.id == item.id }
    }

    func clear() {
        items.forEach { try? FileManager.default.removeItem(at: $0.fileURL) }
        items.removeAll()
    }

    // MARK: Persistence

    /// Prune to `maxItems`, deleting the backing files of anything dropped.
    private func trim() {
        while items.count > maxItems {
            let dropped = items.removeLast()
            try? FileManager.default.removeItem(at: dropped.fileURL)
        }
    }

    /// Restore the gallery from disk, newest first. Filenames encode the capture
    /// time and caption: "<epochMillis>___<caption>.png".
    private func load() {
        guard let urls = try? FileManager.default.contentsOfDirectory(
            at: dir, includingPropertiesForKeys: nil, options: [.skipsHiddenFiles])
        else { return }

        let loaded: [HistoryItem] = urls
            .filter { $0.pathExtension == "png" }
            .compactMap { url in
                guard let image = NSImage(contentsOf: url) else { return nil }
                let (date, caption) = decode(fileName: url.lastPathComponent)
                return HistoryItem(id: UUID(), image: image,
                                   caption: caption, date: date, fileURL: url)
            }
        items = Array(loaded.sorted { $0.date > $1.date }.prefix(maxItems))
    }

    // MARK: Filename encoding

    private func fileName(date: Date, caption: String) -> String {
        let millis = Int(date.timeIntervalSince1970 * 1000)
        let safe = caption
            .replacingOccurrences(of: "/", with: "-")
            .replacingOccurrences(of: ":", with: "-")
            .replacingOccurrences(of: "_", with: "-")
        return "\(millis)___\(safe).png"
    }

    private func decode(fileName: String) -> (Date, String) {
        let stem = (fileName as NSString).deletingPathExtension
        let parts = stem.components(separatedBy: "___")
        guard parts.count >= 2, let millis = Double(parts[0]) else {
            return (Date.distantPast, "Capture")
        }
        return (Date(timeIntervalSince1970: millis / 1000),
                parts.dropFirst().joined(separator: "___"))
    }

    /// Captions arrive with a trailing ".png" (see `CapturedImage.makeCaption`);
    /// drop it for display and storage.
    private func displayCaption(_ raw: String) -> String {
        raw.hasSuffix(".png") ? String(raw.dropLast(4)) : raw
    }
}
