import ActivityKit
import AppIntents
import SwiftUI
import WidgetKit

@main
struct IslandWidgetBundle: WidgetBundle {
    var body: some Widget {
        PetLiveActivity()
        CustomLiveActivity()
        PetHomeWidget()
    }
}

struct AnimatedIslandPet: View {
    let state: PetAttributes.ContentState
    let size: CGFloat
    var showProp: Bool = true

    private var hopY: CGFloat {
        guard !state.isSleeping else { return 0 }
        return state.animTick % 2 == 1 ? -3 : 0
    }

    private var tiltDegrees: Double {
        guard !state.isSleeping else { return 0 }
        switch state.action {
        case "play", "trick": return state.animTick % 2 == 1 ? 6 : -6
        case "eat", "clean": return state.animTick % 2 == 1 ? -4 : 4
        default: return 0
        }
    }

    var body: some View {
        ZStack(alignment: .bottomTrailing) {
            Circle()
                .fill(state.theme.color.opacity(state.isSleeping ? 0.12 : 0.24))
                .frame(width: size + 8, height: size + 8)
                .scaleEffect(state.animTick % 2 == 1 ? 1.06 : 0.96)

            PetSprite(state: state)
                .frame(width: size, height: size)
                .rotationEffect(.degrees(tiltDegrees))
                .offset(y: hopY)

            if showProp {
                PetActionProp(action: state.action, isSleeping: state.isSleeping)
                    .frame(width: size * 0.42, height: size * 0.42)
                    .offset(x: 4, y: 2)
                    .scaleEffect(state.animTick % 2 == 1 ? 1.12 : 0.95)
            }
        }
        .animation(.spring(response: 0.35, dampingFraction: 0.55), value: state.animTick)
    }
}

struct StatDots: View {
    let label: String
    let value: Int
    let tint: Color

    var body: some View {
        HStack(spacing: 3) {
            Text(label)
                .font(.system(size: 10, weight: .semibold))
                .foregroundStyle(.secondary)
            HStack(spacing: 2) {
                ForEach(0..<5, id: \.self) { idx in
                    RoundedRectangle(cornerRadius: 1.5)
                        .fill(idx < value ? tint : Color.secondary.opacity(0.25))
                        .frame(width: 6, height: 6)
                }
            }
        }
    }
}

struct PetControls: View {
    let state: PetAttributes.ContentState

    var body: some View {
        VStack(spacing: 6) {
            HStack {
                StatDots(label: "F", value: state.food, tint: state.theme.color)
                Spacer(minLength: 4)
                StatDots(label: "J", value: state.joy, tint: .yellow)
                Spacer(minLength: 4)
                StatDots(label: "E", value: state.energy, tint: .cyan)
                Spacer(minLength: 4)
                StatDots(label: "C", value: state.cleanliness, tint: .green)
            }

            HStack(spacing: 6) {
                Button(intent: FeedIntent()) {
                    Label("Feed", systemImage: "fork.knife")
                        .labelStyle(.titleOnly)
                        .font(.caption2.bold())
                        .frame(maxWidth: .infinity)
                }
                Button(intent: PlayIntent()) {
                    Label("Play", systemImage: "gamecontroller")
                        .labelStyle(.titleOnly)
                        .font(.caption2.bold())
                        .frame(maxWidth: .infinity)
                }
                Button(intent: SleepIntent()) {
                    Label(state.isSleeping ? "Wake" : "Nap", systemImage: "moon.zzz")
                        .labelStyle(.titleOnly)
                        .font(.caption2.bold())
                        .frame(maxWidth: .infinity)
                }
                Button(intent: CleanIntent()) {
                    Label("Clean", systemImage: "bubbles.and.sparkles")
                        .labelStyle(.titleOnly)
                        .font(.caption2.bold())
                        .frame(maxWidth: .infinity)
                }
            }
            .tint(state.theme.color)
        }
    }
}

struct PetLiveActivity: Widget {
    private func actionSymbol(for state: PetAttributes.ContentState) -> String {
        if state.isSleeping { return "moon.zzz.fill" }
        switch state.action {
        case "eat": return "fork.knife"
        case "play": return "gamecontroller.fill"
        case "clean": return "bubbles.and.sparkles"
        case "pat": return "heart.fill"
        case "trick": return "star.fill"
        default: return "sparkles"
        }
    }

