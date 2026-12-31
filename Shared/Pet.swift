import ActivityKit
import AppIntents
import Foundation
import SwiftUI
import WidgetKit

enum PetSpecies: String, Codable, CaseIterable, Hashable {
    case cat = "Cat"
    case slime = "Slime"
    case dino = "Dino"
}

enum PetTheme: String, Codable, CaseIterable, Hashable {
    case orange = "Sunset"
    case cyan = "Ocean"
    case green = "Forest"
    case purple = "Nebula"
    case pink = "Berry"

    var color: Color {
        switch self {
        case .orange: return .orange
        case .cyan: return .cyan
        case .green: return .green
        case .purple: return .purple
        case .pink: return .pink
        }
    }
}

enum PetStage: String, Codable, Hashable {
    case egg = "Egg"
    case baby = "Baby"
    case adult = "Adult"
}

enum PetPersonality: String, Codable, CaseIterable, Hashable {
    case chaotic = "Chaotic"
    case foodie = "Foodie"
    case sleepyhead = "Sleepyhead"
    case dramatic = "Dramatic"
}

enum PetAccessory: String, Codable, CaseIterable, Hashable {
    case none = "None"
    case shades = "Shades"
    case crown = "Crown"
    case headphones = "Beats"
    case bow = "Bow"
}

struct PetAttributes: ActivityAttributes {
    struct ContentState: Codable, Hashable {
        var name = "Pixel"
        var species: PetSpecies = .cat
        var theme: PetTheme = .orange
        var personality: PetPersonality = .chaotic
        var accessory: PetAccessory = .none
        var wins = 0
        var food = 3          // 0...5
        var joy = 3           // 0...5
        var energy = 4        // 0...5
        var cleanliness = 4   // 0...5
        var love = 3          // 0...5
        var xp = 0
        var totalActions = 0
        var animTick = 0
        var bornAt = Date()
        var isSleeping = false
        var action = ""       // "", "eat", "play", "sleep", "wake", "clean", "pat", "trick", "full", "hungry", "tired"
        var lastQuip = "Ready for chaos"
        var diary: [String] = ["Hatched into the Dynamic Island!"]
        var lastUpdated = Date()
        var nextDecayDate = Date().addingTimeInterval(3600)

        var stage: PetStage {
            if xp < 5 { return .egg }
            if xp < 15 { return .baby }
            return .adult
        }

        var mood: String {
            if isSleeping { return "Zzz... dreaming of snacks" }
            if food == 0 && cleanliness == 0 { return "Send help (and soap)" }
            switch action {
            case "eat", "play", "clean", "pat", "trick": return lastQuip
            case "wake": return "I'm awake! Mostly."
            case "full": return "Food coma 😵"
            case "hungry": return "Feed me, human!"
            case "tired": return "Battery at 1%"
            default:
                if food == 0 { return "Starving!! 🍖" }
                if joy == 0 { return "Bored out of pixels" }
                if energy == 0 { return "Need a nap..." }
                if cleanliness == 0 { return "Kinda stinky ngl" }
                return lastQuip
            }
        }

        var shortMood: String {
            if isSleeping { return "Zzz" }
            if food == 0 && cleanliness == 0 { return "SOS!" }
            switch action {
            case "eat": return "Nom!"
            case "play": return "Zoom!"
            case "clean": return "Fresh!"
            case "pat": return "♥"
            case "trick": return "Whoa!"
            case "wake": return "Hi!"
            case "full": return "Full!"
            case "hungry": return "Hungry!"
            case "tired": return "Tired!"
            default:
                if food == 0 { return "Feed!" }
                if joy == 0 { return "Bored" }
                if energy == 0 { return "Sleepy" }
                if cleanliness == 0 { return "Stinky" }
                return personality.rawValue
            }
        }

        private mutating func log(_ entry: String) {
            animTick += 1
            diary.insert(entry, at: 0)
            if diary.count > 8 { diary = Array(diary.prefix(8)) }
        }

