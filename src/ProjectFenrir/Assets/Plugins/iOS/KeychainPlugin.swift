import Foundation
import Security

@objc public class KeychainPlugin: NSObject {

    private static let service = "com.fenrir.projectfenrir"

    @objc public static func getSeed(key: String) -> String? {
        let query: [String: Any] = [
            kSecClass as String:            kSecClassGenericPassword,
            kSecAttrService as String:      service,
            kSecAttrAccount as String:      key,
            kSecReturnData as String:       true,
            kSecMatchLimit as String:       kSecMatchLimitOne
        ]

        var result: AnyObject?
        let status = SecItemCopyMatching(query as CFDictionary, &result)

        guard status == errSecSuccess,
              let data = result as? Data,
              let value = String(data: data, encoding: .utf8)
        else { return nil }

        return value
    }

    /// Add-only: returns false, and leaves the entry alone, when one already exists. Seeds and
    /// reroll flags are permanent, and getSeed returns nil on any read error, so replacing an
    /// entry after a failed read would destroy a slot's seed.
    @objc public static func setSeed(key: String, value: String) -> Bool {
        guard let data = value.data(using: .utf8) else { return false }

        let addQuery: [String: Any] = [
            kSecClass as String:                kSecClassGenericPassword,
            kSecAttrService as String:          service,
            kSecAttrAccount as String:          key,
            kSecValueData as String:            data,
            kSecAttrAccessible as String:       kSecAttrAccessibleAfterFirstUnlockThisDeviceOnly
        ]

        return SecItemAdd(addQuery as CFDictionary, nil) == errSecSuccess
    }
}

// ── C-callable shims for Unity DllImport ─────────────────────────────────────

@_cdecl("Keychain_GetSeed")
func Keychain_GetSeed(key: UnsafePointer<CChar>) -> UnsafePointer<CChar>? {
    let keyString = String(cString: key)
    guard let value = KeychainPlugin.getSeed(key: keyString) else { return nil }
    // The C# marshaller copies the string and then releases this pointer with free(),
    // so it must come from malloc.
    return value.withCString { UnsafePointer(strdup($0)) }
}

@_cdecl("Keychain_SetSeed")
func Keychain_SetSeed(key: UnsafePointer<CChar>, value: UnsafePointer<CChar>) -> Bool {
    let keyString   = String(cString: key)
    let valueString = String(cString: value)
    return KeychainPlugin.setSeed(key: keyString, value: valueString)
}
