// swift-tools-version: 6.0
import PackageDescription

let package = Package(
    name: "PaneDeckNative",
    platforms: [
        .macOS(.v14)
    ],
    products: [
        .library(name: "PaneDeckNative", targets: ["PaneDeckNative"])
    ],
    targets: [
        .target(
            name: "PaneDeckNative",
            path: "Sources/PaneDeckNative"
        )
    ]
)
