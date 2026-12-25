// Contact sheets and films from numbered pictures, with nothing but what macOS brings along.
// Reads a list of jobs as JSON from the file named first:
//   {"kind":"sheet","out":…,"columns":4,"rows":3,"wide":480,"title":…,"cells":[{"file":…,"text":…,"mark":true}]}
//     more cells than fit give out_1.jpg, out_2.jpg …
//   {"kind":"film","out":…,"rate":60,"sound":…,"folder":…,"first":0,"last":4000}
import AppKit
import AVFoundation
import Foundation

struct Cell: Decodable { let file: String; let text: String; var mark: Bool? }
struct Job: Decodable {
    let kind, out: String
    var columns, rows, wide, rate, first, last: Int?
    var title, sound, folder: String?
    var cells: [Cell]?
}

func fail(_ what: String) -> Never { FileHandle.standardError.write((what + "\n").data(using: .utf8)!); exit(1) }

func picture(_ path: String) -> CGImage? {
    guard let source = CGImageSourceCreateWithURL(URL(fileURLWithPath: path) as CFURL, nil) else { return nil }
    return CGImageSourceCreateImageAtIndex(source, 0, nil)
}

func write(_ image: CGImage, _ path: String, _ quality: Double) {
    let url = URL(fileURLWithPath: path) as CFURL
    guard let to = CGImageDestinationCreateWithURL(url, "public.jpeg" as CFString, 1, nil) else { fail("Cannot write \(path)") }
    CGImageDestinationAddImage(to, image, [kCGImageDestinationLossyCompressionQuality: quality] as CFDictionary)
    if !CGImageDestinationFinalize(to) { fail("Cannot write \(path)") }
}

let space = CGColorSpace(name: CGColorSpace.sRGB)!

func sheet(_ job: Job) {
    let cells = job.cells ?? [], columns = job.columns ?? 4, rows = job.rows ?? 3, wide = job.wide ?? 480
    guard let first = cells.first.flatMap({ picture($0.file) }) else { fail("No pictures for \(job.out)") }
    let high = wide * first.height / first.width, margin = 22, head = job.title == nil ? 0 : 30
    let each = columns * rows, pages = (cells.count + each - 1) / each
    for page in 0..<pages {
        let part = Array(cells[(page * each)..<min(cells.count, (page + 1) * each)])
        let lines = (part.count + columns - 1) / columns
        let width = columns * wide, height = head + lines * (high + margin)
        guard let paper = CGContext(data: nil, width: width, height: height, bitsPerComponent: 8, bytesPerRow: 0, space: space,
                                    bitmapInfo: CGImageAlphaInfo.noneSkipLast.rawValue) else { fail("No memory for a sheet") }
        paper.setFillColor(CGColor(gray: 0.12, alpha: 1))
        paper.fill(CGRect(x: 0, y: 0, width: width, height: height))
        paper.interpolationQuality = .high
        NSGraphicsContext.current = NSGraphicsContext(cgContext: paper, flipped: false)
        func text(_ words: String, _ x: Int, _ y: Int, _ size: CGFloat, _ colour: NSColor) {
            (words as NSString).draw(at: NSPoint(x: x, y: y), withAttributes: [.font: NSFont.monospacedDigitSystemFont(ofSize: size, weight: .medium), .foregroundColor: colour])
        }
        if let title = job.title { text(pages > 1 ? "\(title)   (\(page + 1) of \(pages))" : title, 8, height - head + 6, 16, .white) }
        for (i, cell) in part.enumerated() {
            let x = (i % columns) * wide, top = height - head - (i / columns) * (high + margin)
            if let image = picture(cell.file) { paper.draw(image, in: CGRect(x: x, y: top - high, width: wide, height: high)) }
            text(cell.text, x + 6, top - high - margin + 3, 13, cell.mark == true ? .systemYellow : .lightGray)
        }
        let path = pages == 1 ? job.out : job.out.replacingOccurrences(of: ".jpg", with: "_\(page + 1).jpg")
        write(paper.makeImage()!, path, 0.88)
    }
}

