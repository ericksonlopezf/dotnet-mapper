// Copyright © Erickson Lopez. MIT License.
using System;
using System.Reflection;
using AwesomeAssertions;
using Xunit;

namespace EricksonLopez.Mapper.Abstractions.Tests;

/// <summary>
/// Contains unit tests verifying the contracts and implementation behavior of <see cref="IConverter{TSource, TDestination}"/>.
/// Adheres strictly to ADR-021 (Method_Scenario_Result).
/// </summary>
public class ConverterTests
{
    private class Animal
    {
        public Animal(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    private sealed class Dog : Animal
    {
        public Dog(string name, string breed)
            : base(name)
        {
            Breed = breed;
        }

        public string Breed { get; }
    }

    private class AnimalDto
    {
        public AnimalDto(string name)
        {
            Name = name;
        }

        public string Name { get; }
    }

    private sealed class DogDto : AnimalDto
    {
        public DogDto(string name, string breed)
            : base(name)
        {
            Breed = breed;
        }

        public string Breed { get; }
    }

    private sealed class AnimalToDogDtoConverter : IConverter<Animal, DogDto>
    {
        public DogDto Convert(Animal source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            string breed = source is Dog dog ? dog.Breed : "Unknown";
            return new DogDto(source.Name, breed);
        }
    }

    private sealed class AnimalToAnimalDtoConverter : IConverter<Animal, AnimalDto>
    {
        public AnimalDto Convert(Animal source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return new AnimalDto(source.Name);
        }
    }

    private sealed class DogToDogDtoConverter : IConverter<Dog, DogDto>
    {
        public DogDto Convert(Dog source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            return new DogDto(source.Name, source.Breed);
        }
    }

    private sealed class SampleConverter : IConverter<int, string>
    {
        public string Convert(int source) => source.ToString();
    }

    private sealed class ReverseStringConverter : IConverter<string, string>
    {
        public string Convert(string source)
        {
            if (source is null) throw new ArgumentNullException(nameof(source));
            char[] chars = source.ToCharArray();
            Array.Reverse(chars);
            return new string(chars);
        }
    }

    [Fact]
    public void IConverter_WhenDirectImplementationCalled_ShouldConvertSourceToDestination()
    {
        // Arrange
        IConverter<int, string> converter = new SampleConverter();

        // Act
        var result = converter.Convert(42);

        // Assert
        result.Should().Be("42");
    }

    [Fact]
    public void IConverter_WhenCustomImplementationExecuted_ShouldTransformPayloadAccordingToContract()
    {
        // Arrange
        IConverter<string, string> converter = new ReverseStringConverter();

        // Act
        var result = converter.Convert("hello");

        // Assert
        result.Should().Be("olleh");

        Action act = () => converter.Convert(null!);
        act.Should().Throw<ArgumentNullException>().WithParameterName("source");
    }

    [Fact]
    public void IConverter_WhenAssignedWithContravariantInputAndCovariantOutput_ShouldConvertPolymorphically()
    {
        // Arrange
        IConverter<Animal, DogDto> concreteConverter = new AnimalToDogDtoConverter();
        IConverter<Dog, AnimalDto> polymorphicConverter = concreteConverter;
        var dog = new Dog("Rex", "Labrador");

        // Act
        AnimalDto result = polymorphicConverter.Convert(dog);

        // Assert
        polymorphicConverter.Should().BeSameAs(concreteConverter);
        var dogDto = result.Should().BeOfType<DogDto>().Subject;
        dogDto.Name.Should().Be("Rex");
        dogDto.Breed.Should().Be("Labrador");
    }

    [Fact]
    public void IConverter_WhenAssignedWithContravariantInput_ShouldAcceptDerivedSourceType()
    {
        // Arrange
        IConverter<Animal, AnimalDto> baseConverter = new AnimalToAnimalDtoConverter();
        IConverter<Dog, AnimalDto> derivedInputConverter = baseConverter;

        // Act
        AnimalDto result = derivedInputConverter.Convert(new Dog("Luna", "Beagle"));

        // Assert
        result.Name.Should().Be("Luna");
    }

    [Fact]
    public void IConverter_WhenAssignedWithCovariantOutput_ShouldReturnBaseDestinationType()
    {
        // Arrange
        IConverter<Dog, DogDto> derivedOutputConverter = new DogToDogDtoConverter();
        IConverter<Dog, AnimalDto> baseOutputConverter = derivedOutputConverter;

        // Act
        AnimalDto result = baseOutputConverter.Convert(new Dog("Max", "Shepherd"));

        // Assert
        var dogDto = result.Should().BeOfType<DogDto>().Subject;
        dogDto.Name.Should().Be("Max");
        dogDto.Breed.Should().Be("Shepherd");
    }

    [Fact]
    public void IConverter_TypeParameters_ShouldHaveContravariantInputAndCovariantOutputVariance()
    {
        // Arrange
        Type[] typeArguments = typeof(IConverter<,>).GetGenericArguments();

        // Assert
        typeArguments.Should().HaveCount(2);
        (typeArguments[0].GenericParameterAttributes & GenericParameterAttributes.VarianceMask)
            .Should().Be(GenericParameterAttributes.Contravariant);
        (typeArguments[1].GenericParameterAttributes & GenericParameterAttributes.VarianceMask)
            .Should().Be(GenericParameterAttributes.Covariant);
    }
}
