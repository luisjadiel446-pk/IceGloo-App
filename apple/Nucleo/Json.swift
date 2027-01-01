import Foundation

/// Un valor JSON cualquiera.
enum Json: Equatable, Sendable {
    case nulo, bool(Bool), numero(Double), texto(String), lista([Json]), objeto([String: Json])

    init(_ t: String?) { self = t.map(Json.texto) ?? .nulo }
    subscript(_ clave: String) -> Json? { if case .objeto(let o) = self { return o[clave] }; return nil }
    var texto: String? { if case .texto(let t) = self { return t }; return nil }
    var numero: Double? { if case .numero(let n) = self { return n }; return nil }
    var bool: Bool? { if case .bool(let b) = self { return b }; return nil }
    var lista: [Json]? { if case .lista(let l) = self { return l }; return nil }
    var objeto: [String: Json]? { if case .objeto(let o) = self { return o }; return nil }

    static func leer(_ texto: String) -> Json? { try? JSONDecoder().decode(Json.self, from: Data(texto.utf8)) }
    /// Sin saltos ni espacios, y siempre con las claves en el mismo orden.
    var escrito: String { let e = JSONEncoder(); e.outputFormatting = [.sortedKeys, .withoutEscapingSlashes]; return String(decoding: (try? e.encode(self)) ?? Data("null".utf8), as: UTF8.self) }
}
extension Json: Codable {
    init(from d: Decoder) throws {
        let c = try d.singleValueContainer()
        if c.decodeNil() { self = .nulo } else if let b = try? c.decode(Bool.self) { self = .bool(b) } else if let n = try? c.decode(Double.self) { self = .numero(n) } else if let t = try? c.decode(String.self) { self = .texto(t) } else if let l = try? c.decode([Json].self) { self = .lista(l) } else { self = .objeto(try c.decode([String: Json].self)) }
    }
    func encode(to e: Encoder) throws {
        var c = e.singleValueContainer()
        switch self {
        case .nulo: try c.encodeNil()
        case .bool(let b): try c.encode(b)
        case .numero(let n): if let i = Int64(exactly: n) { try c.encode(i) } else { try c.encode(n) }
        case .texto(let t): try c.encode(t)
        case .lista(let l): try c.encode(l)
        case .objeto(let o): try c.encode(o)
        }
    }
}
extension Json: ExpressibleByStringLiteral, ExpressibleByStringInterpolation, ExpressibleByBooleanLiteral, ExpressibleByIntegerLiteral, ExpressibleByArrayLiteral, ExpressibleByDictionaryLiteral {
    init(stringLiteral v: String) { self = .texto(v) }
    init(booleanLiteral v: Bool) { self = .bool(v) }
    init(integerLiteral v: Int) { self = .numero(Double(v)) }
    init(arrayLiteral v: Json...) { self = .lista(v) }
    init(dictionaryLiteral v: (String, Json)...) { self = .objeto(Dictionary(v) { _, b in b }) }
}

/// Los nombres de los datos son los de la base de datos: ownerId ↔ owner_id.
enum Formato {
    static func leer<T: Decodable>(_ t: T.Type = T.self, _ datos: Data) throws -> T { let d = JSONDecoder(); d.keyDecodingStrategy = .convertFromSnakeCase; return try d.decode(T.self, from: datos) }
    static func leer<T: Decodable>(_ t: T.Type = T.self, _ texto: String) throws -> T { try leer(T.self, Data(texto.utf8)) }
    static func escribir<T: Encodable>(_ v: T) -> String { let e = JSONEncoder(); e.keyEncodingStrategy = .convertToSnakeCase; return String(decoding: (try? e.encode(v)) ?? Data(), as: UTF8.self) }
}

protocol ConVacio { static var vacio: Self { get } }
extension String: ConVacio { static var vacio: String { "" } }
extension Bool: ConVacio { static var vacio: Bool { false } }
extension Int: ConVacio { static var vacio: Int { 0 } }
extension Double: ConVacio { static var vacio: Double { 0 } }
extension Array: ConVacio { static var vacio: [Element] { [] } }
extension Dictionary: ConVacio { static var vacio: [Key: Value] { [:] } }
/// Un dato que puede faltar o venir nulo: entonces queda vacío.
@propertyWrapper struct Quiza<T: ConVacio> { var wrappedValue: T; init(wrappedValue: T) { self.wrappedValue = wrappedValue } }
extension Quiza: Equatable where T: Equatable {}
extension Quiza: Sendable where T: Sendable {}
extension Quiza: Decodable where T: Decodable { init(from d: Decoder) throws { let c = try d.singleValueContainer(); wrappedValue = c.decodeNil() ? .vacio : try c.decode(T.self) } }
extension Quiza: Encodable where T: Encodable { func encode(to e: Encoder) throws { var c = e.singleValueContainer(); try c.encode(wrappedValue) } }
extension KeyedDecodingContainer { func decode<T: Decodable>(_ t: Quiza<T>.Type, forKey k: Key) throws -> Quiza<T> { try decodeIfPresent(t, forKey: k) ?? Quiza(wrappedValue: .vacio) } }
