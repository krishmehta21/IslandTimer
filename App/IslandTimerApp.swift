import ActivityKit
import SwiftUI

@main
struct IslandTimerApp: App {
    var body: some Scene {
        WindowGroup { ContentView() }
    }
}

struct ContentView: View {
    @State private var message = ""

    var body: some View {
        VStack(spacing: 20) {
            Text("Pixel Pet").font(.largeTitle.bold())
            Button("Wake pet") { Task { await start() } }
                .buttonStyle(.borderedProminent)
            Button("Put to sleep", role: .destructive) { Task { await stop() } }
            Text(message).font(.footnote)
        }
        .padding()
    }

    func start() async {
        await stop()
        do {
            _ = try Activity.request(
                attributes: PetAttributes(),
                content: .init(state: PetStore.load(), staleDate: nil)
            )
            message = "Swipe home, then long-press the island."
        } catch {
            message = "Could not start: \(error.localizedDescription)"
        }
    }

    func stop() async {
        for activity in Activity<PetAttributes>.activities {
            await activity.end(nil, dismissalPolicy: .immediate)
        }
        message = ""
    }
}
