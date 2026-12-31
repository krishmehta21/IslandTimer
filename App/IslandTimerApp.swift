import ActivityKit
import AppIntents
import SwiftUI

struct PetShortcuts: AppShortcutsProvider {
    static var appShortcuts: [AppShortcut] {
        AppShortcut(
            intent: FeedIntent(),
            phrases: ["Feed my pet in \(.applicationName)", "Feed pixel pet in \(.applicationName)"],
            shortTitle: "Feed Pet",
            systemImageName: "fork.knife"
        )
        AppShortcut(
            intent: PlayIntent(),
            phrases: ["Play with my pet in \(.applicationName)"],
            shortTitle: "Play with Pet",
            systemImageName: "gamecontroller"
        )
        AppShortcut(
            intent: SleepIntent(),
            phrases: ["Toggle pet sleep in \(.applicationName)"],
            shortTitle: "Sleep Pet",
            systemImageName: "moon.zzz"
        )
        AppShortcut(
            intent: CleanIntent(),
            phrases: ["Clean my pet in \(.applicationName)"],
            shortTitle: "Clean Pet",
            systemImageName: "bubbles.and.sparkles"
        )
        AppShortcut(
            intent: PatIntent(),
            phrases: ["Pet my pixel pet in \(.applicationName)"],
            shortTitle: "Pat Pet",
            systemImageName: "heart.fill"
        )
        AppShortcut(
            intent: TrickIntent(),
            phrases: ["Do a trick in \(.applicationName)"],
            shortTitle: "Pet Trick",
            systemImageName: "star.fill"
        )
    }
}

@main
struct IslandTimerApp: App {
    var body: some Scene {
        WindowGroup {
            ContentView()
                .preferredColorScheme(.dark)
        }
    }
}

struct ContentView: View {
    var body: some View {
        TabView {
            PetTabView()
                .tabItem { Label("Pixel Pet", systemImage: "pawprint.fill") }

            AntigravityTabView()
                .tabItem { Label("Antigravity", systemImage: "cpu.fill") }

            CustomPinTabView()
                .tabItem { Label("Custom Island", systemImage: "sparkles") }
        }
        .tint(.orange)
    }
}

// MARK: - App Logo & Dynamic Island Preview

struct AppLogoBadge: View {
    let pet: PetAttributes.ContentState

    var body: some View {
        ZStack {
            RoundedRectangle(cornerRadius: 14, style: .continuous)
                .fill(
                    LinearGradient(
                        colors: [Color(red: 0.12, green: 0.11, blue: 0.18), Color(red: 0.06, green: 0.06, blue: 0.09)],
                        startPoint: .topLeading,
                        endPoint: .bottomTrailing
                    )
                )
                .overlay(
                    RoundedRectangle(cornerRadius: 14, style: .continuous)
                        .stroke(pet.theme.color.opacity(0.6), lineWidth: 1.5)
                )

            VStack(spacing: 2) {
                Capsule()
                    .fill(.black)
                    .frame(width: 18, height: 5)
                PetSprite(state: pet)
                    .frame(width: 24, height: 24)
            }
        }
        .frame(width: 46, height: 46)
    }
}

struct DynamicIslandPreviewPill: View {
    let pet: PetAttributes.ContentState
    @State private var expanded = false

    var body: some View {
        VStack(spacing: 6) {
            HStack {
                Text("ISLAND PREVIEW")
                    .font(.system(size: 10, weight: .heavy))
                    .foregroundStyle(.secondary)
                Spacer()
                Text(expanded ? "Tap to collapse" : "Tap to expand")
                    .font(.caption2)
                    .foregroundStyle(.secondary)
            }

            Group {
                if expanded {
                    VStack(spacing: 10) {
                        HStack {
                            ZStack(alignment: .bottomTrailing) {
                                PetSprite(state: pet).frame(width: 36, height: 36)
                                PetActionProp(action: pet.action, isSleeping: pet.isSleeping)
                                    .frame(width: 14, height: 14)
                                    .offset(x: 3, y: 2)
                            }
                            Spacer()
                            VStack(alignment: .trailing, spacing: 2) {
                                Text(pet.mood)
                                    .font(.caption.bold())
                                    .foregroundStyle(pet.theme.color)
                                Text("\(pet.name) · \(pet.stage.rawValue) · \(pet.xp) XP")
                                    .font(.caption2)
                                    .foregroundStyle(.secondary)
                            }
                        }
                        HStack(spacing: 8) {
                            MiniPillStat(label: "F", value: pet.food, color: pet.theme.color)
                            MiniPillStat(label: "J", value: pet.joy, color: .yellow)
                            MiniPillStat(label: "E", value: pet.energy, color: .cyan)
                            MiniPillStat(label: "C", value: pet.cleanliness, color: .green)
                        }
                    }
                    .padding(14)
                    .frame(maxWidth: .infinity)
                    .background(Color.black, in: RoundedRectangle(cornerRadius: 26, style: .continuous))
                    .overlay(
                        RoundedRectangle(cornerRadius: 26, style: .continuous)
                            .stroke(Color.white.opacity(0.14), lineWidth: 1)
                    )
                } else {
                    HStack(spacing: 14) {
                        PetSprite(state: pet).frame(width: 20, height: 20)
                        Spacer()
                        Text(pet.shortMood)
                            .font(.caption2.bold())
                            .foregroundStyle(pet.theme.color)
                    }
                    .padding(.horizontal, 14)
                    .padding(.vertical, 8)
                    .frame(width: 190)
                    .background(Color.black, in: Capsule())
                    .overlay(Capsule().stroke(Color.white.opacity(0.16), lineWidth: 1))
                }
            }
            .animation(.spring(response: 0.35, dampingFraction: 0.78), value: expanded)
            .onTapGesture { expanded.toggle() }
        }
    }
}

