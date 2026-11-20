using System.Formats.Nrbf;
using System.Reflection;
using System.Resources;
using System.Runtime.Serialization;
using HarmonyLib;

namespace TextForms.Runner.Hook;

/// <summary>
/// Reads known UI resource records as data, including ResourceSet enumeration used by
/// ApplyResources. Never invokes serialized constructors or resolves application types.
/// </summary>
internal static class LegacyResources
{
    private const int MaximumImageBytes = 16 * 1024 * 1024;
    private static readonly FieldInfo s_store = typeof(ResourceReader)
        .GetField("_store", BindingFlags.Instance | BindingFlags.NonPublic)
        ?? throw new PlatformNotSupportedException("ResourceReader._store is unavailable.");
    private static readonly Dictionary<string, Type> s_enums = new[]
        { typeof(Control).Assembly, typeof(Font).Assembly, typeof(ContentAlignment).Assembly }
        .SelectMany(assembly => assembly.GetExportedTypes())
        .Where(type => type.IsEnum && type.Namespace is "System.Windows.Forms" or "System.Drawing")
        .Distinct().ToDictionary(type => type.FullName!, StringComparer.Ordinal);

    internal static void Install(Harmony harmony)
    {
        MethodInfo original = typeof(ResourceReader).GetMethod("DeserializeObject", BindingFlags.Instance | BindingFlags.NonPublic,
            null, [typeof(int)], null) ?? throw new PlatformNotSupportedException("ResourceReader.DeserializeObject is unavailable.");
        harmony.Patch(original, prefix: new HarmonyMethod(typeof(LegacyResources).GetMethod(nameof(ReadObject), BindingFlags.Static | BindingFlags.NonPublic)!));
    }

    private static bool ReadObject(ResourceReader __instance, ref object? __result)
    {
        if (s_store.GetValue(__instance) is not BinaryReader reader || !reader.BaseStream.CanSeek) return true;
        Stream stream = reader.BaseStream;
        long position = stream.Position;
        try
        {
            if (NrbfDecoder.Decode(stream, leaveOpen: true) is ClassRecord record && Decode(record) is { } value)
            {
                __result = value;
                return false;
            }
        }
        catch (Exception exception) when (exception is SerializationException or InvalidDataException
            or ArgumentException or InvalidCastException or KeyNotFoundException or EndOfStreamException or NotSupportedException)
        {
            // Let the original reader report malformed or unsupported resources.
        }
        stream.Position = position;
        return true;
    }

    private static object? Decode(ClassRecord record)
    {
        string name = record.TypeName.FullName;
        if (s_enums.TryGetValue(name, out Type? enumType))
        {
            object? value = record.GetRawValue("value__");
            return value is byte or sbyte or short or ushort or int or uint or long or ulong
                ? Enum.ToObject(enumType, value) : null;
        }
        return name switch
        {
            "System.Drawing.Point" => new Point(record.GetInt32("x"), record.GetInt32("y")),
            "System.Drawing.Size" => new Size(record.GetInt32("width"), record.GetInt32("height")),
            "System.Drawing.PointF" => new PointF(record.GetSingle("x"), record.GetSingle("y")),
            "System.Drawing.SizeF" => new SizeF(record.GetSingle("width"), record.GetSingle("height")),
            "System.Drawing.Rectangle" => new Rectangle(record.GetInt32("x"), record.GetInt32("y"), record.GetInt32("width"), record.GetInt32("height")),
            "System.Drawing.RectangleF" => new RectangleF(record.GetSingle("x"), record.GetSingle("y"), record.GetSingle("width"), record.GetSingle("height")),
            "System.Windows.Forms.Padding" => record.GetBoolean("_all")
                ? new Padding(record.GetInt32("_top"))
                : new Padding(record.GetInt32("_left"), record.GetInt32("_top"), record.GetInt32("_right"), record.GetInt32("_bottom")),
            "System.Drawing.Font" => new Font(record.GetString("Name")!, record.GetSingle("Size"),
                (FontStyle)EnumValue(record, "Style"), (GraphicsUnit)EnumValue(record, "Unit")),
            "System.Drawing.Bitmap" or "System.Drawing.Icon" => DecodeImage(record, name),
            _ => null,
        };
    }

    private static int EnumValue(ClassRecord record, string member)
    {
        object? value = record.GetRawValue(member);
        return value is ClassRecord enumRecord ? enumRecord.GetInt32("value__") : (int)value!;
    }

    private static object? DecodeImage(ClassRecord record, string name)
    {
        string member = name == "System.Drawing.Bitmap" ? "Data" : "IconData";
        if (record.GetArrayRecord(member) is not SZArrayRecord<byte> bytes || bytes.Length > MaximumImageBytes) return null;
        using var stream = new MemoryStream(bytes.GetArray(), writable: false);
        if (name == "System.Drawing.Bitmap")
        {
            using var image = new Bitmap(stream);
            return image.Clone();
        }
        using var icon = new Icon(stream);
        return icon.Clone();
    }
}
