import SwiftUI

/// The captured image with live annotation interaction. Sized to
/// `imageSize * zoom`; pointer coordinates map back to image space by dividing
/// by `zoom`, so every annotation is stored resolution-independently.
struct CanvasView: View {
    @ObservedObject var viewModel: EditorViewModel
    let actions: EditorActions

    // Live interaction state.
    @State private var draftID: Annotation.ID?
    @State private var lastPoint: CGPoint?
    @State private var marqueeRect: CGRect?       // crop / ocr preview
    @State private var editingTextID: Annotation.ID?
    @State private var resize: ResizeSession?     // active resize-handle drag
    @FocusState private var textFocused: Bool

    // Inline rename of the capture caption (double-click).
    @State private var editingCaption = false
    @FocusState private var captionFocused: Bool

    private var zoom: CGFloat { viewModel.zoom }
    private var imageSize: CGSize { viewModel.capture.size }
    private var displaySize: CGSize {
        CGSize(width: imageSize.width * zoom, height: imageSize.height * zoom)
    }

    var body: some View {
        ZStack(alignment: .topLeading) {
            Image(nsImage: viewModel.capture.image)
                .resizable()
                .frame(width: displaySize.width, height: displaySize.height)
                .clipShape(RoundedRectangle(cornerRadius: 4))

            if viewModel.showAnnotations {
                AnnotationLayer(image: viewModel.capture.image,
                                imageSize: imageSize,
                                annotations: viewModel.annotations)
                    .frame(width: displaySize.width, height: displaySize.height)
                    .allowsHitTesting(false)
            }

            selectionChrome
            tooltipFlipButton
            marqueeOverlay
            textEditor
        }
        .frame(width: displaySize.width, height: displaySize.height)
        .background(Color.white)
        .clipShape(RoundedRectangle(cornerRadius: 4))
        .shadow(Theme.imageShadow)
        .overlay(alignment: .topLeading) { caption }
        .contentShape(Rectangle())
        .gesture(drawGesture)
        // Double-click an existing text / tooltip to edit its text again.
        .simultaneousGesture(
            SpatialTapGesture(count: 2, coordinateSpace: .local)
                .onEnded { value in beginTextEdit(at: toImage(value.location)) })
    }

    /// Re-enters inline text editing for the text / tooltip under `p`, if any.
    private func beginTextEdit(at p: CGPoint) {
        guard let id = textHitTest(p) else { return }
        commitTextEditing()
        viewModel.selectedID = id
        viewModel.select(.select)
        editingTextID = id
        viewModel.isTextEditing = true
        DispatchQueue.main.async { textFocused = true }
    }

    /// Topmost text / tooltip annotation under `p` (image space), if any.
    private func textHitTest(_ p: CGPoint) -> Annotation.ID? {
        for a in viewModel.annotations.reversed() where a.kind == .text || a.kind == .tooltip {
            if boundingRect(of: a).insetBy(dx: -6, dy: -6).contains(p) { return a.id }
        }
        return nil
    }

    // MARK: Caption

    @ViewBuilder
    private var caption: some View {
        Group {
            if editingCaption {
                TextField("Name", text: Binding(
                    get: { viewModel.capture.caption },
                    set: { viewModel.capture.caption = $0 }))
                    .textFieldStyle(.plain)
                    .font(Theme.font(12, .medium))
                    .foregroundStyle(Theme.text)
                    .focused($captionFocused)
                    .frame(width: 360, alignment: .leading)
                    .onSubmit { editingCaption = false; viewModel.isTextEditing = false }
            } else {
                Text("\(viewModel.capture.caption)\(viewModel.annotations.isEmpty ? "" : " · edited")")
                    .font(Theme.font(12, .medium))
                    .foregroundStyle(Theme.textMuted)
                    // Double-click the caption to rename the capture.
                    .onTapGesture(count: 2) {
                        editingCaption = true
                        captionFocused = true
                        viewModel.isTextEditing = true
                    }
            }
        }
        .offset(y: -26)
    }

    // MARK: Selection chrome (bounding box of the selected annotation)