struct MiniPillStat: View {
    let label: String
    let value: Int
    let color: Color

    var body: some View {
        HStack(spacing: 3) {
            Text(label).font(.system(size: 9, weight: .bold)).foregroundStyle(.secondary)
            Text("\(value)/5").font(.system(size: 10, weight: .bold, design: .monospaced)).foregroundStyle(color)
        }
        .frame(maxWidth: .infinity)
        .padding(.vertical, 4)
        .background(Color.white.opacity(0.08), in: Capsule())
    }
}

// MARK: - Habitat Backdrop & Particles

struct ParticleBurst: Identifiable {
    let id = UUID()
    let symbol: String
    let color: Color
    let xOffset: CGFloat
}

struct HabitatBackground: View {
    let isSleeping: Bool
    let themeColor: Color

    private var period: String {
        if isSleeping { return "night" }
        let hour = Calendar.current.component(.hour, from: .now)
        if (6...16).contains(hour) { return "day" }
        if (17...19).contains(hour) { return "sunset" }
        return "night"
    }

    private var colors: [Color] {
        switch period {
        case "day":
            return [Color(red: 0.11, green: 0.22, blue: 0.38), Color(red: 0.08, green: 0.11, blue: 0.16)]
        case "sunset":
            return [Color(red: 0.34, green: 0.15, blue: 0.28), Color(red: 0.10, green: 0.08, blue: 0.14)]
        default:
            return [Color(red: 0.07, green: 0.07, blue: 0.16), Color(red: 0.04, green: 0.04, blue: 0.07)]
        }
    }

    var body: some View {
        ZStack {
            LinearGradient(colors: colors, startPoint: .top, endPoint: .bottom)

            if period == "night" {
                VStack {
                    HStack {
                        Image(systemName: "moon.stars.fill")
                            .font(.caption)
                            .foregroundStyle(.yellow.opacity(0.6))
                        Spacer()
                        Image(systemName: "sparkle")
                            .font(.system(size: 8))
                            .foregroundStyle(.white.opacity(0.45))
                    }
                    .padding(16)
                    Spacer()
                }
            } else if period == "day" {
                VStack {
                    HStack {
                        Spacer()
                        Circle()
                            .fill(.yellow.opacity(0.35))
                            .frame(width: 26, height: 26)
                            .blur(radius: 2)
                    }
                    .padding(16)
                    Spacer()
                }
            }
        }
        .clipShape(RoundedRectangle(cornerRadius: 26, style: .continuous))
        .overlay(
            RoundedRectangle(cornerRadius: 26, style: .continuous)
                .stroke(themeColor.opacity(0.4), lineWidth: 1.5)
        )
    }
}

// MARK: - Pixel Pet Tab

struct PetTabView: View {
    @State private var pet = PetStore.load()
    @State private var message = ""
    @State private var bounce = false
    @State private var islandActive = !Activity<PetAttributes>.activities.isEmpty
    @State private var showCustomize = false
    @State private var showMiniGame = false
    @State private var particles: [ParticleBurst] = []
    @State private var particlesVisible = false
    @State private var hapticTap = 0
    @State private var evolutionTrigger = 0
    @State private var evolutionBanner: String? = nil