func film(_ job: Job) {
    guard let folder = job.folder, let first = job.first, let last = job.last, let rate = job.rate else { fail("A film needs a folder, a rate, a first and a last picture") }
    func frame(_ i: Int) -> String { folder + "/" + String(format: "%05d.jpg", i) }
    guard let size = picture(frame(first)) else { fail("No first picture for \(job.out)") }
    let out = URL(fileURLWithPath: job.out)
    try? FileManager.default.removeItem(at: out)
    guard let writer = try? AVAssetWriter(outputURL: out, fileType: .mp4) else { fail("Cannot write \(job.out)") }
    let video = AVAssetWriterInput(mediaType: .video, outputSettings: [
        AVVideoCodecKey: AVVideoCodecType.h264, AVVideoWidthKey: size.width, AVVideoHeightKey: size.height,
        AVVideoCompressionPropertiesKey: [AVVideoAverageBitRateKey: 12_000_000, AVVideoExpectedSourceFrameRateKey: rate]])
    let adaptor = AVAssetWriterInputPixelBufferAdaptor(assetWriterInput: video, sourcePixelBufferAttributes: [
        kCVPixelBufferPixelFormatTypeKey as String: kCVPixelFormatType_32BGRA,
        kCVPixelBufferWidthKey as String: size.width, kCVPixelBufferHeightKey as String: size.height])
    writer.add(video)

    // The sound begins with picture 0, so a film that begins later skips as much of it.
    var audio: AVAssetWriterInput?, reader: AVAssetReader?, track: AVAssetReaderTrackOutput?
    if let sound = job.sound {
        let asset = AVURLAsset(url: URL(fileURLWithPath: sound))
        if let from = asset.tracks(withMediaType: .audio).first, let read = try? AVAssetReader(asset: asset) {
            let output = AVAssetReaderTrackOutput(track: from, outputSettings: [AVFormatIDKey: kAudioFormatLinearPCM, AVLinearPCMBitDepthKey: 16, AVLinearPCMIsFloatKey: false, AVLinearPCMIsBigEndianKey: false, AVLinearPCMIsNonInterleaved: false])
            read.timeRange = CMTimeRange(start: CMTime(value: CMTimeValue(first), timescale: CMTimeScale(rate)), duration: CMTime(value: CMTimeValue(last - first + 1), timescale: CMTimeScale(rate)))
            read.add(output)
            let input = AVAssetWriterInput(mediaType: .audio, outputSettings: [AVFormatIDKey: kAudioFormatMPEG4AAC, AVNumberOfChannelsKey: 2, AVSampleRateKey: 48000, AVEncoderBitRateKey: 192_000])
            writer.add(input)
            (audio, reader, track) = (input, read, output)
        }
    }
    let start = CMTime(value: CMTimeValue(first), timescale: CMTimeScale(rate))
    if !writer.startWriting() { fail("Cannot begin \(job.out): \(String(describing: writer.error))") }
    writer.startSession(atSourceTime: start)

    let done = DispatchGroup()
    done.enter()
    var next = first
    video.requestMediaDataWhenReady(on: DispatchQueue(label: "video")) {
        while video.isReadyForMoreMediaData {
            if next > last { video.markAsFinished(); done.leave(); return }
            autoreleasepool {
                var buffer: CVPixelBuffer?
                if let image = picture(frame(next)), let pool = adaptor.pixelBufferPool, CVPixelBufferPoolCreatePixelBuffer(nil, pool, &buffer) == kCVReturnSuccess, let buffer {
                    CVPixelBufferLockBaseAddress(buffer, [])
                    let paper = CGContext(data: CVPixelBufferGetBaseAddress(buffer), width: size.width, height: size.height, bitsPerComponent: 8,
                                          bytesPerRow: CVPixelBufferGetBytesPerRow(buffer), space: space,
                                          bitmapInfo: CGImageAlphaInfo.noneSkipFirst.rawValue | CGBitmapInfo.byteOrder32Little.rawValue)
                    paper?.draw(image, in: CGRect(x: 0, y: 0, width: size.width, height: size.height))
                    CVPixelBufferUnlockBaseAddress(buffer, [])
                    adaptor.append(buffer, withPresentationTime: CMTime(value: CMTimeValue(next), timescale: CMTimeScale(rate)))
                }
            }
            next += 1
        }
    }
    if let audio, let reader, let track {
        done.enter()
        reader.startReading()
        audio.requestMediaDataWhenReady(on: DispatchQueue(label: "audio")) {
            while audio.isReadyForMoreMediaData {
                guard let sample = track.copyNextSampleBuffer() else { audio.markAsFinished(); done.leave(); return }
                audio.append(sample)
            }
        }
    }
    done.wait()
    let finished = DispatchSemaphore(value: 0)
    writer.finishWriting { finished.signal() }
    finished.wait()
    if writer.status != .completed { fail("The film failed: \(String(describing: writer.error))") }
}

guard CommandLine.arguments.count > 1, let data = FileManager.default.contents(atPath: CommandLine.arguments[1]) else { fail("Which jobs?") }
do {
    let jobs = try JSONDecoder().decode([Job].self, from: data)
    for job in jobs where job.kind == "film" { film(job) }
    let sheets = jobs.filter { $0.kind == "sheet" }
    // Text is drawn through a context that belongs to one thread, so each thread sets its own.
    DispatchQueue.concurrentPerform(iterations: sheets.count) { i in autoreleasepool { sheet(sheets[i]) } }
} catch { fail("The jobs cannot be read: \(error)") }
