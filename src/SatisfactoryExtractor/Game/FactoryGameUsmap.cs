using System.Text;
using CUE4Parse.MappingsProvider;

namespace SatisfactoryExtractor.Game;

/// <summary>
/// Reads the game's <c>FactoryGame.usmap</c>. CUE4Parse's own reader fails on it: the game writes an optional property
/// (type 0x1c) with no inner type, and CUE4Parse expects one. Only the uncompressed version 1 layout the game ships is supported.
/// </summary>
internal sealed class FactoryGameUsmap : AbstractTypeMappingsProvider {
    private const ushort Magic = 0x30C4;
    private const byte SupportedVersion = 1;
    private const byte NoCompression = 0;

    private static readonly string[] PropertyTypeNames = [
        "ByteProperty", "BoolProperty", "IntProperty", "FloatProperty", "ObjectProperty", "NameProperty", "DelegateProperty",
        "DoubleProperty", "ArrayProperty", "StructProperty", "StrProperty", "TextProperty", "InterfaceProperty",
        "MulticastDelegateProperty", "WeakObjectProperty", "LazyObjectProperty", "AssetObjectProperty", "SoftObjectProperty",
        "UInt64Property", "UInt32Property", "UInt16Property", "Int64Property", "Int16Property", "Int8Property", "MapProperty",
        "SetProperty", "EnumProperty", "FieldPathProperty", "OptionalProperty", "Utf8StrProperty", "AnsiStrProperty",
        "ClassProperty", "MulticastInlineDelegateProperty", "SoftClassProperty"
    ];

    private readonly string _path;

    public FactoryGameUsmap(string path) {
        _path = path;
        Reload();
    }

    public override TypeMappings? MappingsForGame { get; protected set; } = new();

    public override void Load(string path, StringComparer? comparer = null) => Load(File.ReadAllBytes(path), comparer);

    public override void Load(byte[] bytes, StringComparer? comparer = null) => MappingsForGame = Parse(bytes, comparer ?? StringComparer.OrdinalIgnoreCase);

    public override void Reload() => Load(_path);

    private static TypeMappings Parse(byte[] bytes, StringComparer comparer) {
        using var stream = new MemoryStream(bytes);
        using var reader = new BinaryReader(stream, Encoding.UTF8);

        if (reader.ReadUInt16() != Magic) {
            throw new InvalidDataException("Not a usmap file.");
        }

        var version = reader.ReadByte();
        if (version != SupportedVersion) {
            throw new NotSupportedException($"Usmap version {version} is not supported, only version {SupportedVersion}.");
        }

        if (reader.ReadInt32() != 0) {
            reader.ReadInt32();
            reader.ReadInt32();
            var customVersions = reader.ReadInt32();
            stream.Seek(customVersions * 20L, SeekOrigin.Current);
            reader.ReadUInt32();
        }

        if (reader.ReadByte() != NoCompression) {
            throw new NotSupportedException("A compressed usmap is not supported.");
        }

        reader.ReadUInt32();
        reader.ReadUInt32();

        var names = new string[reader.ReadUInt32()];
        for (var i = 0; i < names.Length; i++) {
            names[i] = Encoding.UTF8.GetString(reader.ReadBytes(reader.ReadByte()));
        }

        string? Name() {
            var index = reader.ReadInt32();
            return index < 0 ? null : names[index];
        }

        var enums = new Dictionary<string, Dictionary<long, string>>();
        var enumCount = reader.ReadUInt32();
        for (var i = 0; i < enumCount; i++) {
            var enumName = Name()!;
            var values = new Dictionary<long, string>();
            var valueCount = reader.ReadByte();
            for (var j = 0; j < valueCount; j++) {
                values[j] = Name()!;
            }

            enums.TryAdd(enumName, values);
        }

        PropertyType Type() {
            var kind = reader.ReadByte();
            var name = kind < PropertyTypeNames.Length ? PropertyTypeNames[kind] : string.Empty;
            string? structType = null;
            string? enumName = null;
            PropertyType? inner = null;
            PropertyType? value = null;

            switch (name) {
                case "EnumProperty":
                    inner = Type();
                    enumName = Name();
                    break;
                case "StructProperty":
                    structType = Name();
                    break;
                case "ArrayProperty":
                case "SetProperty":
                    inner = Type();
                    break;
                case "MapProperty":
                    inner = Type();
                    value = Type();
                    break;
            }

            return new PropertyType(name, structType, inner, value, enumName);
        }

        var structs = new Dictionary<string, Struct>(comparer);
        var mappings = new TypeMappings(structs, enums);
        var structCount = reader.ReadUInt32();
        for (var i = 0; i < structCount; i++) {
            var name = Name()!;
            var superType = Name();
            var propertyCount = reader.ReadUInt16();
            var serializable = reader.ReadUInt16();
            var properties = new Dictionary<int, PropertyInfo>();
            for (var j = 0; j < serializable; j++) {
                var index = reader.ReadUInt16();
                var arraySize = reader.ReadByte();
                var info = new PropertyInfo(index, Name()!, Type(), arraySize);
                for (var k = 0; k < arraySize; k++) {
                    var clone = (PropertyInfo) info.Clone();
                    clone.Index = k;
                    properties[index + k] = clone;
                }
            }

            structs[name] = new Struct(mappings, name, superType, properties, propertyCount);
        }

        return mappings;
    }
}
