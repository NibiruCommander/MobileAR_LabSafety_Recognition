import CoreBluetooth
import Darwin
import Foundation

private let targetUuid = CommandLine.arguments.count > 1
    ? CommandLine.arguments[1].uppercased()
    : "01122334-4556-6778-899A-ABBCCDDEEFF0"
private let printIntervalSeconds = CommandLine.arguments.count > 2
    ? max(0.2, Double(CommandLine.arguments[2]) ?? 0.8)
    : 0.8

private struct BeaconReading {
    let uuid: String
    let major: Int
    let minor: Int
    let rssi: Int
    let txPower: Int
    let distanceMeters: Double
    let confidence: Double
    let localName: String
    let seenAt: Date
}

private final class MacIBeaconScanner: NSObject, CBCentralManagerDelegate {
    private var central: CBCentralManager!
    private let bluetoothQueue = DispatchQueue(label: "lab-safety.mac-ibeacon-scanner")
    private var readingsByKey: [String: BeaconReading] = [:]
    private var lastPrint = Date.distantPast

    override init() {
        super.init()
        central = CBCentralManager(delegate: self, queue: bluetoothQueue)
        printStatus("Mac BLE scanner starting.")
    }

    func centralManagerDidUpdateState(_ central: CBCentralManager) {
        switch central.state {
        case .poweredOn:
            central.scanForPeripherals(
                withServices: nil,
                options: [CBCentralManagerScanOptionAllowDuplicatesKey: true])
            printStatus("Mac BLE scanner running.")
        case .poweredOff:
            printStatus("Mac BLE scanner unavailable: Bluetooth is off.")
        case .unauthorized:
            printStatus("Mac BLE scanner blocked: allow Bluetooth permission for Unity or Terminal.")
        case .unsupported:
            printStatus("Mac BLE scanner unavailable: Bluetooth LE unsupported.")
        case .resetting:
            printStatus("Mac BLE scanner resetting.")
        case .unknown:
            printStatus("Mac BLE scanner waiting for Bluetooth state.")
        @unknown default:
            printStatus("Mac BLE scanner unavailable: unknown Bluetooth state.")
        }
    }

    func centralManager(
        _ central: CBCentralManager,
        didDiscover peripheral: CBPeripheral,
        advertisementData: [String: Any],
        rssi RSSI: NSNumber
    ) {
        guard let manufacturerData = advertisementData[CBAdvertisementDataManufacturerDataKey] as? Data,
              let reading = parseIBeacon(
                manufacturerData: manufacturerData,
                rssi: RSSI.intValue,
                localName: advertisementData[CBAdvertisementDataLocalNameKey] as? String ?? peripheral.name ?? "")
        else {
            return
        }

        guard reading.uuid.uppercased() == targetUuid else {
            return
        }

        let key = "\(reading.uuid)-\(reading.major)-\(reading.minor)"
        readingsByKey[key] = reading
        printPayloadIfNeeded()
    }

    private func parseIBeacon(manufacturerData: Data, rssi: Int, localName: String) -> BeaconReading? {
        let bytes = [UInt8](manufacturerData)
        guard bytes.count >= 25 else { return nil }
        guard bytes[0] == 0x4c && bytes[1] == 0x00 else { return nil }
        guard bytes[2] == 0x02 && bytes[3] == 0x15 else { return nil }

        let uuidBytes = Array(bytes[4..<20])
        let uuid = formatUuid(uuidBytes)
        let major = Int(bytes[20]) << 8 | Int(bytes[21])
        let minor = Int(bytes[22]) << 8 | Int(bytes[23])
        let txPower = Int(Int8(bitPattern: bytes[24]))
        let distance = estimateDistanceMeters(rssi: rssi, txPower: txPower)
        let confidence = estimateConfidence(rssi: rssi, distance: distance)

        return BeaconReading(
            uuid: uuid,
            major: major,
            minor: minor,
            rssi: rssi,
            txPower: txPower,
            distanceMeters: distance,
            confidence: confidence,
            localName: localName,
            seenAt: Date())
    }

    private func printPayloadIfNeeded() {
        let now = Date()
        guard now.timeIntervalSince(lastPrint) >= printIntervalSeconds else {
            return
        }

        lastPrint = now
        let usableReadings = readingsByKey.values
            .filter { now.timeIntervalSince($0.seenAt) <= 4.0 }
            .sorted { $0.rssi > $1.rssi }

        guard !usableReadings.isEmpty else {
            printStatus("Mac BLE scanner running: no matching iBeacons in range.")
            return
        }

        let readingJson = usableReadings.map { reading in
            "{\"uuid\":\"\(reading.uuid)\",\"major\":\(reading.major),\"minor\":\(reading.minor),\"rssi\":\(reading.rssi),\"distanceMeters\":\(format(reading.distanceMeters)),\"confidence\":\(format(reading.confidence)),\"localName\":\"\(escapeJson(reading.localName))\"}"
        }.joined(separator: ",")

        print("{\"source\":\"Mac BLE iBeacon\",\"readings\":[\(readingJson)]}")
        fflush(stdout)
    }

    private func printStatus(_ status: String) {
        print("{\"source\":\"Mac BLE iBeacon\",\"status\":\"\(escapeJson(status))\"}")
        fflush(stdout)
    }
}

private func formatUuid(_ bytes: [UInt8]) -> String {
    let hex = bytes.map { String(format: "%02X", $0) }
    return "\(hex[0...3].joined())-\(hex[4...5].joined())-\(hex[6...7].joined())-\(hex[8...9].joined())-\(hex[10...15].joined())"
}

private func estimateDistanceMeters(rssi: Int, txPower: Int) -> Double {
    guard rssi < 0 && txPower < 0 else { return 0.0 }
    let ratio = Double(txPower - rssi) / 20.0
    return max(0.05, min(30.0, pow(10.0, ratio)))
}

private func estimateConfidence(rssi: Int, distance: Double) -> Double {
    if rssi >= 0 { return 0.1 }
    let signal = max(0.0, min(1.0, Double(rssi + 100) / 55.0))
    let proximity = max(0.0, min(1.0, 1.0 / max(1.0, distance)))
    return max(0.1, min(1.0, signal * 0.75 + proximity * 0.25))
}

private func format(_ value: Double) -> String {
    String(format: "%.3f", value)
}

private func escapeJson(_ value: String) -> String {
    value
        .replacingOccurrences(of: "\\", with: "\\\\")
        .replacingOccurrences(of: "\"", with: "\\\"")
        .replacingOccurrences(of: "\n", with: " ")
        .replacingOccurrences(of: "\r", with: " ")
}

private let scanner = MacIBeaconScanner()
RunLoop.main.run()
