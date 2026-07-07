import SwiftUI

/// Actions the history gallery routes back to the app coordinator.
struct HistoryActions {
    var copy: (HistoryItem) -> Void
    var open: (HistoryItem) -> Void
    var save: (HistoryItem) -> Void
}

/// A scrollable gallery of recent captures. Each card can be re-copied to the
/// clipboard, re-opened in the editor, saved to disk, or removed.
struct HistoryView: View {
    @ObservedObject var history: ClipboardHistory
    let actions: HistoryActions

    private let columns = [GridItem(.adaptive(minimum: 200, maximum: 260), spacing: 16)]

    var body: some View {
        VStack(spacing: 0) {
            header
            Divider().overlay(Theme.border)
            if history.items.isEmpty {
                empty
            } else {
                ScrollView {
                    LazyVGrid(columns: columns, spacing: 16) {
                        ForEach(history.items) { item in
                            HistoryCard(item: item, actions: actions) { history.remove(item) }
                        }
                    }
                    .padding(20)
                }
            }
        }
        .background(Theme.sidebarBg)
    }

    private var header: some View {
        HStack {
            Text("Clipboard History")
                .font(Theme.font(16, .semibold))
                .foregroundStyle(Theme.text)
            Spacer()
            Button("Clear All") { history.clear() }
                .buttonStyle(.plain)
                .font(Theme.font(12, .medium))
                .foregroundStyle(Theme.textMuted)
                .disabled(history.items.isEmpty)
        }
        .padding(.horizontal, 20)
        .padding(.vertical, 16)
    }

    private var empty: some View {
        VStack(spacing: 8) {
            Image(systemName: "clock.arrow.circlepath")
                .font(.system(size: 32))
                .foregroundStyle(Theme.textFaint)
            Text("No captures yet")
                .font(Theme.font(13, .medium))
                .foregroundStyle(Theme.textMuted)
            Text("Screenshots you take appear here.")
                .font(Theme.font(12))
                .foregroundStyle(Theme.textFaint)
        }
        .frame(maxWidth: .infinity, maxHeight: .infinity)
    }
}

/// One capture in the gallery: thumbnail, caption, timestamp, hover actions.
private struct HistoryCard: View {
    let item: HistoryItem
    let actions: HistoryActions
    let onDelete: () -> Void

    @State private var hovering = false

    var body: some View {
        VStack(alignment: .leading, spacing: 8) {
            ZStack(alignment: .topTrailing) {
                Image(nsImage: item.image)
                    .resizable()
                    .aspectRatio(contentMode: .fit)
                    .frame(height: 130)
                    .frame(maxWidth: .infinity)
                    .background(Theme.canvas)
                    .clipShape(RoundedRectangle(cornerRadius: Theme.Radius.control))
                    .overlay(
                        RoundedRectangle(cornerRadius: Theme.Radius.control)
                            .stroke(Theme.border, lineWidth: 1))

                if hovering {
                    Button(action: onDelete) {
                        Image(systemName: "xmark.circle.fill")
                            .font(.system(size: 18))
                            .foregroundStyle(.white, .black.opacity(0.5))
                    }
                    .buttonStyle(.plain)
                    .padding(6)
                }
            }

            Text(item.caption)
                .font(Theme.font(12, .medium))
                .foregroundStyle(Theme.text)
                .lineLimit(1)
            Text(item.date.formatted(date: .abbreviated, time: .shortened))
                .font(Theme.font(11))
                .foregroundStyle(Theme.textFaint)

            HStack(spacing: 6) {
                actionButton("Copy", "doc.on.doc") { actions.copy(item) }
                actionButton("Open", "pencil")     { actions.open(item) }
                actionButton("Save", "arrow.down.to.line") { actions.save(item) }
            }
        }
        .padding(10)
        .background(Theme.surface)
        .clipShape(RoundedRectangle(cornerRadius: Theme.Radius.card))
        .overlay(RoundedRectangle(cornerRadius: Theme.Radius.card).stroke(Theme.border, lineWidth: 1))
        .onHover { hovering = $0 }
    }

    private func actionButton(_ label: String, _ symbol: String,
                              _ action: @escaping () -> Void) -> some View {
        Button(action: action) {
            HStack(spacing: 3) {
                Image(systemName: symbol).font(.system(size: 10))
                Text(label).font(Theme.font(11, .medium))
            }
            .foregroundStyle(Theme.toolIcon)
            .padding(.horizontal, 8)
            .padding(.vertical, 5)
            .frame(maxWidth: .infinity)
            .background(Theme.chipFill)
            .clipShape(RoundedRectangle(cornerRadius: Theme.Radius.chip))
        }
        .buttonStyle(.plain)
    }
}