        mutating func applyDecay(now: Date = .now) {
            let interval: TimeInterval = 3600
            let elapsed = now.timeIntervalSince(lastUpdated)
            guard elapsed >= interval else {
                if nextDecayDate <= now {
                    nextDecayDate = now.addingTimeInterval(interval)
                }
                return
            }
            let ticks = Int(elapsed / interval)
            if isSleeping {
                energy = min(5, energy + ticks)
                food = max(0, food - (ticks / 2))
            } else {
                food = max(0, food - ticks)
                joy = max(0, joy - ticks)
                cleanliness = max(0, cleanliness - ticks)
            }
            lastUpdated = now
            nextDecayDate = now.addingTimeInterval(interval)
        }

        mutating func feed(now: Date = .now) {
            applyDecay(now: now)
            if isSleeping { action = "sleep"; return }
            if food >= 5 { action = "full"; return }
            food += 1
            xp += (personality == .foodie ? 2 : 1)
            totalActions += 1
            action = "eat"
            lastQuip = ["Nom nom!", "Chef's kiss", "More snacks pls"].randomElement() ?? "Yum!"
            log("Ate a pixel snack")
        }

        mutating func play(now: Date = .now) {
            applyDecay(now: now)
            if isSleeping { action = "sleep"; return }
            if food <= 0 { action = "hungry"; return }
            if energy <= 0 { action = "tired"; return }
            food -= 1
            energy -= 1
            joy = min(joy + (personality == .chaotic ? 2 : 1), 5)
            xp += 2
            totalActions += 1
            action = "play"
            lastQuip = ["Zoomies!", "Wheee!", "10/10 chaos"].randomElement() ?? "Wheee!"
            log("Had the zoomies")
        }

        mutating func toggleSleep(now: Date = .now) {
            applyDecay(now: now)
            isSleeping.toggle()
            if !isSleeping {
                energy = min(5, energy + (personality == .sleepyhead ? 2 : 1))
                lastQuip = "I'm awake! Mostly."
                log("Woke up from nap")
            } else {
                lastQuip = "Zzz... dreaming of snacks"
                log("Curled up for a nap")
            }
            totalActions += 1
            action = isSleeping ? "sleep" : "wake"
        }

        mutating func clean(now: Date = .now) {
            applyDecay(now: now)
            if isSleeping { action = "sleep"; return }
            cleanliness = 5
            joy = min(5, joy + 1)
            xp += 1
            totalActions += 1
            action = "clean"
            lastQuip = "Squeaky clean!"
            log("Took a bubble bath")
        }

        mutating func pat(now: Date = .now) {
            applyDecay(now: now)
            if isSleeping {
                lastQuip = "Purrs in sleep..."
                action = "sleep"
                return
            }
            love = min(5, love + 1)
            joy = min(5, joy + 1)
            xp += 1
            totalActions += 1
            action = "pat"
            switch personality {
            case .chaotic: lastQuip = "Hehe! *bites gently*"
            case .foodie: lastQuip = "Hands smell like snacks?"
            case .sleepyhead: lastQuip = "Mmm... cozy pats"
            case .dramatic: lastQuip = "I am adored. Finally."
            }
            log("Got headpats ♥")
        }

        mutating func winMiniGame(now: Date = .now) {
            applyDecay(now: now)
            wins += 1
            joy = min(5, joy + 2)
            love = min(5, love + 1)
            xp += 3
            totalActions += 1
            action = "trick"
            lastQuip = "Winner!! Gimme trophy 🏆"
            log("Won Golden Treat game (#\(wins))")
        }

        var unlockedBadges: [(title: String, icon: String, unlocked: Bool)] {
            [
                ("Hatched", "sparkles", xp >= 5),
                ("Adult", "crown.fill", xp >= 15),
                ("Bestie", "heart.fill", love >= 5),
                ("Gamer", "trophy.fill", wins >= 1),
                ("Active", "flame.fill", totalActions >= 10)
            ]
        }

        mutating func doTrick(now: Date = .now) {
            applyDecay(now: now)
            if isSleeping { action = "sleep"; return }
            if energy <= 0 { action = "tired"; return }
            energy -= 1
            joy = min(5, joy + 1)
            xp += 3
            totalActions += 1
            action = "trick"
            lastQuip = [
                "Did a backflip!",
                "Solved 2 + 2 = 5",
                "Balanced a pixel!",
                "Moonwalked on the Island"
            ].randomElement() ?? "Ta-da!"
            log("Performed: \(lastQuip)")
        }
    }
}

