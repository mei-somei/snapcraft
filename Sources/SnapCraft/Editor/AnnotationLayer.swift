import SwiftUI

/// Renders a list of annotations over the captured image. Geometry is in image
/// point space; the layer scales to whatever frame it is given (live canvas or
/// full-resolution export), so the editor and the exporter share one renderer.
struct AnnotationLayer: View {
    let image: NSImage
    let imageSize: CGSize
    let annotations: [Annotation]

    var body: some View {
        GeometryReader { geo in
            let scale = geo.size.width / max(imageSize.width, 1)

            ZStack(alignment: .topLeading) {
                // Blur / redaction: a blurred copy of the image clipped to each rect.
                ForEach(annotations.filter { $0.kind == .blur }) { a in
                    let r = a.rect.scaled(scale)
                    Image(nsImage: image)
                        .resizable()
                        .frame(width: geo.size.width, height: geo.size.height)
                        .blur(radius: 9 * scale, opaque: true)
                        .overlay(Color(hex: 0x14121e, alpha: 0.30))
                        .mask(alignment: .topLeading) {
                            Rectangle().frame(width: r.width, height: r.height).offset(x: r.minX, y: r.minY)
                        }
                        .overlay(alignment: .topLeading) {
                            RoundedRectangle(cornerRadius: 4)
                                .stroke(Color.white.opacity(0.3), lineWidth: 1.5)
                                .frame(width: r.width, height: r.height)
                                .offset(x: r.minX, y: r.minY)
                        }
                        .allowsHitTesting(false)
                }

                // Vector marks: arrow / line / shape / pen / marker.
                Canvas { ctx, _ in
                    for a in annotations { drawVector(a, in: &ctx, scale: scale) }
                }

                // Text, tooltip bubbles, and numbered-step badges as crisp SwiftUI views.
                ForEach(annotations.filter { $0.kind == .text || $0.kind == .tooltip || $0.kind == .step }) { a in
                    overlay(for: a, scale: scale)
                }
            }
        }
    }

    // MARK: Vector kinds

    private func drawVector(_ a: Annotation, in ctx: inout GraphicsContext, scale: CGFloat) {
        let s = a.start.scaled(scale)
        let e = a.end.scaled(scale)
        let lineW = a.strokeWidth * scale
        let style = StrokeStyle(lineWidth: lineW, lineCap: .round, lineJoin: .round)

        switch a.kind {
        case .line:
            var p = Path(); p.move(to: s); p.addLine(to: e)
            ctx.stroke(p, with: .color(a.color), style: style)

        case .arrow:
            var p = Path(); p.move(to: s); p.addLine(to: e)
            ctx.stroke(p, with: .color(a.color), style: style)
            ctx.stroke(arrowHead(from: s, to: e, size: max(12, lineW * 3.2)),
                       with: .color(a.color), style: style)

        case .doubleArrow:
            let head = max(12, lineW * 3.2)
            var p = Path(); p.move(to: s); p.addLine(to: e)
            ctx.stroke(p, with: .color(a.color), style: style)
            ctx.stroke(arrowHead(from: s, to: e, size: head), with: .color(a.color), style: style)
            ctx.stroke(arrowHead(from: e, to: s, size: head), with: .color(a.color), style: style)

        case .shape:
            let r = a.rect.scaled(scale)
            ctx.stroke(Path(roundedRect: r, cornerRadius: 2 * scale),
                       with: .color(a.color), style: style)

        case .pen:
            guard a.points.count > 1 else { return }
            var p = Path()
            p.move(to: a.points[0].scaled(scale))
            for pt in a.points.dropFirst() { p.addLine(to: pt.scaled(scale)) }
            ctx.stroke(p, with: .color(a.color), style: style)

        case .marker:
            let r = a.rect.scaled(scale)
            var copy = ctx
            copy.blendMode = .multiply
            copy.fill(Path(CGRect(x: r.minX, y: r.minY, width: r.width, height: max(r.height, 10 * scale))),
                      with: .color(Theme.swatchYellow.opacity(0.8)))

        default:
            break
        }
    }

