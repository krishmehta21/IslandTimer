import ActivityKit
import AppIntents
import Foundation
import SwiftUI

enum IslandMode: String, Codable, CaseIterable, Hashable {
    case custom = "Custom Pin"
    case timer = "Focus Timer"
    case antigravity = "Antigravity"
}

enum IslandAccent: String, Codable, CaseIterable, Hashable {
    case orange, blue, green, purple, pink, red

    var color: Color {
        switch self {
        case .orange: return .orange
        case .blue: return .blue
        case .green: return .green
        case .purple: return .purple
        case .pink: return .pink
        case .red: return .red
        }
    }
}

struct CustomIslandAttributes: ActivityAttributes {
    struct ContentState: Codable, Hashable {
        var mode: IslandMode = .custom
        var title = "My Pin"
        var subtitle = "Ready"
        var icon = "sparkles"
        var accent: IslandAccent = .blue
        var startedAt = Date()
        var targetDate: Date? = nil
        var showElapsedTimer = false
        var actionLabel = "Run"
        var webhookURL = ""
        var webhookBody = ""
        var authToken = ""
        var statusText = "Idle"
    }
}

struct AgentConfig: Codable, Hashable {
    var bridgeURL = "http://192.168.1.10:8787/agent"
    var authToken = ""
    var defaultPrompt = "Check project status and summarize recent changes"
}

struct AgentLogEntry: Codable, Hashable, Identifiable {
    var id = UUID()
    var timestamp = Date()
    var title: String
    var status: String
    var ok: Bool
}

enum CustomIslandStore {
    private static let stateKey = "custom_island_v1"
    private static let agentKey = "antigravity_config_v1"
    private static let logKey = "antigravity_logs_v1"

    static func load() -> CustomIslandAttributes.ContentState {
        if let active = Activity<CustomIslandAttributes>.activities.first?.content.state {
            return active
        }
        guard let data = UserDefaults.standard.data(forKey: stateKey),
              let state = try? JSONDecoder().decode(CustomIslandAttributes.ContentState.self, from: data)
        else { return .init() }
        return state
    }

    static func save(_ state: CustomIslandAttributes.ContentState) {
        UserDefaults.standard.set(try? JSONEncoder().encode(state), forKey: stateKey)
    }

    static func loadAgentConfig() -> AgentConfig {
        guard let data = UserDefaults.standard.data(forKey: agentKey),
              let cfg = try? JSONDecoder().decode(AgentConfig.self, from: data)
        else { return .init() }
        return cfg
    }

    static func saveAgentConfig(_ cfg: AgentConfig) {
        UserDefaults.standard.set(try? JSONEncoder().encode(cfg), forKey: agentKey)
    }

    static func loadAgentLogs() -> [AgentLogEntry] {
        guard let data = UserDefaults.standard.data(forKey: logKey),
              let logs = try? JSONDecoder().decode([AgentLogEntry].self, from: data)
        else { return [] }
        return logs
    }

    static func appendAgentLog(_ entry: AgentLogEntry) {
        var logs = loadAgentLogs()
        logs.insert(entry, at: 0)
        if logs.count > 12 { logs = Array(logs.prefix(12)) }
        UserDefaults.standard.set(try? JSONEncoder().encode(logs), forKey: logKey)
    }

    static func update(_ edit: (inout CustomIslandAttributes.ContentState) -> Void) async {
        let activities = Activity<CustomIslandAttributes>.activities
        if activities.isEmpty {
            var state = load()
            edit(&state)
            save(state)
        } else {
            for activity in activities {
                var state = activity.content.state
                edit(&state)
                save(state)
                await activity.update(.init(state: state, staleDate: nil))
            }
        }
    }

    static func triggerWebhook(urlString: String, body: String, token: String) async -> (Bool, String) {
        guard let url = URL(string: urlString.trimmingCharacters(in: .whitespacesAndNewlines)),
              url.scheme == "http" || url.scheme == "https" else {
            return (false, "Invalid URL")
        }

        var request = URLRequest(url: url, timeoutInterval: 10)
        request.httpMethod = "POST"
        request.setValue("application/json", forHTTPHeaderField: "Content-Type")
        if !token.isEmpty {
            request.setValue("Bearer \(token)", forHTTPHeaderField: "Authorization")
        }

        let payload = body.trimmingCharacters(in: .whitespacesAndNewlines)
        if !payload.isEmpty {
            if payload.hasPrefix("{") {
                request.httpBody = payload.data(using: .utf8)
            } else {
                let json = ["prompt": payload, "source": "IslandTimer"]
                request.httpBody = try? JSONSerialization.data(withJSONObject: json)
            }
        } else {
            let json = ["source": "IslandTimer", "timestamp": ISO8601DateFormatter().string(from: .now)]
            request.httpBody = try? JSONSerialization.data(withJSONObject: json)
        }

        do {
            let (_, response) = try await URLSession.shared.data(for: request)
            if let http = response as? HTTPURLResponse {
                let ok = (200...299).contains(http.statusCode)
                return (ok, ok ? "HTTP \(http.statusCode) OK" : "HTTP \(http.statusCode)")
            }
            return (true, "Sent")
        } catch {
            return (false, error.localizedDescription)
        }
    }
}

struct TriggerCustomActionIntent: LiveActivityIntent {
    static var title: LocalizedStringResource = "Trigger Island Action"

    func perform() async throws -> some IntentResult {
        let current = CustomIslandStore.load()
        if !current.webhookURL.trimmingCharacters(in: .whitespacesAndNewlines).isEmpty {
            await CustomIslandStore.update {
                $0.statusText = "Sending..."
                $0.startedAt = .now
            }
            let (ok, msg) = await CustomIslandStore.triggerWebhook(
                urlString: current.webhookURL,
                body: current.webhookBody,
                token: current.authToken
            )
            await CustomIslandStore.update {
                $0.statusText = ok ? "Running" : "Failed"
                $0.subtitle = msg
            }
        } else {
            await CustomIslandStore.update {
                $0.statusText = "Triggered"
                $0.startedAt = .now
            }
        }
        return .result()
    }
}