    var body: some View {
        ScrollView {
            VStack(spacing: 16) {
                // Header with Logo + Status Pill
                HStack(spacing: 12) {
                    AppLogoBadge(pet: pet)

                    VStack(alignment: .leading, spacing: 2) {
                        Text("Pixel Pet")
                            .font(.title2.bold())
                        Text("Dynamic Island Companion")
                            .font(.caption)
                            .foregroundStyle(.secondary)
                    }

                    Spacer()

                    HStack(spacing: 5) {
                        Circle()
                            .fill(islandActive ? Color.green : Color.secondary.opacity(0.5))
                            .frame(width: 7, height: 7)
                        Text(islandActive ? "Island Live" : "Island Off")
                            .font(.caption2.bold())
                    }
                    .padding(.horizontal, 10)
                    .padding(.vertical, 6)
                    .background(.ultraThinMaterial, in: Capsule())
                }

                // In-app Dynamic Island Live Preview
                DynamicIslandPreviewPill(pet: pet)

                // Hero Living Pet Stage
                TimelineView(.periodic(from: .now, by: 0.45)) { context in
                    let tick = Int(context.date.timeIntervalSince1970 * 2)
                    let isBlinking = (tick % 9 == 0)
                    let breathY: CGFloat = (tick % 2 == 0) ? -2 : 2

                    ZStack {
                        HabitatBackground(isSleeping: pet.isSleeping, themeColor: pet.theme.color)

                        VStack(spacing: 14) {
                            if let banner = evolutionBanner {
                                Text(banner)
                                    .font(.caption.monospaced().bold())
                                    .padding(.horizontal, 12)
                                    .padding(.vertical, 5)
                                    .background(Color.yellow, in: Capsule())
                                    .foregroundStyle(.black)
                                    .transition(.scale.combined(with: .opacity))
                            } else {
                                Text(pet.mood)
                                    .font(.subheadline.bold())
                                    .foregroundStyle(.white)
                                    .padding(.horizontal, 14)
                                    .padding(.vertical, 7)
                                    .background(pet.theme.color.opacity(0.28), in: Capsule())
                                    .overlay(Capsule().stroke(pet.theme.color.opacity(0.55), lineWidth: 1))
                            }

                            ZStack {
                                Circle()
                                    .fill(pet.theme.color.opacity(0.18))
                                    .frame(width: 150, height: 150)
                                    .blur(radius: 18)

                                HStack(alignment: .bottom, spacing: 6) {
                                    PetSprite(state: pet, isBlinking: isBlinking)
                                        .frame(width: 112, height: 112)
                                    PetActionProp(action: pet.action, isSleeping: pet.isSleeping)
                                        .frame(width: 32, height: 32)
                                        .offset(y: -8)
                                }
                                .contentShape(Rectangle())
                                .onTapGesture {
                                    triggerParticles("♥", color: .pink)
                                    apply { $0.pat() }
                                }
                                .scaleEffect(bounce ? 1.12 : 1.0)
                                .offset(y: bounce ? -10 : breathY)
                                .animation(.spring(response: 0.3, dampingFraction: 0.45), value: bounce)
                                .animation(.easeInOut(duration: 0.4), value: breathY)

                                // Floating particle burst
                                ForEach(particles) { p in
                                    Text(p.symbol)
                                        .font(.headline.bold())
                                        .foregroundStyle(p.color)
                                        .offset(x: p.xOffset, y: particlesVisible ? -72 : -10)
                                        .opacity(particlesVisible ? 0 : 1)
                                        .animation(.easeOut(duration: 0.85), value: particlesVisible)
                                }
                            }
                            .padding(.vertical, 4)

                            VStack(spacing: 6) {
                                HStack(spacing: 8) {
                                    Text(pet.name)
                                        .font(.title3.bold())
                                    Text(pet.stage.rawValue.uppercased())
                                        .font(.system(size: 10, weight: .heavy))
                                        .padding(.horizontal, 8)
                                        .padding(.vertical, 3)
                                        .background(pet.theme.color.opacity(0.24), in: Capsule())
                                        .foregroundStyle(pet.theme.color)
                                }

                                HStack(spacing: 8) {
                                    Text("\(pet.xp) XP")
                                        .font(.caption2.monospacedDigit().bold())
                                        .foregroundStyle(.secondary)
                                    ProgressView(value: xpProgress)
                                        .tint(pet.theme.color)
                                        .frame(maxWidth: 130)
                                    Text("Next:")
                                        .font(.caption2)
                                        .foregroundStyle(.secondary)
                                    Text(pet.nextDecayDate, style: .timer)
                                        .font(.caption2.monospacedDigit())
                                        .foregroundStyle(.secondary)
                                }
                            }
                        }
                        .padding(.vertical, 20)
                        .padding(.horizontal, 16)
                    }
                }

                // Visual Stat Grid
                LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                    StatCard(title: "Food", icon: "fork.knife", value: pet.food, color: pet.theme.color)
                    StatCard(title: "Joy", icon: "gamecontroller.fill", value: pet.joy, color: .yellow)
                    StatCard(title: "Energy", icon: "bolt.fill", value: pet.energy, color: .cyan)
                    StatCard(title: "Clean", icon: "sparkles", value: pet.cleanliness, color: .green)
                    StatCard(title: "Love", icon: "heart.fill", value: pet.love, color: .pink)
                    StatCard(title: "Actions", icon: "star.fill", value: min(5, pet.totalActions % 6), color: .purple)
                }

                // Care Action Dock (3x2 native iOS grid)
                LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                    PetActionButton(title: "Feed", icon: "fork.knife", color: pet.theme.color) {
                        triggerParticles("•", color: pet.theme.color)
                        apply { $0.feed() }
                    }
                    PetActionButton(title: "Play", icon: "gamecontroller.fill", color: .yellow) {
                        triggerParticles("★", color: .yellow)
                        apply { $0.play() }
                    }
                    PetActionButton(title: "Pat", icon: "heart.fill", color: .pink) {
                        triggerParticles("♥", color: .pink)
                        apply { $0.pat() }
                    }
                    PetActionButton(title: "Trick", icon: "star.fill", color: .purple) {
                        triggerParticles("✦", color: .purple)
                        apply { $0.doTrick() }
                    }
                    PetActionButton(title: pet.isSleeping ? "Wake" : "Nap", icon: pet.isSleeping ? "sun.max.fill" : "moon.zzz.fill", color: .cyan) {
                        triggerParticles("Z", color: .cyan)
                        apply { $0.toggleSleep() }
                    }
                    PetActionButton(title: "Clean", icon: "bubbles.and.sparkles", color: .green) {
                        triggerParticles("○", color: .mint)
                        apply { $0.clean() }
                    }
                }

                // Mini-Game Launch Button
                Button {
                    hapticTap += 1
                    showMiniGame = true
                } label: {
                    HStack {
                        Image(systemName: "trophy.fill")
                            .foregroundStyle(.yellow)
                        Text("Play Golden Treat Mini-Game")
                            .font(.subheadline.bold())
                        Spacer()
                        Text("+3 XP")
                            .font(.caption2.bold())
                            .padding(.horizontal, 8)
                            .padding(.vertical, 3)
                            .background(Color.yellow.opacity(0.22), in: Capsule())
                            .foregroundStyle(.yellow)
                    }
                    .padding(14)
                    .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                    .overlay(
                        RoundedRectangle(cornerRadius: 16, style: .continuous)
                            .stroke(Color.yellow.opacity(0.35), lineWidth: 1)
                    )
                }
                .buttonStyle(.plain)

                // Dynamic Island Controls
                HStack(spacing: 10) {
                    Button {
                        hapticTap += 1
                        Task { await startIsland() }
                    } label: {
                        Label(islandActive ? "Refresh Island" : "Wake Pet on Island", systemImage: "platter.filled.top.and.arrow.up.iphone")
                            .font(.subheadline.bold())
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 12)
                    }
                    .buttonStyle(.borderedProminent)
                    .tint(pet.theme.color)

                    if islandActive {
                        Button(role: .destructive) {
                            hapticTap += 1
                            Task { await stopIsland() }
                        } label: {
                            Image(systemName: "xmark.circle.fill")
                                .font(.title3)
                                .padding(.vertical, 8)
                                .padding(.horizontal, 6)
                        }
                        .buttonStyle(.bordered)
                    }
                }

