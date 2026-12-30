using System.Globalization;
using System.Reflection;

using Stellar.Core.Settings.Sources;
using Stellar.Kernel.Settings;

namespace Stellar.Core.Settings;

/// <summary>
/// Finds the options of an <see cref="OptionSet"/>, fills them from a source, and tells what they are.
/// </summary>
internal static class OptionFiller
{
    // An option as its property declares it
    private sealed record Declared(
        PropertyInfo Property,
        string Name,
        OptionKind Kind,
        string? Description,
        Action<object, object?> Set);

    public static void Fill(OptionSet target, ISettingsSource source, IOptionTarget problems, string path)
    {
        foreach (Declared option in Options(target.GetType()))
        {
            if (option.Kind == OptionKind.Section)
            {
                FillSection(target, option, source, problems, path);
                continue;
            }

            if (!source.TryGetValue(option.Name, out string text) || string.IsNullOrWhiteSpace(text))
            {
                continue;
            }

            text = text.Trim();
            if (TryRead(option.Kind, option.Property.PropertyType, text, out object? value, out string expected))
            {
                option.Set(target, value);
            }
            else
            {
                problems.AddProblem($"{path}{option.Name}: '{text}' is not {expected}");
            }
        }
    }

    public static IReadOnlyList<OptionInfo> Describe(OptionSet set)
    {
        return
        [
            .. Options(set.GetType())
                .Select(option =>
                {
                    object? fallback = option.Property.GetValue(set);
                    IReadOnlyList<OptionInfo> inner = option.Kind == OptionKind.Section
                        ? Describe((OptionSet?)fallback
                                   ?? (OptionSet)Activator.CreateInstance(option.Property.PropertyType)!)
                        : [];
                    return new OptionInfo(option.Name, option.Kind, option.Property.PropertyType, fallback,
                        option.Description, inner);
                })
        ];
    }

    private static void FillSection(
        OptionSet target, Declared option, ISettingsSource source, IOptionTarget problems,
        string path)
    {
        // Something under the name that is no object: told, and the keys Name:Inner may still give the section
        if (source.TryGetValue(option.Name, out string text)
            && !string.IsNullOrWhiteSpace(text)
            && JsonSource.TryParse(text) is null)
        {
            problems.AddProblem($"{path}{option.Name}: '{text.Trim()}' is not a JSON object");
        }

        if (source.GetSection(option.Name) is not { } section)
        {
            return;
        }

        OptionSet inner = (OptionSet?)option.Property.GetValue(target)
                          ?? (OptionSet)Activator.CreateInstance(option.Property.PropertyType)!;
        Fill(inner, section, problems, path + option.Name + ":");
        option.Set(target, inner);
    }

    private static IEnumerable<Declared> Options(Type type)
    {
        foreach (PropertyInfo property in type.GetProperties(BindingFlags.Public | BindingFlags.Instance))
        {
            if (property.GetCustomAttribute<OptionAttribute>() is not { } option)
            {
                continue;
            }

            OptionKind kind = option.Kind == OptionKind.Auto ? KindOf(property) : option.Kind;
            Check(property, kind);
            yield return new Declared(property, option.Name ?? property.Name, kind, option.Description,
                SetterOf(property));
        }
    }

    // Faults of the code, told at the first read: a kind that cannot fit the property
    private static void Check(PropertyInfo property, OptionKind kind)
    {
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        bool fits = kind switch
        {
            OptionKind.Boolean => type == typeof(bool),
            OptionKind.Integer => IsWhole(type),
            OptionKind.Positive => IsWhole(type) || IsFractional(type),
            OptionKind.Number => IsWhole(type) || IsFractional(type),
            OptionKind.Text => type == typeof(string),
            OptionKind.Choice => type.IsEnum,
            OptionKind.Section => typeof(OptionSet).IsAssignableFrom(type),
            _ => false
        };

        if (!fits)
        {
            throw new InvalidOperationException(
                $"The option {property.DeclaringType?.Name}.{property.Name} is a {type.Name}: {kind} cannot be read into it");
        }
    }

    // A setter, init included, or the field behind a get-only auto-property: { get; } = fallback is enough
    private static Action<object, object?> SetterOf(PropertyInfo property)
    {
        if (property.SetMethod is not null)
        {
            return property.SetValue;
        }

        FieldInfo? field = property.DeclaringType?.GetField($"<{property.Name}>k__BackingField",
            BindingFlags.Instance | BindingFlags.NonPublic);
        if (field is not null)
        {
            return field.SetValue;
        }

        throw new InvalidOperationException(
            $"The option {property.DeclaringType?.Name}.{property.Name} cannot be set: make it {{ get; }} = fallback, "
            + "or give it a setter");
    }

