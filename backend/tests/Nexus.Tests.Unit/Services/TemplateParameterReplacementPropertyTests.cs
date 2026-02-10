// Nexus.Tests.Unit/Services/TemplateParameterReplacementPropertyTests.cs
// TemplateService 属性测试 - Property 13: 模板参数替换完整性
// Feature: docker-compose-support, Property 13: 模板参数替换完整性
// Validates: Requirements 6.3, 6.4

using FsCheck;
using FsCheck.Fluent;
using FluentAssertions;
using Nexus.Infrastructure.Docker;
using YamlDotNet.RepresentationModel;

namespace Nexus.Tests.Unit.Services;

/// <summary>
/// Property 13: 模板参数替换完整性属性测试
/// 对于任意模板和任意参数值映射（覆盖模板定义的所有参数），
/// 生成的 Compose 文件内容应是有效的 YAML，且不应包含任何未替换的占位符标记（如 ${PARAM_NAME}），
/// 所有参数值应被正确替换到生成的内容中。
/// Feature: docker-compose-support, Property 13: 模板参数替换完整性
/// Validates: Requirements 6.3, 6.4
/// </summary>
public class TemplateParameterReplacementPropertyTests
{
    /// <summary>
    /// FsCheck 配置：至少运行 100 次迭代，失败时抛出异常
    /// </summary>
    private static readonly Config PbtConfig = Config.QuickThrowOnFailure.WithMaxTest(100);

    /// <summary>
    /// 预定义的参数名集合（符合 ${PARAM_NAME} 格式要求）
    /// 使用预定义集合避免 FsCheck 3 中复杂的字符级生成器问题
    /// </summary>
    private static readonly string[] ParamNames =
    [
        "PORT", "VERSION", "HOST", "DB_NAME", "DB_USER",
        "DATA_DIR", "LOG_LEVEL", "MAX_CONN", "TIMEOUT", "WORKERS",
        "CACHE_SIZE", "APP_NAME", "DOMAIN", "PROTOCOL", "REGION"
    ];

    /// <summary>
    /// 预定义的 YAML 安全参数值集合（不包含会破坏 YAML 结构的特殊字符）
    /// </summary>
    private static readonly string[] SafeValues =
    [
        "8080", "3000", "5432", "latest", "1.0.0", "2.5.3",
        "localhost", "mydb", "admin", "production", "debug",
        "/data/app", "/var/log", "info", "warning", "16",
        "256", "60", "4", "1024", "myapp", "example.com",
        "https", "us-east-1", "alpine", "node20", "v3.2.1"
    ];

    #region 生成器

    /// <summary>
    /// 生成随机参数名
    /// </summary>
    private static Gen<string> ParamNameGen() => Gen.Elements(ParamNames);

    /// <summary>
    /// 生成 YAML 安全的参数值
    /// </summary>
    private static Gen<string> SafeParamValueGen() => Gen.Elements(SafeValues);

    /// <summary>
    /// 生成参数名到参数值的映射（1-5 个参数）
    /// 使用 Gen.ListOf 生成参数对列表，然后去重确保参数名唯一
    /// </summary>
    private static Gen<IReadOnlyDictionary<string, string>> ParamMapGen()
    {
        // 生成参数名-值对的列表，然后过滤为 1-5 个唯一参数
        return Gen.ListOf(Gen.Zip(ParamNameGen(), SafeParamValueGen()))
            .Select(pairs =>
            {
                var dict = new Dictionary<string, string>();
                foreach (var (name, value) in pairs)
                {
                    dict.TryAdd(name, value);
                    if (dict.Count >= 5) break;
                }
                // 确保至少有一个参数
                if (dict.Count == 0)
                {
                    dict["PORT"] = "8080";
                }
                return (IReadOnlyDictionary<string, string>)dict;
            });
    }