                if !message.isEmpty {
                    Text(message)
                        .font(.caption)
                        .foregroundStyle(.secondary)
                        .multilineTextAlignment(.center)
                }

                // Customization Drawer
                DisclosureGroup("Customize Pet", isExpanded: $showCustomize) {
                    VStack(alignment: .leading, spacing: 14) {
                        TextField("Pet Name", text: $pet.name)
                            .textFieldStyle(.roundedBorder)
                            .onChange(of: pet.name) { _, _ in sync() }

                        VStack(alignment: .leading, spacing: 6) {
                            Text("Species").font(.caption.bold()).foregroundStyle(.secondary)
                            Picker("Species", selection: $pet.species) {
                                ForEach(PetSpecies.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                            }
                            .pickerStyle(.segmented)
                            .onChange(of: pet.species) { _, _ in sync() }
                        }

                        VStack(alignment: .leading, spacing: 6) {
                            Text("Personality").font(.caption.bold()).foregroundStyle(.secondary)
                            Picker("Personality", selection: $pet.personality) {
                                ForEach(PetPersonality.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                            }
                            .pickerStyle(.segmented)
                            .onChange(of: pet.personality) { _, _ in sync() }
                        }

                        VStack(alignment: .leading, spacing: 6) {
                            Text("Accessory").font(.caption.bold()).foregroundStyle(.secondary)
                            Picker("Accessory", selection: $pet.accessory) {
                                ForEach(PetAccessory.allCases, id: \.self) { Text($0.rawValue).tag($0) }
                            }
                            .pickerStyle(.segmented)
                            .onChange(of: pet.accessory) { _, _ in sync() }
                        }

                        VStack(alignment: .leading, spacing: 6) {
                            Text("Color Theme").font(.caption.bold()).foregroundStyle(.secondary)
                            HStack(spacing: 12) {
                                ForEach(PetTheme.allCases, id: \.self) { theme in
                                    Circle()
                                        .fill(theme.color)
                                        .frame(width: 30, height: 30)
                                        .overlay(
                                            Circle().stroke(.white, lineWidth: pet.theme == theme ? 2.5 : 0)
                                        )
                                        .onTapGesture {
                                            hapticTap += 1
                                            pet.theme = theme
                                            sync()
                                        }
                                }
                            }
                        }
                    }
                    .padding(.top, 10)
                }
                .padding()
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))

                // Badges Shelf
                VStack(alignment: .leading, spacing: 8) {
                    Text("BADGES")
                        .font(.caption.bold())
                        .foregroundStyle(.secondary)
                    HStack(spacing: 8) {
                        ForEach(pet.unlockedBadges, id: \.title) { badge in
                            VStack(spacing: 4) {
                                Image(systemName: badge.icon)
                                    .font(.title3)
                                    .foregroundStyle(badge.unlocked ? .yellow : .secondary.opacity(0.35))
                                Text(badge.title)
                                    .font(.system(size: 10, weight: .bold))
                                    .foregroundStyle(badge.unlocked ? .white : .secondary.opacity(0.5))
                            }
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 8)
                            .background(Color(white: 0.14), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                        }
                    }
                }
                .padding()
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))

                // Pet Diary Card
                VStack(alignment: .leading, spacing: 8) {
                    HStack {
                        Label("Pet Diary", systemImage: "book.closed.fill")
                            .font(.caption.bold())
                            .foregroundStyle(pet.theme.color)
                        Spacer()
                        Text("\(pet.totalActions) moments")
                            .font(.caption2)
                            .foregroundStyle(.secondary)
                    }
                    ForEach(pet.diary.prefix(4), id: \.self) { entry in
                        HStack(spacing: 8) {
                            Circle()
                                .fill(pet.theme.color.opacity(0.7))
                                .frame(width: 5, height: 5)
                            Text(entry)
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                }
                .padding()
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
            }
            .padding()
        }
        .background(Color.black.ignoresSafeArea())
        .sensoryFeedback(.impact(weight: .medium), trigger: hapticTap)
        .sensoryFeedback(.success, trigger: evolutionTrigger)
        .onAppear {
            pet = PetStore.load()
            islandActive = !Activity<PetAttributes>.activities.isEmpty
        }
        .sheet(isPresented: $showMiniGame) {
            MiniGameSheet(pet: pet) {
                triggerParticles("★", color: .yellow)
                apply { $0.winMiniGame() }
            }
            .presentationDetents([.medium])
        }
    }

    private var xpProgress: Double {
        if pet.xp < 5 { return Double(pet.xp) / 5.0 }
        if pet.xp < 15 { return Double(pet.xp - 5) / 10.0 }
        return 1.0
    }

    private func triggerParticles(_ symbol: String, color: Color) {
        particlesVisible = false
        particles = (-2...2).map { idx in
            ParticleBurst(symbol: symbol, color: color, xOffset: CGFloat(idx * 22 + Int.random(in: -8...8)))
        }
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.03) {
            particlesVisible = true
        }
    }

    private func apply(_ edit: @escaping (inout PetAttributes.ContentState) -> Void) {
        hapticTap += 1
        let oldStage = pet.stage
        edit(&pet)
        if pet.stage != oldStage {
            evolutionTrigger += 1
            withAnimation {
                evolutionBanner = "★ LEVEL UP! \(pet.stage.rawValue.uppercased())! ★"
            }
            triggerParticles("★", color: .yellow)
            DispatchQueue.main.asyncAfter(deadline: .now() + 3.0) {
                withAnimation { evolutionBanner = nil }
            }
        }
        bounce = true
        DispatchQueue.main.asyncAfter(deadline: .now() + 0.25) { bounce = false }
        Task { await PetStore.change(edit) }
    }

    private func sync() {
        let updated = pet
        PetStore.save(updated)
        Task {
            await PetStore.change {
                $0.name = updated.name
                $0.species = updated.species
                $0.theme = updated.theme
                $0.personality = updated.personality
                $0.accessory = updated.accessory
            }
        }
    }

    private func startIsland() async {
        await stopIsland()
        pet = PetStore.load()
        do {
            _ = try Activity.request(
                attributes: PetAttributes(),
                content: .init(state: pet, staleDate: pet.nextDecayDate)
            )
            islandActive = true
            message = "Active! Swipe home or long-press the Dynamic Island."
        } catch {
            message = "Could not start: \(error.localizedDescription)"
        }
    }

    private func stopIsland() async {
        for activity in Activity<PetAttributes>.activities {
            await activity.end(nil, dismissalPolicy: .immediate)
        }
        islandActive = false
        message = ""
    }
}