    private static OptionKind KindOf(PropertyInfo property)
    {
        Type type = Nullable.GetUnderlyingType(property.PropertyType) ?? property.PropertyType;
        if (type == typeof(bool))
        {
            return OptionKind.Boolean;
        }

        if (type == typeof(string))
        {
            return OptionKind.Text;
        }

        if (type.IsEnum)
        {
            return OptionKind.Choice;
        }

        if (typeof(OptionSet).IsAssignableFrom(type))
        {
            return OptionKind.Section;
        }

        if (IsWhole(type))
        {
            return OptionKind.Integer;
        }

        if (IsFractional(type))
        {
            return OptionKind.Number;
        }

        throw new InvalidOperationException(
            $"No kind of option reads {type.Name} ({property.DeclaringType?.Name}.{property.Name}): give one in "
            + $"[{nameof(OptionAttribute)}]");
    }

    private static bool IsWhole(Type type)
    {
        return !type.IsEnum
               && Type.GetTypeCode(type) is TypeCode.SByte or TypeCode.Byte or TypeCode.Int16
                   or TypeCode.UInt16 or TypeCode.Int32 or TypeCode.UInt32 or TypeCode.Int64 or TypeCode.UInt64;
    }

    private static bool IsFractional(Type type)
    {
        return Type.GetTypeCode(type) is TypeCode.Single or TypeCode.Double or TypeCode.Decimal;
    }

    private static bool TryRead(
        OptionKind kind, Type propertyType, string text, out object? value,
        out string expected)
    {
        Type type = Nullable.GetUnderlyingType(propertyType) ?? propertyType;
        value = null;
        switch (kind)
        {
            case OptionKind.Boolean:
                expected = "true or false";
                if (!bool.TryParse(text, out bool boolean))
                {
                    return false;
                }

                value = boolean;
                return true;

            case OptionKind.Integer:
                expected = $"a whole number ({type.Name})";
                return TryReadWhole(text, type, false, out value);

            case OptionKind.Number:
                expected = $"a number ({type.Name})";
                return IsWhole(type)
                    ? TryReadWhole(text, type, false, out value)
                    : TryReadFractional(text, type, false, out value);

            case OptionKind.Positive:
                expected = IsWhole(type) ? $"a whole number above 0 ({type.Name})" : $"a number above 0 ({type.Name})";
                return IsWhole(type)
                    ? TryReadWhole(text, type, true, out value)
                    : TryReadFractional(text, type, true, out value);

            case OptionKind.Text:
                expected = "text";
                value = text;
                return true;

            case OptionKind.Choice:
                expected = $"one of {string.Join(", ", Enum.GetNames(type))}";
                // Names only: Enum.TryParse alone takes any number, and lists of names
                string? name = Enum
                    .GetNames(type)
                    .FirstOrDefault(name =>
                        string.Equals(name, text, StringComparison.OrdinalIgnoreCase));
                if (name is null)
                {
                    return false;
                }

                value = Enum.Parse(type, name);
                return true;

            default:
                expected = kind.ToString();
                return false;
        }
    }

    private static bool TryReadWhole(string text, Type type, bool positive, out object? value)
    {
        value = null;
        if (!decimal.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out decimal whole))
        {
            return false;
        }

        if (positive && whole <= 0)
        {
            return false;
        }

        return TryConvert(whole, type, out value);
    }

    private static bool TryReadFractional(string text, Type type, bool positive, out object? value)
    {
        value = null;
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out double number))
        {
            return false;
        }

        if (double.IsNaN(number) || double.IsInfinity(number))
        {
            return false;
        }

        if (positive && number <= 0)
        {
            return false;
        }

        return TryConvert(number, type, out value);
    }

    private static bool TryConvert(object number, Type type, out object? value)
    {
        try
        {
            value = Convert.ChangeType(number, type, CultureInfo.InvariantCulture);
            if (value is float single && float.IsInfinity(single))
            {
                value = null;
            }

            return value is not null;
        }
        catch (Exception exception) when (exception is OverflowException or InvalidCastException)
        {
            value = null;
            return false;
        }
    }
}