    @ViewBuilder
    private var selectionChrome: some View {
        if let id = viewModel.selectedID,
           let a = viewModel.annotations.first(where: { $0.id == id }) {
            let r = boundingRect(of: a).scaled(zoom)
            ZStack(alignment: .topLeading) {
                RoundedRectangle(cornerRadius: 3)
                    .stroke(viewModel.color, style: StrokeStyle(lineWidth: 1, dash: [4, 3]))
                    .frame(width: r.width + 12, height: r.height + 12)
                    .offset(x: r.minX - 6, y: r.minY - 6)

                // Draggable handles: corners for rects/text, endpoints for lines.
                ForEach(Array(handlePositions(for: a).enumerated()), id: \.offset) { _, p in
                    let sp = p.scaled(zoom)
                    Rectangle()
                        .fill(Color.white)
                        .frame(width: 9, height: 9)
                        .overlay(Rectangle().stroke(viewModel.color, lineWidth: 1.5))
                        .offset(x: sp.x - 4.5, y: sp.y - 4.5)
                }
            }
            .allowsHitTesting(false)   // interaction is driven by the canvas gesture
        }
    }

    /// Floating "flip tail" button pinned to the top-right of a selected
    /// tooltip. Cycles the pointer tail up → right → down → left.
    @ViewBuilder
    private var tooltipFlipButton: some View {
        if let id = viewModel.selectedID,
           let a = viewModel.annotations.first(where: { $0.id == id }),
           a.kind == .tooltip, editingTextID != id {
            let r = boundingRect(of: a).scaled(zoom)
            Button {
                viewModel.checkpoint()
                viewModel.update(id: id) { $0.tailSide = $0.tailSide.next }
            } label: {
                Image(systemName: "arrow.clockwise")
                    .font(.system(size: 11, weight: .bold))
                    .foregroundStyle(.white)
                    .frame(width: 22, height: 22)
                    .background(Circle().fill(viewModel.color))
                    .overlay(Circle().stroke(Color.white, lineWidth: 1.5))
                    .shadow(color: .black.opacity(0.25), radius: 3, y: 1)
            }
            .buttonStyle(.plain)
            .help("Flip tooltip tail")
            .offset(x: r.maxX + 8, y: r.minY - 6)
        }
    }

    @ViewBuilder
    private var marqueeOverlay: some View {
        if let r = marqueeRect?.scaled(zoom) {
            Rectangle()
                .stroke(viewModel.tool == .ocr ? Theme.swatchGreen : viewModel.color,
                        style: StrokeStyle(lineWidth: 1.5, dash: [5, 3]))
                .background(Color.white.opacity(0.08))
                .frame(width: r.width, height: r.height)
                .offset(x: r.minX, y: r.minY)
                .allowsHitTesting(false)
        }
    }

    // MARK: Inline text editing

    @ViewBuilder
    private var textEditor: some View {
        if let id = editingTextID,
           let idx = viewModel.annotations.firstIndex(where: { $0.id == id }) {
            let a = viewModel.annotations[idx]
            let p = a.start.scaled(zoom)
            let isTooltip = a.kind == .tooltip
            let field = TextField(isTooltip ? "Tooltip" : "Text", text: Binding(
                get: { viewModel.annotations.first(where: { $0.id == id })?.text ?? "" },
                set: { newValue in viewModel.update(id: id) { $0.text = newValue } }))
                .textFieldStyle(.plain)
                .font(.system(size: isTooltip ? max(13, a.strokeWidth * 2.0) * zoom
                                                : max(14, a.strokeWidth * 2.4) * zoom,
                              weight: isTooltip ? .medium : .semibold))
                .foregroundStyle(isTooltip ? TooltipBubble.textColor : a.color)
                .focused($textFocused)
            // Tooltips type inside the white bordered bubble; plain text sits bare.
            let bubble = TooltipBubbleShape(cornerRadius: 8 * zoom, tailWidth: 12 * zoom,
                                            tailHeight: 7 * zoom, tailInset: 16 * zoom,
                                            tailSide: a.tailSide)
            Group {
                if isTooltip {
                    field
                        .frame(minWidth: 60, maxWidth: 260 * zoom, alignment: .leading)
                        .padding(.horizontal, 10 * zoom)
                        .padding(.vertical, 7 * zoom)
                        .padding(a.tailSide.edge, 7 * zoom)
                        .background(bubble.fill(Color.white))
                        .overlay(bubble.stroke(a.color, lineWidth: 1.5 * zoom))
                } else {
                    field.frame(minWidth: 60, alignment: .leading)
                }
            }
                .offset(x: p.x, y: p.y)
                .onSubmit { commitTextEditing() }
                // Escape ends typing and switches to Select so the text box can
                // be moved right away. The focused field handles Escape before
                // the editor's global shortcut, so we commit here too.
                .onExitCommand { commitTextEditing(); viewModel.select(.select) }
        }
    }

    // MARK: Gesture

    private var drawGesture: some Gesture {
        DragGesture(minimumDistance: 0, coordinateSpace: .local)
            .onChanged { value in onChanged(value) }
            .onEnded { value in onEnded(value) }
    }