struct MiniGameSheet: View {
    let pet: PetAttributes.ContentState
    let onWin: () -> Void

    @Environment(\.dismiss) private var dismiss
    @State private var winningIndex = Int.random(in: 0..<3)
    @State private var pickedIndex: Int? = nil
    @State private var resultText = "Find the Golden Treat to earn +3 XP!"

    var body: some View {
        VStack(spacing: 20) {
            PetSprite(state: pet)
                .frame(width: 72, height: 72)

            Text("Golden Treat")
                .font(.title2.bold())

            Text(resultText)
                .font(.subheadline)
                .foregroundStyle(.secondary)
                .multilineTextAlignment(.center)

            HStack(spacing: 14) {
                ForEach(0..<3, id: \.self) { idx in
                    Button {
                        guard pickedIndex == nil else { return }
                        pickedIndex = idx
                        if idx == winningIndex {
                            resultText = "You found it! +3 XP & +2 Joy 🎉"
                            onWin()
                        } else {
                            resultText = "Oops, empty box! Try again!"
                        }
                    } label: {
                        ZStack {
                            RoundedRectangle(cornerRadius: 18, style: .continuous)
                                .fill(Color(white: 0.14))
                                .frame(width: 82, height: 82)
                                .overlay(
                                    RoundedRectangle(cornerRadius: 18, style: .continuous)
                                        .stroke(pickedIndex == idx ? (idx == winningIndex ? Color.yellow : Color.red) : Color.white.opacity(0.15), lineWidth: 2)
                                )
                            if let picked = pickedIndex {
                                Image(systemName: idx == winningIndex ? "star.fill" : (picked == idx ? "xmark" : "shippingbox.fill"))
                                    .font(.title)
                                    .foregroundStyle(idx == winningIndex ? .yellow : .secondary)
                            } else {
                                Image(systemName: "shippingbox.fill")
                                    .font(.title)
                                    .foregroundStyle(pet.theme.color)
                            }
                        }
                    }
                    .buttonStyle(.plain)
                }
            }

            HStack(spacing: 12) {
                if pickedIndex != nil {
                    Button("Play Again") {
                        pickedIndex = nil
                        winningIndex = Int.random(in: 0..<3)
                        resultText = "Find the Golden Treat to earn +3 XP!"
                    }
                    .buttonStyle(.borderedProminent)
                    .tint(pet.theme.color)
                }
                Button("Done") { dismiss() }
                    .buttonStyle(.bordered)
            }
        }
        .padding()
        .frame(maxWidth: .infinity, maxHeight: .infinity)
        .background(Color.black.ignoresSafeArea())
    }
}

struct StatCard: View {
    let title: String
    let icon: String
    let value: Int
    let color: Color

    var body: some View {
        VStack(alignment: .leading, spacing: 6) {
            HStack {
                Label(title, systemImage: icon)
                    .font(.caption.bold())
                    .foregroundStyle(color)
                Spacer()
                Text("\(value)/5")
                    .font(.caption2.monospacedDigit())
                    .foregroundStyle(.secondary)
            }
            HStack(spacing: 4) {
                ForEach(0..<5, id: \.self) { idx in
                    Capsule()
                        .fill(idx < value ? color : Color.white.opacity(0.12))
                        .frame(height: 6)
                }
            }
        }
        .padding(12)
        .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
    }
}

struct PetActionButton: View {
    let title: String
    let icon: String
    let color: Color
    let action: () -> Void

    var body: some View {
        Button(action: action) {
            VStack(spacing: 5) {
                Image(systemName: icon)
                    .font(.title3)
                Text(title)
                    .font(.caption2.bold())
            }
            .frame(maxWidth: .infinity)
            .padding(.vertical, 12)
            .background(color.opacity(0.18), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            .overlay(
                RoundedRectangle(cornerRadius: 16, style: .continuous)
                    .stroke(color.opacity(0.4), lineWidth: 1)
            )
            .foregroundStyle(color)
        }
        .buttonStyle(.plain)
    }
}

// MARK: - Antigravity Mission Control Tab

struct AgentCardPreset: Identifiable {
    let id = UUID()
    let title: String
    let icon: String
    let color: Color
    let prompt: String
}

struct AntigravityTabView: View {
    @State private var config = CustomIslandStore.loadAgentConfig()
    @State private var prompt = CustomIslandStore.loadAgentConfig().defaultPrompt
    @State private var logs = CustomIslandStore.loadAgentLogs()
    @State private var statusMessage = ""
    @State private var isSending = false
    @State private var showBridgeSettings = false