    /// <summary>
    /// 根据参数映射生成包含对应占位符的 Compose 模板内容
    /// 生成的模板是有效的 YAML 格式，占位符嵌入在服务定义的环境变量中
    /// </summary>
    private static Gen<(string Template, IReadOnlyDictionary<string, string> Parameters)> TemplateWithParamsGen()
    {
        return ParamMapGen().Select(parameters =>
        {
            // 构建一个有效的 Compose YAML 模板，将参数作为占位符嵌入
            var yamlLines = new List<string>
            {
                "services:",
                "  app:",
                "    image: myapp:latest"
            };

            // 添加环境变量部分，每个参数对应一个 ${PARAM_NAME} 占位符
            if (parameters.Count > 0)
            {
                yamlLines.Add("    environment:");
                foreach (var paramName in parameters.Keys)
                {
                    yamlLines.Add($"      {paramName}: \"${{{paramName}}}\"");
                }
            }

            yamlLines.Add("    labels:");
            yamlLines.Add("      app.name: myapp");

            var template = string.Join("\n", yamlLines);
            return (Template: template, Parameters: parameters);
        });
    }

    /// <summary>
    /// 生成混合占位符格式的模板（同时包含 ${PARAM} 和 ${PARAM:-default} 格式）
    /// </summary>
    private static Gen<(string Template, IReadOnlyDictionary<string, string> Parameters)> MixedPlaceholderTemplateGen()
    {
        return ParamMapGen().Select(parameters =>
        {
            var yamlLines = new List<string>
            {
                "services:",
                "  web:",
                "    image: nginx:latest",
                "    environment:"
            };

            var paramList = parameters.ToList();
            for (var i = 0; i < paramList.Count; i++)
            {
                var (name, _) = paramList[i];
                if (i % 2 == 0)
                {
                    // 偶数索引：使用 ${PARAM_NAME} 格式（无默认值）
                    yamlLines.Add($"      {name}: \"${{{name}}}\"");
                }
                else
                {
                    // 奇数索引：使用 ${PARAM_NAME:-fallback} 格式（带默认值）
                    yamlLines.Add($"      {name}: \"${{{name}:-fallback_{name.ToLowerInvariant()}}}\"");
                }
            }

            var template = string.Join("\n", yamlLines);
            return (Template: template, Parameters: parameters);
        });
    }

    /// <summary>
    /// 生成多服务的 Compose 模板，参数分布在不同服务中
    /// </summary>
    private static Gen<(string Template, IReadOnlyDictionary<string, string> Parameters)> MultiServiceTemplateGen()
    {
        return ParamMapGen().Select(parameters =>
        {
            var paramList = parameters.ToList();
            var yamlLines = new List<string> { "services:" };

            // 将参数分配到两个服务中
            var firstHalf = paramList.Take((paramList.Count + 1) / 2).ToList();
            var secondHalf = paramList.Skip((paramList.Count + 1) / 2).ToList();

            // 第一个服务
            yamlLines.Add("  frontend:");
            yamlLines.Add("    image: nginx:latest");
            if (firstHalf.Count > 0)
            {
                yamlLines.Add("    environment:");
                foreach (var (name, _) in firstHalf)
                {
                    yamlLines.Add($"      {name}: \"${{{name}}}\"");
                }
            }

            // 第二个服务
            yamlLines.Add("  backend:");
            yamlLines.Add("    image: node:latest");
            if (secondHalf.Count > 0)
            {
                yamlLines.Add("    environment:");
                foreach (var (name, _) in secondHalf)
                {
                    yamlLines.Add($"      {name}: \"${{{name}}}\"");
                }
            }

            var template = string.Join("\n", yamlLines);
            return (Template: template, Parameters: parameters);
        });
    }

    #endregion

    #region 辅助方法