    private func arrowHead(from: CGPoint, to: CGPoint, size: CGFloat) -> Path {
        let angle = atan2(to.y - from.y, to.x - from.x)
        let a1 = angle + .pi * 0.82
        let a2 = angle - .pi * 0.82
        var p = Path()
        p.move(to: CGPoint(x: to.x + cos(a1) * size, y: to.y + sin(a1) * size))
        p.addLine(to: to)
        p.addLine(to: CGPoint(x: to.x + cos(a2) * size, y: to.y + sin(a2) * size))
        return p
    }

    // MARK: Text + step overlays

    @ViewBuilder
    private func overlay(for a: Annotation, scale: CGFloat) -> some View {
        let p = a.start.scaled(scale)
        switch a.kind {
        case .text:
            // Empty text renders nothing (the inline editor shows its own
            // placeholder); avoids stray "Text" labels from abandoned clicks.
            if !a.text.isEmpty {
                Text(a.text)
                    .font(.system(size: max(14, a.strokeWidth * 2.4) * scale, weight: .semibold))
                    .foregroundStyle(a.color)
                    .fixedSize()
                    .offset(x: p.x, y: p.y)
            }
        case .tooltip:
            // Empty tooltips render nothing (matches the .text behaviour); the
            // inline editor supplies its own bubble + placeholder while typing.
            if !a.text.isEmpty {
                TooltipBubble(text: a.text, color: a.color, scale: scale,
                              fontSize: max(13, a.strokeWidth * 2.0) * scale,
                              tailSide: a.tailSide)
                    .offset(x: p.x, y: p.y)
            }
        case .step:
            let d: CGFloat = 26 * scale
            Text("\(a.stepNumber)")
                .font(.system(size: 14 * scale, weight: .bold))
                .foregroundStyle(.white)
                .frame(width: d, height: d)
                .background(Circle().fill(a.color))
                .shadow(color: .black.opacity(0.25), radius: 3 * scale, y: 2 * scale)
                .offset(x: p.x - d / 2, y: p.y - d / 2)
        default:
            EmptyView()
        }
    }
}

/// A white callout bubble with a colored border and a pointer tail on one side,
/// anchored so its top-left sits at the annotation's `start` point. The tail
/// side is set by `tailSide`. Shared by the live editor and the exporter.
struct TooltipBubble: View {
    let text: String
    let color: Color
    let scale: CGFloat
    let fontSize: CGFloat
    var tailSide: TailSide = .top

    var body: some View {
        let shape = TooltipBubbleShape(cornerRadius: 8 * scale,
                                       tailWidth: 12 * scale,
                                       tailHeight: 7 * scale,
                                       tailInset: 16 * scale,
                                       tailSide: tailSide)
        Text(text.isEmpty ? " " : text)
            .font(.system(size: fontSize, weight: .medium))
            .foregroundStyle(TooltipBubble.textColor)
            .fixedSize(horizontal: false, vertical: true)
            .frame(maxWidth: 260 * scale, alignment: .leading)
            .padding(.horizontal, 10 * scale)
            .padding(.vertical, 7 * scale)
            .padding(tailSide.edge, 7 * scale)   // room for the tail on its side
            .background(shape.fill(Color.white))
            .overlay(shape.stroke(color, lineWidth: 1.5 * scale))
            .shadow(color: .black.opacity(0.22), radius: 4 * scale, y: 2 * scale)
    }

    /// Near-black label color; the accent color is reserved for the border.
    static let textColor = Color(hex: 0x1d1d1f)
}

extension TailSide {
    /// The layout edge the tail juts out from (for reserving body padding).
    var edge: Edge.Set {
        switch self {
        case .top:    return .top
        case .bottom: return .bottom
        case .left:   return .leading
        case .right:  return .trailing
        }
    }
}

/// A rounded rectangle with a triangular pointer tail on one side, traced as one
/// continuous outline so the border flows seamlessly around the tail. The tail
/// occupies a `tailHeight` strip on `tailSide`; the rounded body fills the rest.
struct TooltipBubbleShape: Shape {
    var cornerRadius: CGFloat
    var tailWidth: CGFloat
    var tailHeight: CGFloat
    var tailInset: CGFloat        // gap from the near corner to the tail's base
    var tailSide: TailSide = .top