    var body: some WidgetConfiguration {
        ActivityConfiguration(for: PetAttributes.self) { context in
            VStack(spacing: 10) {
                HStack(spacing: 12) {
                    AnimatedIslandPet(state: context.state, size: 46)
                    VStack(alignment: .leading, spacing: 3) {
                        HStack {
                            Text("\(context.state.name)")
                                .font(.headline)
                                .foregroundStyle(.white)
                            Text(context.state.stage.rawValue.uppercased())
                                .font(.system(size: 9, weight: .heavy))
                                .padding(.horizontal, 6)
                                .padding(.vertical, 2)
                                .background(context.state.theme.color.opacity(0.25), in: Capsule())
                                .foregroundStyle(context.state.theme.color)
                            Spacer()
                            HStack(spacing: 4) {
                                Image(systemName: actionSymbol(for: context.state))
                                    .symbolEffect(.bounce, value: context.state.animTick)
                                Text(context.state.mood)
                                    .contentTransition(.interpolate)
                            }
                            .font(.caption2.bold())
                            .padding(.horizontal, 8)
                            .padding(.vertical, 3)
                            .background(context.state.theme.color.opacity(0.2), in: Capsule())
                            .foregroundStyle(context.state.theme.color)
                        }
                        HStack(spacing: 4) {
                            Text("\(context.state.xp) XP")
                                .contentTransition(.numericText())
                            Text("·")
                            Text("Next tick:")
                            Text(context.state.nextDecayDate, style: .timer)
                                .monospacedDigit()
                        }
                        .font(.caption2)
                        .foregroundStyle(.white.opacity(0.65))
                    }
                }
                PetControls(state: context.state)
            }
            .padding()
            .activityBackgroundTint(Color.black.opacity(0.88))
            .activitySystemActionForegroundColor(context.state.theme.color)
        } dynamicIsland: { context in
            DynamicIsland {
                DynamicIslandExpandedRegion(.leading) {
                    AnimatedIslandPet(state: context.state, size: 40)
                }
                DynamicIslandExpandedRegion(.trailing) {
                    VStack(alignment: .trailing, spacing: 3) {
                        HStack(spacing: 4) {
                            Image(systemName: actionSymbol(for: context.state))
                                .symbolEffect(.bounce, value: context.state.animTick)
                            Text(context.state.mood)
                                .contentTransition(.interpolate)
                        }
                        .font(.caption.bold())
                        .padding(.horizontal, 8)
                        .padding(.vertical, 3)
                        .background(context.state.theme.color.opacity(0.22), in: Capsule())
                        .foregroundStyle(context.state.theme.color)
                        Text("\(context.state.name) · \(context.state.stage.rawValue) · \(context.state.xp) XP")
                            .font(.caption2)
                            .foregroundStyle(.secondary)
                            .contentTransition(.numericText())
                    }
                }
                DynamicIslandExpandedRegion(.bottom) {
                    PetControls(state: context.state)
                }
            } compactLeading: {
                PetSprite(state: context.state)
                    .frame(width: 22, height: 22)
                    .rotationEffect(.degrees(context.state.animTick % 2 == 1 ? 5 : -5))
                    .animation(.spring(response: 0.3, dampingFraction: 0.5), value: context.state.animTick)
            } compactTrailing: {
                Text(context.state.shortMood)
                    .font(.caption2.bold())
                    .foregroundStyle(context.state.theme.color)
                    .contentTransition(.interpolate)
            } minimal: {
                PetSprite(state: context.state)
                    .frame(width: 22, height: 22)
                    .scaleEffect(context.state.animTick % 2 == 1 ? 1.08 : 1.0)
                    .animation(.spring(response: 0.3, dampingFraction: 0.5), value: context.state.animTick)
            }
        }
    }
}

struct CustomLiveActivity: Widget {
    var body: some WidgetConfiguration {
        ActivityConfiguration(for: CustomIslandAttributes.self) { context in
            HStack(spacing: 12) {
                Image(systemName: context.state.icon)
                    .font(.title2)
                    .foregroundStyle(context.state.accent.color)
                    .frame(width: 40, height: 40)
                    .background(context.state.accent.color.opacity(0.15), in: RoundedRectangle(cornerRadius: 10))

                VStack(alignment: .leading, spacing: 2) {
                    HStack {
                        Text(context.state.title).font(.headline).lineLimit(1)
                        Spacer()
                        Text(context.state.statusText)
                            .font(.caption2.bold())
                            .padding(.horizontal, 6)
                            .padding(.vertical, 2)
                            .background(context.state.accent.color.opacity(0.2), in: Capsule())
                    }
                    Text(context.state.subtitle)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .lineLimit(1)
                    if let target = context.state.targetDate {
                        Text(target, style: .timer)
                            .font(.caption.monospacedDigit().bold())
                            .foregroundStyle(context.state.accent.color)
                    } else if context.state.showElapsedTimer {
                        Text(context.state.startedAt, style: .timer)
                            .font(.caption.monospacedDigit())
                            .foregroundStyle(.secondary)
                    }
                }

                Button(intent: TriggerCustomActionIntent()) {
                    Text(context.state.actionLabel)
                        .font(.caption.bold())
                }
                .buttonStyle(.borderedProminent)
                .tint(context.state.accent.color)
            }
            .padding()
        } dynamicIsland: { context in
            DynamicIsland {
                DynamicIslandExpandedRegion(.leading) {
                    Image(systemName: context.state.icon)
                        .font(.title2)
                        .foregroundStyle(context.state.accent.color)
                }
                DynamicIslandExpandedRegion(.trailing) {
                    VStack(alignment: .trailing, spacing: 2) {
                        Text(context.state.statusText)
                            .font(.caption.bold())
                            .foregroundStyle(context.state.accent.color)
                        if let target = context.state.targetDate {
                            Text(target, style: .timer)
                                .font(.caption2.monospacedDigit())
                        } else if context.state.showElapsedTimer {
                            Text(context.state.startedAt, style: .timer)
                                .font(.caption2.monospacedDigit())
                                .foregroundStyle(.secondary)
                        }
                    }
                }
                DynamicIslandExpandedRegion(.bottom) {
                    HStack {
                        VStack(alignment: .leading, spacing: 2) {
                            Text(context.state.title).font(.headline).lineLimit(1)
                            Text(context.state.subtitle).font(.caption).foregroundStyle(.secondary).lineLimit(1)
                        }
                        Spacer()
                        Button(intent: TriggerCustomActionIntent()) {
                            Text(context.state.actionLabel)
                                .font(.caption.bold())
                        }
                        .buttonStyle(.borderedProminent)
                        .tint(context.state.accent.color)
                    }
                }
            } compactLeading: {
                Image(systemName: context.state.icon)
                    .foregroundStyle(context.state.accent.color)
            } compactTrailing: {
                if let target = context.state.targetDate {
                    Text(target, style: .timer)
                        .font(.caption2.monospacedDigit())
                        .frame(maxWidth: 44)
                } else {
                    Text(context.state.statusText)
                        .font(.caption2.bold())
                        .foregroundStyle(context.state.accent.color)
                }
            } minimal: {
                Image(systemName: context.state.icon)
                    .foregroundStyle(context.state.accent.color)
            }
        }
    }
}