    private let cards: [AgentCardPreset] = [
        AgentCardPreset(title: "Repo Status", icon: "chart.bar.doc.horizontal", color: .purple, prompt: "Check project status and summarize recent changes"),
        AgentCardPreset(title: "Run Tests", icon: "checkmark.shield.fill", color: .green, prompt: "Run unit tests and report any failures"),
        AgentCardPreset(title: "Bug Hunt", icon: "ant.fill", color: .orange, prompt: "Review recent git diff for bugs and edge cases"),
        AgentCardPreset(title: "Build Check", icon: "hammer.fill", color: .cyan, prompt: "Verify build configuration and dependencies")
    ]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Text("Antigravity")
                    .font(.largeTitle.bold())

                // 2-Column Visual Agent Cards
                Text("QUICK AGENT CARDS")
                    .font(.caption.bold())
                    .foregroundStyle(.secondary)

                LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                    ForEach(cards) { card in
                        Button {
                            prompt = card.prompt
                            Task { await launchAgentOnIsland(title: card.title) }
                        } label: {
                            VStack(alignment: .leading, spacing: 8) {
                                HStack {
                                    Image(systemName: card.icon)
                                        .font(.title3)
                                        .foregroundStyle(card.color)
                                    Spacer()
                                    Image(systemName: "play.circle.fill")
                                        .foregroundStyle(card.color.opacity(0.8))
                                }
                                Text(card.title)
                                    .font(.subheadline.bold())
                                    .foregroundStyle(.white)
                                Text(card.prompt)
                                    .font(.caption2)
                                    .foregroundStyle(.secondary)
                                    .lineLimit(2)
                            }
                            .padding(12)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                            .overlay(
                                RoundedRectangle(cornerRadius: 16, style: .continuous)
                                    .stroke(card.color.opacity(0.35), lineWidth: 1)
                            )
                        }
                        .buttonStyle(.plain)
                        .disabled(isSending)
                    }
                }

                // Custom Prompt Box
                VStack(alignment: .leading, spacing: 8) {
                    Text("CUSTOM PROMPT")
                        .font(.caption.bold())
                        .foregroundStyle(.secondary)

                    TextEditor(text: $prompt)
                        .frame(minHeight: 74)
                        .padding(8)
                        .scrollContentBackground(.hidden)
                        .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 14, style: .continuous))

                    HStack(spacing: 10) {
                        Button {
                            Task { await launchAgentOnIsland(title: "Antigravity Agent") }
                        } label: {
                            Label(isSending ? "Launching..." : "Start on Island", systemImage: "play.fill")
                                .font(.subheadline.bold())
                                .frame(maxWidth: .infinity)
                                .padding(.vertical, 10)
                        }
                        .buttonStyle(.borderedProminent)
                        .tint(.purple)
                        .disabled(isSending)

                        Button(role: .destructive) {
                            Task { await stopCustomIsland() }
                        } label: {
                            Image(systemName: "stop.circle.fill")
                                .font(.title3)
                                .padding(.vertical, 6)
                        }
                        .buttonStyle(.bordered)
                    }

                    if !statusMessage.isEmpty {
                        Text(statusMessage).font(.caption).foregroundStyle(.secondary)
                    }
                }

                // Mini Terminal Log
                VStack(alignment: .leading, spacing: 8) {
                    HStack {
                        Label("MINI TERMINAL LOG", systemImage: "terminal.fill")
                            .font(.caption.bold())
                            .foregroundStyle(.secondary)
                        Spacer()
                    }

                    VStack(alignment: .leading, spacing: 6) {
                        if logs.isEmpty {
                            Text("$ waiting for agent dispatch...")
                                .font(.caption.monospaced())
                                .foregroundStyle(.secondary)
                        } else {
                            ForEach(logs.prefix(5)) { entry in
                                HStack(spacing: 8) {
                                    Circle()
                                        .fill(entry.ok ? Color.green : Color.red)
                                        .frame(width: 6, height: 6)
                                    Text(entry.timestamp, style: .time)
                                        .font(.caption2.monospacedDigit())
                                        .foregroundStyle(.secondary)
                                    Text(entry.title)
                                        .font(.caption2.monospaced().bold())
                                        .lineLimit(1)
                                    Spacer()
                                    Text(entry.status)
                                        .font(.system(size: 10, weight: .bold, design: .monospaced))
                                        .foregroundStyle(entry.ok ? .green : .orange)
                                }
                            }
                        }
                    }
                    .padding(12)
                    .frame(maxWidth: .infinity, alignment: .leading)
                    .background(Color(white: 0.08), in: RoundedRectangle(cornerRadius: 14, style: .continuous))
                    .overlay(
                        RoundedRectangle(cornerRadius: 14, style: .continuous)
                            .stroke(Color.white.opacity(0.1), lineWidth: 1)
                    )
                }

                // Bridge Config Drawer
                DisclosureGroup("Bridge Settings", isExpanded: $showBridgeSettings) {
                    VStack(spacing: 10) {
                        TextField("Bridge URL (LAN / Tailscale)", text: $config.bridgeURL)
                            .textFieldStyle(.roundedBorder)
                            .keyboardType(.URL)
                            .textInputAutocapitalization(.never)
                            .autocorrectionDisabled()
                        SecureField("Bearer Token (optional)", text: $config.authToken)
                            .textFieldStyle(.roundedBorder)
                            .textInputAutocapitalization(.never)
                            .autocorrectionDisabled()
                        Button("Save Settings") {
                            config.defaultPrompt = prompt
                            CustomIslandStore.saveAgentConfig(config)
                            statusMessage = "Saved bridge settings."
                        }
                        .buttonStyle(.borderedProminent)
                        .tint(.purple)
                    }
                    .padding(.top, 8)
                }
                .padding()
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
            }
            .padding()
        }
        .background(Color.black.ignoresSafeArea())
    }

    private func launchAgentOnIsland(title: String) async {
        isSending = true
        defer { isSending = false }

        config.defaultPrompt = prompt
        CustomIslandStore.saveAgentConfig(config)

        for activity in Activity<CustomIslandAttributes>.activities {
            await activity.end(nil, dismissalPolicy: .immediate)
        }

        var state = CustomIslandAttributes.ContentState(
            mode: .antigravity,
            title: title,
            subtitle: prompt,
            icon: "cpu",
            accent: .purple,
            startedAt: .now,
            targetDate: nil,
            showElapsedTimer: true,
            actionLabel: "Re-run",
            webhookURL: config.bridgeURL,
            webhookBody: prompt,
            authToken: config.authToken,
            statusText: "Sending..."
        )
        CustomIslandStore.save(state)

        do {
            _ = try Activity.request(
                attributes: CustomIslandAttributes(),
                content: .init(state: state, staleDate: nil)
            )
        } catch {
            statusMessage = "Island error: \(error.localizedDescription)"
            return
        }

        let (ok, msg) = await CustomIslandStore.triggerWebhook(
            urlString: config.bridgeURL,
            body: prompt,
            token: config.authToken
        )
        state.statusText = ok ? "Running" : "Offline"
        state.subtitle = "\(msg) · \(prompt)"
        CustomIslandStore.save(state)
        await CustomIslandStore.update {
            $0.statusText = state.statusText
            $0.subtitle = state.subtitle
        }

        CustomIslandStore.appendAgentLog(AgentLogEntry(title: title, status: msg, ok: ok))
        logs = CustomIslandStore.loadAgentLogs()
        statusMessage = ok ? "Agent started on Dynamic Island!" : "Island pinned, bridge returned: \(msg)"
    }

    private func stopCustomIsland() async {
        for activity in Activity<CustomIslandAttributes>.activities {
            await activity.end(nil, dismissalPolicy: .immediate)
        }
        statusMessage = "Cleared Dynamic Island."
    }
}