    /// <summary>
    /// 尝试将内容解析为 YAML，验证是否为有效的 YAML 格式
    /// </summary>
    private static bool IsValidYaml(string content)
    {
        try
        {
            var yamlStream = new YamlStream();
            using var reader = new StringReader(content);
            yamlStream.Load(reader);
            return true;
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// 统计字符串中子串出现的次数
    /// </summary>
    private static int CountOccurrences(string source, string substring)
    {
        if (string.IsNullOrEmpty(source) || string.IsNullOrEmpty(substring))
            return 0;

        var count = 0;
        var index = 0;
        while ((index = source.IndexOf(substring, index, StringComparison.Ordinal)) != -1)
        {
            count++;
            index += substring.Length;
        }
        return count;
    }

    #endregion

    #region Property 13: 模板参数替换完整性

    /// <summary>
    /// Property 13: 对于任意模板和参数映射，替换后不应包含任何未替换的占位符
    /// 当所有参数都提供了值时，ReplaceParameters 应将所有 ${PARAM_NAME} 占位符替换为实际值，
    /// HasUnresolvedPlaceholders 应返回 false
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_WithAllParamsProvided_ShouldHaveNoUnresolvedPlaceholders()
    {
        var templateArb = Arb.From(TemplateWithParamsGen());

        var property = Prop.ForAll(templateArb, data =>
        {
            var (template, parameters) = data;

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：替换后不应包含未解析的占位符
            var hasUnresolved = TemplateService.HasUnresolvedPlaceholders(result);

            return Prop.Label(
                !hasUnresolved,
                $"替换后仍有未解析的占位符。模板参数数={parameters.Count}, " +
                $"结果内容前100字符='{(result.Length > 100 ? result[..100] : result)}'");
        });

        Check.One(nameof(ReplaceParameters_WithAllParamsProvided_ShouldHaveNoUnresolvedPlaceholders), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 对于任意模板和参数映射，替换后的内容应是有效的 YAML
    /// 使用 YamlDotNet 解析验证替换后的内容仍然是合法的 YAML 格式
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_WithAllParamsProvided_ShouldProduceValidYaml()
    {
        var templateArb = Arb.From(TemplateWithParamsGen());

        var property = Prop.ForAll(templateArb, data =>
        {
            var (template, parameters) = data;

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：替换后的内容应是有效的 YAML
            var isValid = IsValidYaml(result);

            return Prop.Label(
                isValid,
                $"替换后的内容不是有效的 YAML。参数数={parameters.Count}, " +
                $"结果内容='{(result.Length > 200 ? result[..200] : result)}'");
        });

        Check.One(nameof(ReplaceParameters_WithAllParamsProvided_ShouldProduceValidYaml), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 对于任意模板和参数映射，所有参数值应出现在替换后的内容中
    /// 验证每个提供的参数值都被正确替换到生成的内容中
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_WithAllParamsProvided_ShouldContainAllParamValues()
    {
        var templateArb = Arb.From(TemplateWithParamsGen());

        var property = Prop.ForAll(templateArb, data =>
        {
            var (template, parameters) = data;

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：所有参数值应出现在替换后的内容中
            var missingValues = parameters
                .Where(p => !result.Contains(p.Value))
                .Select(p => $"{p.Key}={p.Value}")
                .ToList();

            var allPresent = missingValues.Count == 0;

            return Prop.Label(
                allPresent,
                $"以下参数值未出现在替换结果中: [{string.Join(", ", missingValues)}]");
        });

        Check.One(nameof(ReplaceParameters_WithAllParamsProvided_ShouldContainAllParamValues), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 混合占位符格式（${PARAM} 和 ${PARAM:-default}）的替换完整性
    /// 验证两种占位符格式在提供参数值时都能被正确替换
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_MixedPlaceholders_ShouldHaveNoUnresolvedPlaceholders()
    {
        var templateArb = Arb.From(MixedPlaceholderTemplateGen());

        var property = Prop.ForAll(templateArb, data =>
        {
            var (template, parameters) = data;

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：替换后不应包含未解析的占位符
            var hasUnresolved = TemplateService.HasUnresolvedPlaceholders(result);

            // 验证：替换后的内容应是有效的 YAML
            var isValidYaml = IsValidYaml(result);

            // 验证：所有参数值应出现在替换后的内容中
            var allValuesPresent = parameters.All(p => result.Contains(p.Value));

            var allPassed = !hasUnresolved && isValidYaml && allValuesPresent;

            return Prop.Label(
                allPassed,
                $"无残留占位符={!hasUnresolved}, YAML有效={isValidYaml}, " +
                $"所有值存在={allValuesPresent}");
        });

        Check.One(nameof(ReplaceParameters_MixedPlaceholders_ShouldHaveNoUnresolvedPlaceholders), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 多服务模板的参数替换完整性
    /// 验证参数分布在多个服务中时，替换仍然完整且 YAML 有效
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_MultiServiceTemplate_ShouldBeCompleteAndValid()
    {
        var templateArb = Arb.From(MultiServiceTemplateGen());

        var property = Prop.ForAll(templateArb, data =>
        {
            var (template, parameters) = data;

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证三个核心属性
            var hasUnresolved = TemplateService.HasUnresolvedPlaceholders(result);
            var isValidYaml = IsValidYaml(result);
            var allValuesPresent = parameters.All(p => result.Contains(p.Value));

            var allPassed = !hasUnresolved && isValidYaml && allValuesPresent;

            return Prop.Label(
                allPassed,
                $"无残留占位符={!hasUnresolved}, YAML有效={isValidYaml}, " +
                $"所有值存在={allValuesPresent}, 参数数={parameters.Count}");
        });

        Check.One(nameof(ReplaceParameters_MultiServiceTemplate_ShouldBeCompleteAndValid), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 同一参数在模板中多次出现时，所有出现位置都应被替换
    /// 验证参数替换的全局性（不仅替换第一次出现）
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_DuplicatePlaceholders_ShouldReplaceAllOccurrences()
    {
        var paramArb = Arb.From(
            Gen.Zip(ParamNameGen(), SafeParamValueGen())
                .Select(t => (Name: t.Item1, Value: t.Item2))
        );

        var property = Prop.ForAll(paramArb, param =>
        {
            // 构建一个模板，同一参数在多个位置出现
            var placeholder = "${" + param.Name + "}";
            var template =
                "services:\n" +
                "  svc1:\n" +
                "    image: app:latest\n" +
                "    environment:\n" +
                "      FIRST: \"" + placeholder + "\"\n" +
                "      SECOND: \"" + placeholder + "\"\n" +
                "    labels:\n" +
                "      tag: \"" + placeholder + "\"";

            var parameters = new Dictionary<string, string> { [param.Name] = param.Value };

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：不应有未解析的占位符
            var hasUnresolved = TemplateService.HasUnresolvedPlaceholders(result);

            // 验证：参数值应出现 3 次（对应 3 个占位符位置）
            var occurrences = CountOccurrences(result, param.Value);

            return Prop.Label(
                !hasUnresolved && occurrences >= 3,
                $"无残留占位符={!hasUnresolved}, 参数值'{param.Value}'出现次数={occurrences}（期望>=3）");
        });

        Check.One(nameof(ReplaceParameters_DuplicatePlaceholders_ShouldReplaceAllOccurrences), PbtConfig, property);
    }

    /// <summary>
    /// Property 13: 带默认值的占位符在提供参数时应使用参数值而非默认值
    /// 验证用户提供的参数值优先级高于模板默认值
    /// Feature: docker-compose-support, Property 13: 模板参数替换完整性
    /// Validates: Requirements 6.3, 6.4
    /// </summary>
    [Fact]
    public void ReplaceParameters_WithDefaults_ShouldPreferProvidedValues()
    {
        var paramArb = Arb.From(
            Gen.Zip(ParamNameGen(), SafeParamValueGen())
                .Select(t => (Name: t.Item1, Value: t.Item2))
        );

        var property = Prop.ForAll(paramArb, param =>
        {
            // 构建带默认值的模板
            var defaultValue = "default_" + param.Name.ToLowerInvariant();
            var placeholder = "${" + param.Name + ":-" + defaultValue + "}";
            var template =
                "services:\n" +
                "  app:\n" +
                "    image: myapp:latest\n" +
                "    environment:\n" +
                "      " + param.Name + ": \"" + placeholder + "\"";

            var parameters = new Dictionary<string, string> { [param.Name] = param.Value };

            // 执行参数替换
            var result = TemplateService.ReplaceParameters(template, parameters);

            // 验证：应使用提供的参数值
            var containsProvidedValue = result.Contains(param.Value);
            // 验证：不应包含默认值（除非参数值恰好等于默认值）
            var containsDefault = result.Contains(defaultValue);
            var valueEqualsDefault = param.Value == defaultValue;

            // 验证：无残留占位符
            var hasUnresolved = TemplateService.HasUnresolvedPlaceholders(result);

            var passed = containsProvidedValue && !hasUnresolved
                && (valueEqualsDefault || !containsDefault);

            return Prop.Label(
                passed,
                $"包含提供值={containsProvidedValue}, 无残留占位符={!hasUnresolved}, " +
                $"参数名={param.Name}, 参数值={param.Value}");
        });

        Check.One(nameof(ReplaceParameters_WithDefaults_ShouldPreferProvidedValues), PbtConfig, property);
    }

    #endregion
}
