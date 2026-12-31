import ActivityKit
import AppIntents
import SwiftUI
import WidgetKit

@main
struct IslandWidgetBundle: WidgetBundle {
    var body: some Widget { PetLiveActivity() }
}

// 8x8 sprite: X = body, o = eye or mouth, . = empty
struct PetSprite: View {
    let action: String

    private var rows: [String] {
        let eyes = action == "play" || action == "eat" ? "XXXXXXXX" : "XXoXXoXX"
        let top = action == "play" || action == "eat" ? "XoXXXXoX" : "XXoXXoXX"
        let mouth: String
        switch action {
        case "eat": mouth = "XXooooXX"
        case "play": mouth = "XXooooXX"
        case "full", "hungry": mouth = "XXXXXXXX"
        default: mouth = "XXXooXXX"
        }
        return [".X....X.", ".XX..XX.", "XXXXXXXX", top, eyes, mouth, "XXXXXXXX", ".XX..XX."]
    }

    var body: some View {
        Canvas { context, size in
            let cell = min(size.width, size.height) / 8
            for (y, row) in rows.enumerated() {
                for (x, pixel) in row.enumerated() where pixel != "." {
                    let rect = CGRect(x: CGFloat(x) * cell, y: CGFloat(y) * cell,
                                      width: cell, height: cell)
                    context.fill(Path(rect), with: .color(pixel == "o" ? .black : .orange))
                }
            }
        }
        .aspectRatio(1, contentMode: .fit)
    }
}

struct PetControls: View {
    let state: PetAttributes.ContentState

    var body: some View {
        VStack(spacing: 8) {
            Text("Food \(state.food)/5   Joy \(state.joy)/5")
                .font(.caption.monospacedDigit())
            HStack {
                Button(intent: FeedIntent()) { Text("Feed").frame(maxWidth: .infinity) }
                Button(intent: PlayIntent()) { Text("Play").frame(maxWidth: .infinity) }
            }
            .tint(.orange)
        }
    }
}

struct PetLiveActivity: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: PetAttributes.self) { context in
            HStack(spacing: 16) {
                PetSprite(action: context.state.action).frame(width: 56, height: 56)
                PetControls(state: context.state)
            }
            .padding()
        } dynamicIsland: { context in
            DynamicIsland {
                DynamicIslandExpandedRegion(.leading) {
                    PetSprite(action: context.state.action).frame(width: 48, height: 48)
                }
                DynamicIslandExpandedRegion(.trailing) {
                    Text(context.state.mood).font(.headline)
                }
                DynamicIslandExpandedRegion(.bottom) {
                    PetControls(state: context.state)
                }
            } compactLeading: {
                PetSprite(action: context.state.action).frame(width: 22, height: 22)
            } compactTrailing: {
                Text("\(context.state.food)/5").font(.caption.monospacedDigit())
            } minimal: {
                PetSprite(action: context.state.action).frame(width: 22, height: 22)
            }
        }
    }
}
