using Nexus.Core.Entities;
using System.Globalization;
using Nexus.Core.DTOs;

namespace Nexus.Core.Converters;

/// <summary>
/// 枚举列的 PalORM 值转换器：按整数存取（与 SqlSugar 的存量存储一致）。
/// 背景（探针四实证）：SqlSugar 把枚举列存为整数文本（如 "2"），PalORM 默认存枚举名
/// （如 "Second"）且其生成的解析拒绝数字字符串（"Value '2' does not match a
/// defined member"），导致存量行不可读。本转换器读写都走整数字符串，
/// 与存量数据完全兼容，无需数据迁移；读取时兼容枚举名（TryParse 优先）。
/// 接口签名 IValueConverter{TModel, TProvider}：ToProvider 收模型值返库值。
/// </summary>
/// <typeparam name="T">枚举类型</typeparam>
public class EnumStoredAsIntConverter<T> : PalORM.IValueConverter<T, string> where T : struct, Enum
{
    public string ToProvider(T value) =>
        Convert.ToInt64(value, CultureInfo.InvariantCulture).ToString(CultureInfo.InvariantCulture);

    public T FromProvider(string value) =>
        Enum.TryParse(value, ignoreCase: true, out T parsed)
            ? parsed
            : (T)Enum.ToObject(typeof(T), long.Parse(value, CultureInfo.InvariantCulture));
}

// PalORM 源生成器要求转换器为非泛型具体类型（PALORM016），
/// 以下为各枚举的非泛型子类（继承泛型基类的无参构造与实现）。
public class UserRoleConverter : EnumStoredAsIntConverter<UserRole> { }

public class DownloadTypeConverter : EnumStoredAsIntConverter<DownloadType> { }

public class DownloadStatusConverter : EnumStoredAsIntConverter<DownloadStatus> { }

public class ResourcePermissionConverter : EnumStoredAsIntConverter<ResourcePermission> { }

public class MediaTypeConverter : EnumStoredAsIntConverter<MediaType> { }

public class MediaDirectoryTypeConverter : EnumStoredAsIntConverter<MediaDirectoryType> { }
