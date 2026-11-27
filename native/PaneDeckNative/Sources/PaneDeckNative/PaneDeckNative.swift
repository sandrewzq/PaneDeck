import AppKit
import Foundation

/// PaneDeck 原生层 ABI 版本。任何破坏性签名变更都必须递增。
private let abiVersion: Int32 = 1

/// 返回 ABI 版本，供 C# 启动时校验。
@_cdecl("pd_abi_version")
public func pdABIVersion() -> Int32 {
    abiVersion
}

/// 返回文件图标的 PNG（base64 编码，便于跨 C 边界）。调用方负责用 pd_free_string 释放。
@_cdecl("pd_icon_for_path")
public func pdIconForPath(_ path: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    guard let path else { return nil }
    let filePath = String(cString: path)

    let base64: String?
    if Thread.isMainThread {
        base64 = MainActor.assumeIsolated { renderIconBase64(filePath) }
    } else {
        base64 = DispatchQueue.main.sync {
            MainActor.assumeIsolated { renderIconBase64(filePath) }
        }
    }

    guard let base64 else { return nil }
    return strdup(base64)
}

/// 释放本库返回的字符串。传入空指针是安全的。
@_cdecl("pd_free_string")
public func pdFreeString(_ value: UnsafeMutablePointer<CChar>?) {
    free(value)
}

/// 返回卷可用空间（字节）；失败返回 -1。
@_cdecl("pd_free_bytes")
public func pdFreeBytes(_ path: UnsafePointer<CChar>?) -> Int64 {
    guard let path else { return -1 }
    let url = URL(fileURLWithPath: String(cString: path))
    do {
        let values = try url.resourceValues(forKeys: [.volumeAvailableCapacityForImportantUsageKey])
        return values.volumeAvailableCapacityForImportantUsage ?? -1
    } catch {
        return -1
    }
}

/// 把文件移入废纸篓并返回废纸篓中的路径，失败返回 NULL。调用方用 pd_free_string 释放。
@_cdecl("pd_trash_item_path")
public func pdTrashItemPath(_ path: UnsafePointer<CChar>?) -> UnsafeMutablePointer<CChar>? {
    guard let path else { return nil }
    let url = URL(fileURLWithPath: String(cString: path))
    var resulting: NSURL?
    do {
        try FileManager.default.trashItem(at: url, resultingItemURL: &resulting)
        guard let result = resulting as URL? else { return nil }
        return strdup(result.path)
    } catch {
        return nil
    }
}

/// 把文件移入废纸篓。0 成功，1 参数错误，2 系统调用失败。
@_cdecl("pd_trash_item")
public func pdTrashItem(_ path: UnsafePointer<CChar>?) -> Int32 {
    guard let path else { return 1 }
    let url = URL(fileURLWithPath: String(cString: path))
    do {
        try FileManager.default.trashItem(at: url, resultingItemURL: nil)
        return 0
    } catch {
        return 2
    }
}

@MainActor
private func renderIconBase64(_ path: String) -> String? {
    let image = NSWorkspace.shared.icon(forFile: path)
    image.size = NSSize(width: 32, height: 32)
    guard
        let tiff = image.tiffRepresentation,
        let bitmap = NSBitmapImageRep(data: tiff),
        let png = bitmap.representation(using: .png, properties: [:])
    else {
        return nil
    }
    return png.base64EncodedString()
}