enum PetStore {
    private static let key = "pet_v2"

    static func load() -> PetAttributes.ContentState {
        var state: PetAttributes.ContentState
        if let active = Activity<PetAttributes>.activities.first?.content.state {
            state = active
        } else if let data = UserDefaults.standard.data(forKey: key),
                  let decoded = try? JSONDecoder().decode(PetAttributes.ContentState.self, from: data) {
            state = decoded
        } else {
            state = .init()
        }
        state.applyDecay()
        return state
    }

    static func save(_ state: PetAttributes.ContentState) {
        UserDefaults.standard.set(try? JSONEncoder().encode(state), forKey: key)
    }

    static func change(_ edit: (inout PetAttributes.ContentState) -> Void) async {
        let activities = Activity<PetAttributes>.activities
        if activities.isEmpty {
            var state = load()
            edit(&state)
            save(state)
        } else {
            for activity in activities {
                var state = activity.content.state
                edit(&state)
                save(state)
                await activity.update(.init(state: state, staleDate: state.nextDecayDate))
            }
        }
        WidgetCenter.shared.reloadAllTimelines()
    }
}

struct FeedIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Feed pet"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.feed() }
        return .result()
    }
}

struct PlayIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Play with pet"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.play() }
        return .result()
    }
}

struct SleepIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Toggle pet sleep"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.toggleSleep() }
        return .result()
    }
}

struct CleanIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Clean pet"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.clean() }
        return .result()
    }
}

struct PatIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Pat pet"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.pat() }
        return .result()
    }
}

struct TrickIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Do pet trick"

    func perform() async throws -> some IntentResult {
        await PetStore.change { $0.doTrick() }
        return .result()
    }
}

// 8x8 sprite: X = body, o = eye/mouth/detail, . = empty
struct PetSprite: View {
    let state: PetAttributes.ContentState
    var isBlinking: Bool = false

    private var rows: [String] {
        if state.stage == .egg {
            return [
                "..XXXX..",
                ".XXXXXX.",
                "XXoXXoXX",
                "XXXXXXXX",
                "XoXXXXoX",
                "XXXXXXXX",
                ".XXXXXX.",
                "..XXXX.."
            ]
        }

        let isHappy = state.action == "play" || state.action == "eat" || state.action == "clean" || state.action == "pat" || state.action == "trick"
        let isSad = state.food == 0 || state.joy == 0 || state.action == "hungry" || state.action == "tired"
        let altPose = state.animTick % 2 == 1

        let eyes: String
        let top: String
        let mouth: String

        if state.isSleeping {
            top = "XXXXXXXX"
            eyes = "XooXXooX"
            mouth = altPose ? "XXXooXXX" : "XXooooXX"
        } else if isBlinking {
            top = "XXXXXXXX"
            eyes = "XooXXooX"
            mouth = isHappy ? "XXooooXX" : "XXXooXXX"
        } else if isHappy {
            top = altPose ? "XXoXXoXX" : "XoXXXXoX"
            eyes = altPose ? "XoXXXXoX" : "XXXXXXXX"
            mouth = "XXooooXX"
        } else if isSad {
            top = "XXoXXoXX"
            eyes = "XXoXXoXX"
            mouth = "XooXXooX"
        } else {
            top = "XXoXXoXX"
            eyes = "XXoXXoXX"
            mouth = "XXXooXXX"
        }

        switch state.species {
        case .cat:
            if state.stage == .baby {
                return [".X....X.", ".XXXXXX.", "XXXXXXXX", top, eyes, mouth, ".XXXXXX.", "..X..X.."]
            }
            return [".X....X.", ".XX..XX.", "XXXXXXXX", top, eyes, mouth, "XXXXXXXX", ".XX..XX."]
        case .slime:
            if state.stage == .baby {
                return ["........", "..XXXX..", ".XXXXXX.", top, eyes, mouth, "XXXXXXXX", ".XXXXXX."]
            }
            return ["..XXXX..", ".XXXXXX.", "XXXXXXXX", top, eyes, mouth, "XXXXXXXX", "XXXXXXXX"]
        case .dino:
            if state.stage == .baby {
                return ["..XXXX..", ".XXXXXX.", "XXoXXXXX", top, eyes, mouth, ".XXXXXX.", ".XX..XX."]
            }
            return [".XXXXX..", "XXXXXXX.", "XXoXXXX.", top, eyes, mouth, "XXXXXXX.", ".XX..XX."]
        }
    }

