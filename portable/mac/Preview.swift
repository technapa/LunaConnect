import AVFoundation
import AppKit
import ImageIO

@main
struct Preview {
    static func main() async throws {
        guard CommandLine.arguments.count == 3 else { exit(1) }
        let source = CommandLine.arguments[2]
        let url: URL
        if source.hasPrefix("/") {
            url = URL(fileURLWithPath: source)
        } else {
            guard let local = URL(string: source), local.scheme == "http",
                  local.host == "127.0.0.1", local.port != nil else { exit(1) }
            url = local
        }
        let image: CGImage
        var duration = 0.0
        if CommandLine.arguments[1] == "video" {
            let asset = AVURLAsset(url: url, options: [
                AVURLAssetReferenceRestrictionsKey: AVAssetReferenceRestrictions.forbidAll.rawValue,
                AVURLAssetAllowsCellularAccessKey: false
            ])
            duration = try await asset.load(.duration).seconds
            guard duration.isFinite, duration > 0 else { exit(1) }
            let decoder = AVAssetImageGenerator(asset: asset)
            decoder.appliesPreferredTrackTransform = true
            decoder.maximumSize = CGSize(width: 640, height: 400)
            decoder.requestedTimeToleranceBefore = .zero
            decoder.requestedTimeToleranceAfter = .zero
            let time = CMTime(seconds: duration / 10, preferredTimescale: 60000)
            image = try await decoder.image(at: time).image
        } else {
            let options = [kCGImageSourceCreateThumbnailFromImageAlways: true,
                           kCGImageSourceCreateThumbnailWithTransform: true,
                           kCGImageSourceThumbnailMaxPixelSize: 640] as CFDictionary
            let data: Data
            if url.isFileURL {
                data = try Data(contentsOf: url, options: .mappedIfSafe)
            } else {
                let (stream, response) = try await URLSession.shared.bytes(from: url)
                guard (1...64000000).contains(response.expectedContentLength) else { exit(1) }
                var bytes = Data()
                for try await byte in stream { bytes.append(byte) }
                data = bytes
            }
            guard let source = CGImageSourceCreateWithData(data as CFData, nil),
                  let thumb = CGImageSourceCreateThumbnailAtIndex(source, 0, options)
                else { exit(1) }
            image = thumb
        }
        guard let jpg = NSBitmapImageRep(cgImage: image).representation(using: .jpeg,
              properties: [.compressionFactor: 0.84]) else { exit(1) }
        let result: [String: Any] = ["Image": "data:image/jpeg;base64," + jpg.base64EncodedString(),
                                     "Duration": duration, "Position": duration / 10]
        FileHandle.standardOutput.write(try JSONSerialization.data(withJSONObject: result))
    }
}