    private func toImage(_ p: CGPoint) -> CGPoint {
        CGPoint(x: max(0, min(imageSize.width, p.x / zoom)),
                y: max(0, min(imageSize.height, p.y / zoom)))
    }

    private func onChanged(_ value: DragGesture.Value) {
        let p = toImage(value.location)

        // Begin a drag.
        if draftID == nil && lastPoint == nil && marqueeRect == nil {
            // Clicking elsewhere finishes any open text box; discard it if empty.
            commitTextEditing()
            beginDrag(at: p, start: toImage(value.startLocation),
                      startScreen: value.startLocation)
            lastPoint = p
            return
        }

        switch viewModel.tool {
        case .select:
            if let session = resize {
                // Dragging a handle: resize geometry or scale font.
                applyResize(session, to: p)
            } else if let id = draftID, let last = lastPoint {
                let dx = p.x - last.x, dy = p.y - last.y
                viewModel.update(id: id) { translate(&$0, dx: dx, dy: dy) }
            }
        case .pen:
            if let id = draftID {
                viewModel.update(id: id) { $0.points.append(p) }
            }
        case .crop, .ocr:
            if let start = lastPoint == nil ? nil : toImage(value.startLocation) {
                marqueeRect = CGRect(x: min(start.x, p.x), y: min(start.y, p.y),
                                     width: abs(p.x - start.x), height: abs(p.y - start.y))
            }
        case .text, .tooltip, .step:
            break // single-click placement
        default:
            if let id = draftID {
                viewModel.update(id: id) { $0.end = p }
            }
        }
        lastPoint = p
    }

    private func beginDrag(at p: CGPoint, start: CGPoint, startScreen: CGPoint) {
        switch viewModel.tool {
        case .select:
            // Grabbing a resize handle on the already-selected annotation starts
            // a resize instead of a move / re-select.
            if let id = viewModel.selectedID,
               let a = viewModel.annotations.first(where: { $0.id == id }),
               let h = handleHit(at: startScreen, for: a) {
                viewModel.checkpoint()
                resize = makeResizeSession(id: id, handle: h, annotation: a)
                draftID = id
                return
            }
            viewModel.selectedID = hitTest(p)
            if viewModel.selectedID != nil { viewModel.checkpoint() }
            draftID = viewModel.selectedID

        case .crop, .ocr:
            marqueeRect = CGRect(origin: p, size: .zero)

        case .text, .tooltip:
            var a = Annotation(kind: viewModel.tool == .tooltip ? .tooltip : .text,
                               color: viewModel.color,
                               strokeWidth: viewModel.strokeWidth.rawValue)
            a.start = p
            viewModel.add(a)
            viewModel.selectedID = a.id
            editingTextID = a.id
            viewModel.isTextEditing = true
            draftID = a.id
            // Focus on the next runloop tick so the new TextField exists first;
            // setting it synchronously (after commitTextEditing cleared focus in
            // the same cycle) intermittently fails to focus the new box.
            DispatchQueue.main.async { textFocused = true }

        case .step:
            var a = Annotation(kind: .step, color: viewModel.color,
                               strokeWidth: viewModel.strokeWidth.rawValue)
            a.start = p
            a.stepNumber = viewModel.nextStepNumber
            viewModel.add(a)
            draftID = a.id

        default:
            var a = Annotation(kind: kind(for: viewModel.tool), color: viewModel.color,
                               strokeWidth: viewModel.strokeWidth.rawValue)
            a.start = start
            a.end = p
            if a.kind == .pen { a.points = [start, p] }
            viewModel.add(a)
            draftID = a.id
        }
    }

    private func onEnded(_ value: DragGesture.Value) {
        switch viewModel.tool {
        case .crop:
            if let r = marqueeRect, r.width > 8, r.height > 8 { applyCrop(r) }
        case .ocr:
            if let r = marqueeRect, r.width > 8, r.height > 8 { actions.runOCR(r) }
        default:
            break
        }
        draftID = nil
        lastPoint = nil
        marqueeRect = nil
        resize = nil
    }

    // MARK: Helpers

