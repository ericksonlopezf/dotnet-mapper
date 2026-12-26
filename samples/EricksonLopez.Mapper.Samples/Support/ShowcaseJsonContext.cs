// Copyright © Erickson Lopez. MIT License.
using System.Text.Json.Serialization;
using EricksonLopez.Mapper.Samples.Levels;

namespace EricksonLopez.Mapper.Samples.Support;

[JsonSourceGenerationOptions(WriteIndented = false, PropertyNamingPolicy = JsonKnownNamingPolicy.CamelCase)]
[JsonSerializable(typeof(ConfigUserContract))]
[JsonSerializable(typeof(EnterpriseUserResponse))]
public partial class ShowcaseJsonContext : JsonSerializerContext
{
}