// MARK: - Custom Island Tab & Preset Gallery

struct IslandPreset: Identifiable {
    let id = UUID()
    let title: String
    let subtitle: String
    let icon: String
    let accent: IslandAccent
    let minutes: Int?
    let actionLabel: String
}

struct CustomPinTabView: View {
    @State private var title = "Deep Work"
    @State private var subtitle = "Stay focused"
    @State private var icon = "flame.fill"
    @State private var accent: IslandAccent = .orange
    @State private var useTimer = true
    @State private var timerMinutes = 25
    @State private var webhookURL = ""
    @State private var actionLabel = "Done"
    @State private var message = ""

    private let icons = ["sparkles", "flame.fill", "bolt.fill", "terminal", "cpu", "bell.fill", "checkmark.seal.fill", "heart.fill", "drop.fill", "dumbbell.fill"]

    private let presets: [IslandPreset] = [
        IslandPreset(title: "Pomodoro", subtitle: "Deep focus sprint", icon: "flame.fill", accent: .orange, minutes: 25, actionLabel: "Done"),
        IslandPreset(title: "Gym Rest", subtitle: "Next set soon", icon: "dumbbell.fill", accent: .red, minutes: 2, actionLabel: "Go"),
        IslandPreset(title: "Hydrate", subtitle: "Drink water", icon: "drop.fill", accent: .blue, minutes: 45, actionLabel: "Sipped"),
        IslandPreset(title: "Build Watch", subtitle: "CI pipeline active", icon: "hammer.fill", accent: .green, minutes: nil, actionLabel: "Check")
    ]