    /// Ends inline text editing. An untyped (empty) text box is removed so
    /// abandoned clicks don't leave stray placeholders behind.
    private func commitTextEditing() {
        defer { editingTextID = nil; textFocused = false; viewModel.isTextEditing = false }
        guard let id = editingTextID,
              let a = viewModel.annotations.first(where: { $0.id == id }) else { return }
        if a.text.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            viewModel.annotations.removeAll { $0.id == id }
            if viewModel.selectedID == id { viewModel.selectedID = nil }
        }
    }

    private func kind(for tool: Tool) -> Annotation.Kind {
        switch tool {
        case .arrow:  return .arrow
        case .doubleArrow: return .doubleArrow
        case .line:   return .line
        case .shape:  return .shape
        case .pen:    return .pen
        case .marker: return .marker
        case .blur:   return .blur
        default:      return .arrow
        }
    }

    private func translate(_ a: inout Annotation, dx: CGFloat, dy: CGFloat) {
        a.start.x += dx; a.start.y += dy
        a.end.x += dx;   a.end.y += dy
        a.points = a.points.map { CGPoint(x: $0.x + dx, y: $0.y + dy) }
    }

    private func boundingRect(of a: Annotation) -> CGRect {
        switch a.kind {
        case .pen:
            guard let first = a.points.first else { return a.rect }
            var r = CGRect(origin: first, size: .zero)
            for p in a.points { r = r.union(CGRect(origin: p, size: .zero)) }
            return r
        case .text:
            // Measure the real rendered string so the box wraps the glyphs
            // exactly. The label is drawn with its top-left at `start`.
            let size = measuredTextSize(a.text, font: textFont(for: a))
            return CGRect(x: a.start.x, y: a.start.y,
                          width: max(size.width, 16), height: max(size.height, 14))
        case .step:
            // Circular badge of diameter 26, centered on `start`.
            return CGRect(x: a.start.x - 13, y: a.start.y - 13, width: 26, height: 26)
        case .tooltip:
            // Bubble = text + padding (10 h, 7 v) capped at 260 wide, plus the
            // pointer tail on its side. Top-left of the box sits at `start`.
            let inner = measuredTextSize(a.text, font: textFont(for: a), maxWidth: 260)
            var w = inner.width + 20, h = inner.height + 14
            switch a.tailSide {
            case .top, .bottom: h += 7   // tail adds to height
            case .left, .right: w += 7   // tail adds to width
            }
            return CGRect(x: a.start.x, y: a.start.y, width: w, height: h)
        default:
            return a.rect
        }
    }

    /// The font used to render a text / tooltip annotation, matching
    /// `AnnotationLayer`. Sizes are in image space (unscaled by zoom).
    private func textFont(for a: Annotation) -> NSFont {
        if a.kind == .tooltip {
            return .systemFont(ofSize: max(13, a.strokeWidth * 2.0), weight: .medium)
        }
        return .systemFont(ofSize: max(14, a.strokeWidth * 2.4), weight: .semibold)
    }

    /// Rendered size of `text` in `font`. When `maxWidth` is given the string is
    /// allowed to wrap (used for tooltip bubbles); otherwise it is a single line.
    private func measuredTextSize(_ text: String, font: NSFont, maxWidth: CGFloat? = nil) -> CGSize {
        let str = text.isEmpty ? " " : text
        let attrs: [NSAttributedString.Key: Any] = [.font: font]
        if let maxWidth {
            let bounds = (str as NSString).boundingRect(
                with: CGSize(width: maxWidth, height: .greatestFiniteMagnitude),
                options: [.usesLineFragmentOrigin, .usesFontLeading],
                attributes: attrs)
            return CGSize(width: ceil(bounds.width), height: ceil(bounds.height))
        }
        let size = (str as NSString).size(withAttributes: attrs)
        return CGSize(width: ceil(size.width), height: ceil(size.height))
    }

    // MARK: Resize handles

    /// Which handle layout an annotation exposes when selected.
    private enum HandleSet { case corners, endpoints, none }

    /// Session captured when a handle drag begins, so the resize stays anchored
    /// to a fixed reference even as the annotation's geometry changes each frame.
    private struct ResizeSession {
        let id: Annotation.ID
        let handle: Int          // corner 0..3 (TL,TR,BL,BR) or endpoint 0/1
        let set: HandleSet
        let anchor: CGPoint      // fixed reference point (image space)
        let startStroke: CGFloat // font size basis for text/tooltip scaling
        let startDist: CGFloat   // anchor→handle distance at drag start
    }

    private func handleSet(for a: Annotation) -> HandleSet {
        switch a.kind {
        case .shape, .marker, .blur, .text, .tooltip: return .corners
        case .line, .arrow, .doubleArrow:             return .endpoints
        case .pen, .step:                             return .none
        }
    }

    /// Handle anchor points in image space: box corners or line endpoints.
    private func handlePositions(for a: Annotation) -> [CGPoint] {
        switch handleSet(for: a) {
        case .corners:
            let r = boundingRect(of: a)
            return [CGPoint(x: r.minX, y: r.minY),   // 0 top-left
                    CGPoint(x: r.maxX, y: r.minY),   // 1 top-right
                    CGPoint(x: r.minX, y: r.maxY),   // 2 bottom-left
                    CGPoint(x: r.maxX, y: r.maxY)]   // 3 bottom-right
        case .endpoints:
            return [a.start, a.end]
        case .none:
            return []
        }
    }

    /// Offset of corner `i` (TL,TR,BL,BR) from a box's top-left, given its size.
    private func cornerOffset(_ i: Int, in size: CGSize) -> CGPoint {
        switch i {
        case 0:  return CGPoint(x: 0, y: 0)
        case 1:  return CGPoint(x: size.width, y: 0)
        case 2:  return CGPoint(x: 0, y: size.height)
        default: return CGPoint(x: size.width, y: size.height)
        }
    }

    /// Index of the handle under `screenPoint` (canvas space), if any.
    private func handleHit(at screenPoint: CGPoint, for a: Annotation) -> Int? {
        let tol: CGFloat = 11
        for (i, p) in handlePositions(for: a).enumerated() {
            let sp = p.scaled(zoom)
            if abs(sp.x - screenPoint.x) <= tol && abs(sp.y - screenPoint.y) <= tol { return i }
        }
        return nil
    }

    private func makeResizeSession(id: Annotation.ID, handle: Int, annotation a: Annotation) -> ResizeSession {
        let set = handleSet(for: a)
        let positions = handlePositions(for: a)
        // Anchor stays fixed: the opposite corner (0↔3, 1↔2) or the other endpoint.
        let anchor: CGPoint
        switch set {
        case .corners:   anchor = positions[3 - handle]
        case .endpoints: anchor = handle == 0 ? a.end : a.start
        case .none:      anchor = .zero
        }
        let hp = positions.indices.contains(handle) ? positions[handle] : .zero
        return ResizeSession(id: id, handle: handle, set: set, anchor: anchor,
                             startStroke: a.strokeWidth,
                             startDist: hypot(hp.x - anchor.x, hp.y - anchor.y))
    }

    private func applyResize(_ session: ResizeSession, to p: CGPoint) {
        viewModel.update(id: session.id) { a in
            switch a.kind {
            case .line, .arrow, .doubleArrow:
                if session.handle == 0 { a.start = p } else { a.end = p }
            case .shape, .marker, .blur:
                // Rebuild the rect from the fixed anchor corner to the pointer.
                a.start = session.anchor
                a.end = p
            case .text, .tooltip:
                // Scale the font (strokeWidth) by how far the pointer moved
                // relative to the anchor, versus the grabbed corner's start.
                let d = hypot(p.x - session.anchor.x, p.y - session.anchor.y)
                let ratio = session.startDist > 1 ? d / session.startDist : 1
                a.strokeWidth = min(max(session.startStroke * ratio, 2), 80)
                // Re-anchor: keep the corner opposite the grabbed one pinned in
                // place so any of the four corners resizes naturally, the way a
                // text box does elsewhere. The box top-left is `start`, so shift
                // it by the opposite corner's offset in the newly-measured box.
                let opp = 3 - session.handle
                let size = boundingRect(of: a).size
                a.start = CGPoint(x: session.anchor.x - cornerOffset(opp, in: size).x,
                                  y: session.anchor.y - cornerOffset(opp, in: size).y)
            case .pen, .step:
                break
            }
        }
    }

    private func hitTest(_ p: CGPoint) -> Annotation.ID? {
        // Topmost annotation whose padded bounds contain the point.
        for a in viewModel.annotations.reversed() {
            if boundingRect(of: a).insetBy(dx: -10, dy: -10).contains(p) { return a.id }
        }
        return nil
    }

    private func applyCrop(_ rect: CGRect) {
        let img = viewModel.capture.image
        let scale = (img.representations.first as? NSBitmapImageRep).map {
            CGFloat($0.pixelsWide) / max(img.size.width, 1)
        } ?? 2
        guard let cropped = ScreenCaptureService.crop(img, to: rect, scale: scale) else { return }
        viewModel.checkpoint()
        // Shift annotations into the new origin.
        viewModel.annotations = viewModel.annotations.map { a in
            var b = a
            translate(&b, dx: -rect.minX, dy: -rect.minY)
            return b
        }
        viewModel.capture = CapturedImage(image: cropped, caption: viewModel.capture.caption)
        viewModel.select(.select)
    }
}
