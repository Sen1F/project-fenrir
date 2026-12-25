import CoreHaptics
import Foundation
import UIKit

/// Single taps use the system generators. The patterns (one long pulse, a double tap, a rumble,
/// a triple tap) need Core Haptics, and fall back to the generators where it is unavailable.
@MainActor
@objc public class HapticsPlugin: NSObject {

    /// Matches HapticCue in FeedbackCues.cs.
    enum Cue: Int32 {
        case light = 1, medium = 2, heavy = 3, doubleTap = 4, rumble = 5, tripleTap = 6
    }

    private static let doubleTapGap: TimeInterval = 0.06
    private static let tripleTapGap: TimeInterval = 0.12
    private static let pulseSeconds: TimeInterval = 0.22
    private static let rumbleSeconds: TimeInterval = 0.6

    private static let lightTap = UIImpactFeedbackGenerator(style: .light)
    private static let mediumTap = UIImpactFeedbackGenerator(style: .medium)
    private static let heavyTap = UIImpactFeedbackGenerator(style: .heavy)
    private static let sharpTap = UIImpactFeedbackGenerator(style: .rigid)
    private static let softTap = UIImpactFeedbackGenerator(style: .soft)

    private static var engine: CHHapticEngine?
    private static var running = false

    static func prepare() {
        lightTap.prepare()
        mediumTap.prepare()
        startEngine()
    }

    static func play(_ cue: Cue) {
        switch cue {
        case .light:
            lightTap.impactOccurred()
        case .medium:
            mediumTap.impactOccurred()
        case .heavy:
            if !playPattern([tap(at: 0, intensity: 1, sharpness: 0.3),
                             hum(at: 0, seconds: pulseSeconds, intensity: 0.9, sharpness: 0.15)]) {
                heavyTap.impactOccurred()
            }
        case .doubleTap:
            if !playPattern([tap(at: 0, intensity: 1, sharpness: 1),
                             tap(at: doubleTapGap, intensity: 1, sharpness: 1)]) {
                repeatTap(sharpTap, times: 2, gap: doubleTapGap)
            }
        case .rumble:
            if !playPattern([hum(at: 0, seconds: rumbleSeconds, intensity: 0.45, sharpness: 0.05)]) {
                softTap.impactOccurred()
            }
        case .tripleTap:
            let taps = (0..<3).map { tap(at: Double($0) * tripleTapGap, intensity: 0.5, sharpness: 0.6) }
            if !playPattern(taps) {
                repeatTap(lightTap, times: 3, gap: tripleTapGap)
            }
        }
    }

    // ── Core Haptics ─────────────────────────────────────────────────────────

    /// The system stops the engine when the app is suspended or its haptic server restarts, so
    /// every pattern first makes sure it is running.
    @discardableResult
    private static func startEngine() -> Bool {
        guard CHHapticEngine.capabilitiesForHardware().supportsHaptics else { return false }
        if running { return true }

        do {
            if engine == nil {
                let created = try CHHapticEngine()
                // Keeps the engine out of the audio session, which belongs to Unity.
                created.playsHapticsOnly = true
                // Both handlers arrive on a background queue.
                created.stoppedHandler = { _ in
                    DispatchQueue.main.async { running = false }
                }
                created.resetHandler = {
                    DispatchQueue.main.async { running = false }
                }
                engine = created
            }
            try engine?.start()
            running = true
        } catch {
            engine = nil
            running = false
        }
        return running
    }

    private static func playPattern(_ events: [CHHapticEvent]) -> Bool {
        guard startEngine(), let engine = engine else { return false }
        do {
            let player = try engine.makePlayer(with: CHHapticPattern(events: events, parameters: []))
            try player.start(atTime: CHHapticTimeImmediate)
            return true
        } catch {
            // Restarted on the next cue; this one falls back to a plain tap.
            running = false
            return false
        }
    }

    private static func tap(at time: TimeInterval, intensity: Float, sharpness: Float) -> CHHapticEvent {
        CHHapticEvent(eventType: .hapticTransient, parameters: feel(intensity, sharpness), relativeTime: time)
    }

    private static func hum(at time: TimeInterval, seconds: TimeInterval, intensity: Float, sharpness: Float) -> CHHapticEvent {
        CHHapticEvent(eventType: .hapticContinuous, parameters: feel(intensity, sharpness), relativeTime: time, duration: seconds)
    }

    private static func feel(_ intensity: Float, _ sharpness: Float) -> [CHHapticEventParameter] {
        [CHHapticEventParameter(parameterID: .hapticIntensity, value: intensity),
         CHHapticEventParameter(parameterID: .hapticSharpness, value: sharpness)]
    }

    // ── Fallback ─────────────────────────────────────────────────────────────

    private static func repeatTap(_ generator: UIImpactFeedbackGenerator, times: Int, gap: TimeInterval) {
        for i in 0..<times {
            DispatchQueue.main.asyncAfter(deadline: .now() + Double(i) * gap) { generator.impactOccurred() }
        }
    }
}

// ── C-callable shims for Unity DllImport ─────────────────────────────────────

/// Unity calls in on the main thread, where the work runs at once. Anything else is sent there.
private func onMain(_ work: @escaping @MainActor @Sendable () -> Void) {
    if Thread.isMainThread {
        MainActor.assumeIsolated(work)
    } else {
        DispatchQueue.main.async(execute: work)
    }
}

@_cdecl("Haptics_Prepare")
func Haptics_Prepare() {
    onMain { HapticsPlugin.prepare() }
}

@_cdecl("Haptics_Play")
func Haptics_Play(cue: Int32) {
    guard let known = HapticsPlugin.Cue(rawValue: cue) else { return }
    onMain { HapticsPlugin.play(known) }
}