    var body: some View {
        ScrollView {
            VStack(alignment: .leading, spacing: 16) {
                Text("Custom Island")
                    .font(.largeTitle.bold())

                Text("ONE-TAP PRESET GALLERY")
                    .font(.caption.bold())
                    .foregroundStyle(.secondary)

                LazyVGrid(columns: [GridItem(.flexible()), GridItem(.flexible())], spacing: 10) {
                    ForEach(presets) { preset in
                        Button {
                            title = preset.title
                            subtitle = preset.subtitle
                            icon = preset.icon
                            accent = preset.accent
                            if let mins = preset.minutes {
                                useTimer = true
                                timerMinutes = mins
                            } else {
                                useTimer = false
                            }
                            actionLabel = preset.actionLabel
                            Task { await pinToIsland() }
                        } label: {
                            VStack(alignment: .leading, spacing: 6) {
                                HStack {
                                    Image(systemName: preset.icon)
                                        .font(.title3)
                                        .foregroundStyle(preset.accent.color)
                                    Spacer()
                                    Text(preset.minutes.map { "\($0)m" } ?? "Pin")
                                        .font(.caption2.bold())
                                        .padding(.horizontal, 6)
                                        .padding(.vertical, 2)
                                        .background(preset.accent.color.opacity(0.2), in: Capsule())
                                        .foregroundStyle(preset.accent.color)
                                }
                                Text(preset.title).font(.subheadline.bold()).foregroundStyle(.white)
                                Text(preset.subtitle).font(.caption2).foregroundStyle(.secondary)
                            }
                            .padding(12)
                            .frame(maxWidth: .infinity, alignment: .leading)
                            .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 16, style: .continuous))
                            .overlay(
                                RoundedRectangle(cornerRadius: 16, style: .continuous)
                                    .stroke(preset.accent.color.opacity(0.35), lineWidth: 1)
                            )
                        }
                        .buttonStyle(.plain)
                    }
                }

                VStack(alignment: .leading, spacing: 12) {
                    Text("CUSTOMIZE")
                        .font(.caption.bold())
                        .foregroundStyle(.secondary)

                    TextField("Title", text: $title).textFieldStyle(.roundedBorder)
                    TextField("Subtitle", text: $subtitle).textFieldStyle(.roundedBorder)

                    HStack {
                        Picker("Icon", selection: $icon) {
                            ForEach(icons, id: \.self) { sym in
                                Image(systemName: sym).tag(sym)
                            }
                        }
                        .pickerStyle(.menu)

                        Spacer()

                        Picker("Accent", selection: $accent) {
                            ForEach(IslandAccent.allCases, id: \.self) {
                                Text($0.rawValue.capitalized).tag($0)
                            }
                        }
                        .pickerStyle(.menu)
                    }

                    Toggle("Countdown Timer", isOn: $useTimer)
                    if useTimer {
                        Stepper("\(timerMinutes) minutes", value: $timerMinutes, in: 1...180, step: 1)
                    }
                    TextField("Button Label", text: $actionLabel).textFieldStyle(.roundedBorder)
                    TextField("Optional Webhook URL (POST)", text: $webhookURL)
                        .textFieldStyle(.roundedBorder)
                        .keyboardType(.URL)
                        .textInputAutocapitalization(.never)
                        .autocorrectionDisabled()

                    HStack(spacing: 10) {
                        Button("Pin to Island") { Task { await pinToIsland() } }
                            .buttonStyle(.borderedProminent)
                            .tint(accent.color)
                            .frame(maxWidth: .infinity)

                        Button("Clear", role: .destructive) { Task { await clearIsland() } }
                            .buttonStyle(.bordered)
                    }

                    if !message.isEmpty {
                        Text(message).font(.caption).foregroundStyle(.secondary)
                    }
                }
                .padding()
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))

                // Badges Shelf
                VStack(alignment: .leading, spacing: 8) {
                    Text("BADGES")
                        .font(.caption.bold())
                        .foregroundStyle(.secondary)
                    HStack(spacing: 8) {
                        ForEach(pet.unlockedBadges, id: \.title) { badge in
                            VStack(spacing: 4) {
                                Image(systemName: badge.icon)
                                    .font(.title3)
                                    .foregroundStyle(badge.unlocked ? .yellow : .secondary.opacity(0.35))
                                Text(badge.title)
                                    .font(.system(size: 10, weight: .bold))
                                    .foregroundStyle(badge.unlocked ? .white : .secondary.opacity(0.5))
                            }
                            .frame(maxWidth: .infinity)
                            .padding(.vertical, 8)
                            .background(Color(white: 0.14), in: RoundedRectangle(cornerRadius: 12, style: .continuous))
                        }
                    }
                }
                .padding()
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))

                // Pet Diary Card
                VStack(alignment: .leading, spacing: 8) {
                    HStack {
                        Label("Pet Diary", systemImage: "book.closed.fill")
                            .font(.caption.bold())
                            .foregroundStyle(pet.theme.color)
                        Spacer()
                        Text("\(pet.totalActions) moments")
                            .font(.caption2)
                            .foregroundStyle(.secondary)
                    }
                    ForEach(pet.diary.prefix(4), id: \.self) { entry in
                        HStack(spacing: 8) {
                            Circle()
                                .fill(pet.theme.color.opacity(0.7))
                                .frame(width: 5, height: 5)
                            Text(entry)
                                .font(.caption)
                                .foregroundStyle(.secondary)
                        }
                    }
                }
                .padding()
                .frame(maxWidth: .infinity, alignment: .leading)
                .background(Color(white: 0.11), in: RoundedRectangle(cornerRadius: 18, style: .continuous))
            }
            .padding()
        }
        .background(Color.black.ignoresSafeArea())
    }

    private func pinToIsland() async {
        await clearIsland()
        let target = useTimer ? Date().addingTimeInterval(TimeInterval(timerMinutes * 60)) : nil
        let state = CustomIslandAttributes.ContentState(
            mode: useTimer ? .timer : .custom,
            title: title,
            subtitle: subtitle,
            icon: icon,
            accent: accent,
            startedAt: .now,
            targetDate: target,
            showElapsedTimer: !useTimer,
            actionLabel: actionLabel.isEmpty ? "Tap" : actionLabel,
            webhookURL: webhookURL,
            webhookBody: title,
            authToken: "",
            statusText: useTimer ? "Timer" : "Pinned"
        )
        CustomIslandStore.save(state)
        do {
            _ = try Activity.request(
                attributes: CustomIslandAttributes(),
                content: .init(state: state, staleDate: target)
            )
            message = "Pinned '\(title)' to Dynamic Island!"
        } catch {
            message = "Could not pin: \(error.localizedDescription)"
        }
    }

    private func clearIsland() async {
        for activity in Activity<CustomIslandAttributes>.activities {
            await activity.end(nil, dismissalPolicy: .immediate)
        }
        message = ""
    }
}
