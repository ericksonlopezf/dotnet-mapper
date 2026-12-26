// Copyright © Erickson Lopez. MIT License.
using EricksonLopez.Mapper;

[assembly: MapperDefaults(
    StrictMapping = true,
    EnumMappingStrategy = EnumMappingStrategy.ByName,
    EnumIgnoreCase = true)]

[assembly: GenerateMapperRegistration]