struct PetTimelineEntry: TimelineEntry {
    let date: Date
    let state: PetAttributes.ContentState
}

struct PetTimelineProvider: TimelineProvider {
    func placeholder(in context: Context) -> PetTimelineEntry {
        PetTimelineEntry(date: .now, state: PetAttributes.ContentState())
    }

    func getSnapshot(in context: Context, completion: @escaping (PetTimelineEntry) -> Void) {
        completion(PetTimelineEntry(date: .now, state: PetStore.load()))
    }

    func getTimeline(in context: Context, completion: @escaping (Timeline<PetTimelineEntry>) -> Void) {
        let state = PetStore.load()
        let nextRefresh = Date().addingTimeInterval(15 * 60)
        completion(Timeline(entries: [PetTimelineEntry(date: .now, state: state)], policy: .after(nextRefresh)))
    }
}

struct PetHomeWidget: Widget {
    let kind = "PetHomeWidget"

    var body: some WidgetConfiguration {
        StaticConfiguration(kind: kind, provider: PetTimelineProvider()) { entry in
            PetHomeWidgetView(state: entry.state)
                .containerBackground(.fill.tertiary, for: .widget)
        }
        .configurationDisplayName("Pixel Pet")
        .description("Keep an eye on your Pixel Pet right from your Home or Lock Screen.")
        .supportedFamilies([.systemSmall, .systemMedium, .accessoryRectangular])
    }
}

struct PetHomeWidgetView: View {
    @Environment(\.widgetFamily) var family
    let state: PetAttributes.ContentState

    var body: some View {
        switch family {
        case .accessoryRectangular:
            HStack(spacing: 8) {
                PetSprite(state: state).frame(width: 34, height: 34)
                VStack(alignment: .leading, spacing: 2) {
                    Text("\(state.name) · \(state.mood)").font(.headline)
                    Text("F:\(state.food) J:\(state.joy) E:\(state.energy)")
                        .font(.caption2.monospacedDigit())
                }
            }
        case .systemSmall:
            VStack(spacing: 6) {
                HStack {
                    Text(state.name).font(.caption.bold())
                    Spacer()
                    Text(state.mood).font(.caption2).foregroundStyle(state.theme.color)
                }
                PetSprite(state: state).frame(width: 52, height: 52)
                HStack(spacing: 6) {
                    Button(intent: FeedIntent()) { Text("Feed").font(.caption2.bold()) }
                    Button(intent: PlayIntent()) { Text("Play").font(.caption2.bold()) }
                }
                .buttonStyle(.bordered)
                .tint(state.theme.color)
            }
        default:
            HStack(spacing: 14) {
                VStack(spacing: 4) {
                    PetSprite(state: state).frame(width: 58, height: 58)
                    Text("\(state.stage.rawValue) · \(state.xp) XP")
                        .font(.caption2)
                        .foregroundStyle(.secondary)
                }
                VStack(alignment: .leading, spacing: 6) {
                    HStack {
                        Text(state.name).font(.headline)
                        Spacer()
                        Text(state.mood).font(.caption.bold()).foregroundStyle(state.theme.color)
                    }
                    PetControls(state: state)
                }
            }
        }
    }
}