    func path(in rect: CGRect) -> Path {
        let r = cornerRadius

        // The rounded body is the full rect inset by the tail strip on its side.
        var body = rect
        switch tailSide {
        case .top:    body.origin.y += tailHeight; body.size.height -= tailHeight
        case .bottom: body.size.height -= tailHeight
        case .left:   body.origin.x += tailHeight; body.size.width -= tailHeight
        case .right:  body.size.width -= tailHeight
        }

        var p = Path()
        // Trace the body clockwise, injecting the tail bump on its edge.
        p.move(to: CGPoint(x: body.minX + r, y: body.minY))
        addTail(&p, edge: .top, rect: rect, body: body)
        p.addLine(to: CGPoint(x: body.maxX - r, y: body.minY))
        p.addArc(center: CGPoint(x: body.maxX - r, y: body.minY + r), radius: r,
                 startAngle: .degrees(-90), endAngle: .degrees(0), clockwise: false)
        addTail(&p, edge: .right, rect: rect, body: body)
        p.addLine(to: CGPoint(x: body.maxX, y: body.maxY - r))
        p.addArc(center: CGPoint(x: body.maxX - r, y: body.maxY - r), radius: r,
                 startAngle: .degrees(0), endAngle: .degrees(90), clockwise: false)
        addTail(&p, edge: .bottom, rect: rect, body: body)
        p.addLine(to: CGPoint(x: body.minX + r, y: body.maxY))
        p.addArc(center: CGPoint(x: body.minX + r, y: body.maxY - r), radius: r,
                 startAngle: .degrees(90), endAngle: .degrees(180), clockwise: false)
        addTail(&p, edge: .left, rect: rect, body: body)
        p.addLine(to: CGPoint(x: body.minX, y: body.minY + r))
        p.addArc(center: CGPoint(x: body.minX + r, y: body.minY + r), radius: r,
                 startAngle: .degrees(180), endAngle: .degrees(270), clockwise: false)
        p.closeSubpath()
        return p
    }

    /// Inserts the tail (base → apex → base) into the outline when `edge` is the
    /// tail side; the pen is walking this edge clockwise, so bases are ordered
    /// along the walk direction and the apex points outward to `rect`'s edge.
    private func addTail(_ p: inout Path, edge: TailSide, rect: CGRect, body: CGRect) {
        guard edge == tailSide else { return }
        let r = cornerRadius
        // Keep the tail's base within the straight run of its edge (between the
        // rounded corners) so the outline stays valid even for tiny bubbles.
        func clamp(_ v: CGFloat, _ lo: CGFloat, _ hi: CGFloat) -> CGFloat {
            min(max(v, lo), max(lo, hi))
        }
        switch edge {
        case .top:
            let x = clamp(body.minX + tailInset, body.minX + r, body.maxX - r - tailWidth)
            p.addLine(to: CGPoint(x: x, y: body.minY))
            p.addLine(to: CGPoint(x: x + tailWidth / 2, y: rect.minY))
            p.addLine(to: CGPoint(x: x + tailWidth, y: body.minY))
        case .right:
            let y = clamp(body.minY + tailInset, body.minY + r, body.maxY - r - tailWidth)
            p.addLine(to: CGPoint(x: body.maxX, y: y))
            p.addLine(to: CGPoint(x: rect.maxX, y: y + tailWidth / 2))
            p.addLine(to: CGPoint(x: body.maxX, y: y + tailWidth))
        case .bottom:
            let x = clamp(body.maxX - tailInset, body.minX + r + tailWidth, body.maxX - r)
            p.addLine(to: CGPoint(x: x, y: body.maxY))
            p.addLine(to: CGPoint(x: x - tailWidth / 2, y: rect.maxY))
            p.addLine(to: CGPoint(x: x - tailWidth, y: body.maxY))
        case .left:
            let y = clamp(body.maxY - tailInset, body.minY + r + tailWidth, body.maxY - r)
            p.addLine(to: CGPoint(x: body.minX, y: y))
            p.addLine(to: CGPoint(x: rect.minX, y: y - tailWidth / 2))
            p.addLine(to: CGPoint(x: body.minX, y: y - tailWidth))
        }
    }
}

extension CGPoint {
    func scaled(_ s: CGFloat) -> CGPoint { CGPoint(x: x * s, y: y * s) }
}
extension CGRect {
    func scaled(_ s: CGFloat) -> CGRect {
        CGRect(x: minX * s, y: minY * s, width: width * s, height: height * s)
    }
}
