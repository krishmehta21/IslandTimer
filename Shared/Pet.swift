import ActivityKit
import AppIntents
import Foundation

struct PetAttributes: ActivityAttributes {
    struct ContentState: Codable, Hashable {
        var food = 3      // 0...5
        var joy = 3       // 0...5
        var action = ""   // "", "eat", "play", "full", "hungry"

        var mood: String {
            switch action {
            case "eat": return "Yum!"
            case "play": return "Wheee!"
            case "full": return "Too full"
            case "hungry": return "Feed me first"
            default: return "Hi!"
            }
        }

        mutating func feed() {
            if food >= 5 { action = "full"; return }
            food += 1
            action = "eat"
        }

        mutating func play() {
            if food <= 0 { action = "hungry"; return }
            food -= 1
            joy = min(joy + 1, 5)
            action = "play"
        }
    }
}

enum PetStore {
    static func load() -> PetAttributes.ContentState {
        guard let data = UserDefaults.standard.data(forKey: "pet"),
              let state = try? JSONDecoder().decode(PetAttributes.ContentState.self, from: data)
        else { return .init() }
        return state
    }

    static func save(_ state: PetAttributes.ContentState) {
        UserDefaults.standard.set(try? JSONEncoder().encode(state), forKey: "pet")
    }

    static func change(_ edit: (inout PetAttributes.ContentState) -> Void) async {
        for activity in Activity<PetAttributes>.activities {
            var state = activity.content.state
            edit(&state)
            save(state)
            await activity.update(.init(state: state, staleDate: nil))
        }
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
