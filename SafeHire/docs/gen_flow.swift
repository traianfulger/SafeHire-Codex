import AppKit

let width: Int = 2200
let height: Int = 1500

let image = NSImage(size: NSSize(width: width, height: height))
image.lockFocus()

NSColor.white.setFill()
NSBezierPath(rect: NSRect(x: 0, y: 0, width: width, height: height)).fill()

func drawText(_ text: String, in rect: NSRect, size: CGFloat = 18, bold: Bool = false) {
    let paragraph = NSMutableParagraphStyle()
    paragraph.alignment = .center
    let font = bold ? NSFont.boldSystemFont(ofSize: size) : NSFont.systemFont(ofSize: size)
    let attrs: [NSAttributedString.Key: Any] = [
        .font: font,
        .foregroundColor: NSColor.black,
        .paragraphStyle: paragraph
    ]
    let attributed = NSAttributedString(string: text, attributes: attrs)
    attributed.draw(in: rect)
}

func box(_ x: CGFloat, _ y: CGFloat, _ w: CGFloat, _ h: CGFloat, _ text: String, _ fill: NSColor) {
    let r = NSRect(x: x, y: y, width: w, height: h)
    fill.setFill()
    let p = NSBezierPath(roundedRect: r, xRadius: 12, yRadius: 12)
    p.fill()
    NSColor(calibratedRed: 0.17, green: 0.30, blue: 0.49, alpha: 1).setStroke()
    p.lineWidth = 2
    p.stroke()
    drawText(text, in: NSRect(x: x+8, y: y+h/2-14, width: w-16, height: 40), size: 18)
}

func arrow(_ x1: CGFloat, _ y1: CGFloat, _ x2: CGFloat, _ y2: CGFloat, _ label: String? = nil) {
    NSColor(calibratedRed: 0.12, green: 0.16, blue: 0.22, alpha: 1).setStroke()
    let line = NSBezierPath()
    line.move(to: NSPoint(x: x1, y: y1))
    line.line(to: NSPoint(x: x2, y: y2))
    line.lineWidth = 2.4
    line.stroke()

    let angle = atan2(y2 - y1, x2 - x1)
    let ah: CGFloat = 10
    let aw: CGFloat = 6
    let tip = NSPoint(x: x2, y: y2)
    let left = NSPoint(x: x2 - ah*cos(angle) + aw*sin(angle), y: y2 - ah*sin(angle) - aw*cos(angle))
    let right = NSPoint(x: x2 - ah*cos(angle) - aw*sin(angle), y: y2 - ah*sin(angle) + aw*cos(angle))
    let tri = NSBezierPath()
    tri.move(to: tip)
    tri.line(to: left)
    tri.line(to: right)
    tri.close()
    NSColor(calibratedRed: 0.12, green: 0.16, blue: 0.22, alpha: 1).setFill()
    tri.fill()

    if let label = label {
        drawText(label, in: NSRect(x: (x1+x2)/2 + 8, y: (y1+y2)/2 + 8, width: 40, height: 20), size: 14)
    }
}

let blue = NSColor(calibratedRed: 0.93, green: 0.96, blue: 1.00, alpha: 1)
let green = NSColor(calibratedRed: 0.91, green: 1.00, blue: 0.95, alpha: 1)
let orange = NSColor(calibratedRed: 1.00, green: 0.95, blue: 0.90, alpha: 1)
let red = NSColor(calibratedRed: 1.00, green: 0.91, blue: 0.91, alpha: 1)

drawText("SafeHire Main Flow Diagram", in: NSRect(x: 40, y: 1440, width: 700, height: 40), size: 34, bold: true)

// Boxes
box(50, 1290, 500, 80, "Upload: 1-10 Resumes + 1 JD", blue)
box(50, 1170, 500, 80, "UI Validation (count/size/type)", blue)
box(50, 1050, 500, 80, "Text Extraction Service", blue)
box(50, 930, 500, 80, "Privacy Shield (Regex Redaction)", blue)
box(50, 810, 500, 80, "Masked Resume + Candidate Alias", blue)

box(620, 930, 500, 80, "Secure PII Map (In-Memory)", blue)
box(620, 810, 500, 80, "ResumeContextStore", blue)
box(620, 1050, 500, 80, "JD Text", blue)
box(620, 1170, 500, 80, "Supervisor: Build Proof Points", blue)
box(620, 1290, 500, 80, "Worker Loop Candidate x Proof Point", blue)

box(1190, 1290, 500, 80, "Tool: SearchResume(query)", blue)
box(1760, 1290, 390, 80, "Evidence found?", orange)
box(1190, 1170, 500, 80, "Tool: GetProjectDetails(keyword)", blue)
box(1190, 1050, 500, 80, "Context Compaction (top chunks)", blue)
box(1190, 930, 500, 80, "Gemini API Key configured?", orange)
box(1190, 810, 500, 80, "LLM Call: generateContent", green)
box(1760, 810, 390, 80, "Deterministic Fallback", red)
box(1190, 690, 500, 80, "LLM call success?", orange)
box(1190, 570, 500, 80, "Parse JSON output", blue)
box(1190, 450, 500, 80, "Critic Cross-Validation", blue)
box(1190, 330, 500, 80, "Weighted Candidate Score", blue)
box(1190, 210, 500, 80, "UI: Grid + Audit Paths + Thought Log", blue)
box(1760, 210, 390, 80, "QuestPDF Report Export", blue)

box(620, 570, 500, 80, "LLM Trace Logger", green)
box(620, 450, 500, 80, "Console Logs", blue)
box(620, 330, 500, 80, "logs/llm-calls.log", blue)

// Arrows
arrow(300, 1290, 300, 1250)
arrow(300, 1170, 300, 1130)
arrow(300, 1050, 300, 1010)
arrow(300, 930, 300, 890)
arrow(550, 970, 620, 970)
arrow(550, 850, 620, 850)
arrow(550, 1090, 620, 1090)
arrow(870, 1050, 870, 1250)
arrow(870, 1170, 870, 1370)
arrow(1120, 1330, 1190, 1330)
arrow(1690, 1330, 1760, 1330)
arrow(1440, 1290, 1440, 1250)
arrow(1440, 1170, 1440, 1130)
arrow(1440, 1050, 1440, 1010)
arrow(1440, 930, 1440, 890, "Yes")
arrow(1690, 970, 1760, 850, "No")
arrow(1440, 810, 1440, 770)
arrow(1440, 690, 1440, 650, "Yes")
arrow(1690, 730, 1760, 850, "No")
arrow(1440, 570, 1440, 530)
arrow(1955, 810, 1440, 490)
arrow(1440, 450, 1440, 410)
arrow(1440, 330, 1440, 290)
arrow(1690, 370, 1760, 250)
arrow(1190, 850, 1120, 610)
arrow(870, 570, 870, 530)
arrow(870, 450, 870, 410)

image.unlockFocus()

let out = URL(fileURLWithPath: "/Users/admin/Documents/SafeHire-Codex/SafeHire/docs/FLOW.png")
if let tiff = image.tiffRepresentation,
   let rep = NSBitmapImageRep(data: tiff),
   let data = rep.representation(using: .png, properties: [:]) {
    try data.write(to: out)
    print(out.path)
} else {
    fputs("Failed to encode PNG\n", stderr)
    exit(1)
}