    var body: some View {
        Canvas { context, size in
            let cell = min(size.width, size.height) / 8
            for (y, row) in rows.enumerated() {
                for (x, pixel) in row.enumerated() where pixel != "." {
                    let rect = CGRect(x: CGFloat(x) * cell, y: CGFloat(y) * cell,
                                      width: cell, height: cell)
                    let color: Color = pixel == "o" ? .black : state.theme.color
                    context.fill(Path(rect), with: .color(color))
                }
            }

            // Pixel accessory overlay
            func drawPixels(_ coords: [(Int, Int)], color: Color) {
                for (px, py) in coords {
                    let rect = CGRect(x: CGFloat(px) * cell, y: CGFloat(py) * cell, width: cell, height: cell)
                    context.fill(Path(rect), with: .color(color))
                }
            }

            switch state.accessory {
            case .none:
                break
            case .crown:
                drawPixels([(2,0), (4,0), (6,0), (2,1), (3,1), (4,1), (5,1), (6,1)], color: .yellow)
            case .shades:
                drawPixels([(1,3), (2,3), (3,3), (4,3), (5,3), (6,3), (2,4), (5,4)], color: .black)
                drawPixels([(2,3), (5,3)], color: .white.opacity(0.6))
            case .headphones:
                drawPixels([(2,1), (3,1), (4,1), (5,1), (0,3), (0,4), (7,3), (7,4)], color: .cyan)
            case .bow:
                drawPixels([(4,0), (6,0), (5,1), (4,1), (6,1)], color: .pink)
            }
        }
        .aspectRatio(1, contentMode: .fit)
    }
}

struct PetActionProp: View {
    let action: String
    let isSleeping: Bool

    private var pixels: (rows: [String], primary: Color, secondary: Color)? {
        if isSleeping || action == "sleep" {
            return ([
                "XXXX..",
                "..XX..",
                ".XX...",
                "XXXX..",
                "......",
                "......"
            ], .cyan, .white)
        }
        switch action {
        case "eat":
            return ([
                "..XX..",
                ".XXXX.",
                "XXXXXX",
                "XXXXXX",
                ".XXXX.",
                "..oo.."
            ], .red, .brown)
        case "play":
            return ([
                ".XXXX.",
                "XXooXX",
                "XooooX",
                "XXooXX",
                ".XXXX.",
                "......"
            ], .yellow, .orange)
        case "clean":
            return ([
                ".XX...",
                "XXXX..",
                ".XX.X.",
                "...XXX",
                ".X..X.",
                "......"
            ], .mint, .white)
        case "pat":
            return ([
                ".X..X.",
                "XXXXXX",
                "XXXXXX",
                ".XXXX.",
                "..XX..",
                "......"
            ], .pink, .white)
        case "trick":
            return ([
                "..XX..",
                "..XX..",
                "XXXXXX",
                ".XXXX.",
                ".X..X.",
                "......"
            ], .yellow, .white)
        default:
            return nil
        }
    }

    var body: some View {
        if let data = pixels {
            Canvas { context, size in
                let cell = min(size.width, size.height) / 6
                for (y, row) in data.rows.enumerated() {
                    for (x, ch) in row.enumerated() where ch != "." {
                        let rect = CGRect(x: CGFloat(x) * cell, y: CGFloat(y) * cell, width: cell, height: cell)
                        context.fill(Path(rect), with: .color(ch == "o" ? data.secondary : data.primary))
                    }
                }
            }
            .aspectRatio(1, contentMode: .fit)
        }
    }
}
