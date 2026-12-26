// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections;
using System.Collections.Generic;
using System.Threading.Tasks;
using AwesomeAssertions;
using EricksonLopez.Result;
using Xunit;

namespace EricksonLopez.Mapper.Result.Tests;

public sealed class ResultMappingListExtensionsTests
{
    private const string ExpectedNullCollectionMessage = "Result succeeded with a null collection value.";

    private sealed record ItemEntity(int Id, string Name);
    private sealed record ItemDto(int Id, string DisplayName);

    private static ItemDto ToDto(ItemEntity entity) => new(entity.Id, entity.Name.ToUpperInvariant());

    private sealed class ReadOnlyCollectionWrapper<T>(params T[] items) : IReadOnlyCollection<T>
    {
        public int Count => items.Length;
        public IEnumerator<T> GetEnumerator() => ((IEnumerable<T>)items).GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => items.GetEnumerator();
    }

    private sealed class ReadOnlyListWithoutEnumerator<T>(params T[] items) : IReadOnlyList<T>
    {
        public int Count => items.Length;
        public T this[int index] => items[index];
        public IEnumerator<T> GetEnumerator() => throw new NotSupportedException("Indexed access must be used instead of GetEnumerator().");
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private static IEnumerable<ItemEntity> YieldEntities()
    {
        yield return new ItemEntity(1, "alpha");
        yield return new ItemEntity(2, "beta");
    }

    [Fact]
    public void MapList_List_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        var result = Result<List<ItemEntity>>.Success([new(1, "alpha"), new(2, "beta")]);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"));
    }

    [Fact]
    public void MapList_Array_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        var result = Result<ItemEntity[]>.Success([new(1, "alpha"), new(2, "beta")]);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"));
    }

    [Fact]
    public void MapList_IReadOnlyList_WithTypeInference_WhenSuccess_ShouldMapAllItemsUsingIndexer()
    {
        IReadOnlyList<ItemEntity> items = new ReadOnlyListWithoutEnumerator<ItemEntity>(new ItemEntity(1, "alpha"), new ItemEntity(2, "beta"));
        var result = Result<IReadOnlyList<ItemEntity>>.Success(items);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"));
    }

    [Fact]
    public void MapList_IReadOnlyCollection_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        IReadOnlyCollection<ItemEntity> items = new ReadOnlyCollectionWrapper<ItemEntity>(
            new ItemEntity(1, "alpha"),
            new ItemEntity(2, "beta"),
            new ItemEntity(3, "gamma"));
        var result = Result<IReadOnlyCollection<ItemEntity>>.Success(items);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"), new ItemDto(3, "GAMMA"));
        mapped.Value.Should().BeOfType<List<ItemDto>>().Which.Capacity.Should().Be(3);
    }

    [Fact]
    public void MapList_IList_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        IList<ItemEntity> items = new List<ItemEntity> { new(1, "alpha"), new(2, "beta") };
        var result = Result<IList<ItemEntity>>.Success(items);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"));
    }

    [Fact]
    public void MapList_ICollection_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        ICollection<ItemEntity> items = new HashSet<ItemEntity>
        {
            new(1, "alpha"),
            new(2, "beta"),
            new(3, "gamma")
        };
        var result = Result<ICollection<ItemEntity>>.Success(items);

        var mapped = result.MapList(ToDto);

        mapped.IsSuccess.Should().BeTrue();
        mapped.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"), new ItemDto(3, "GAMMA"));
        mapped.Value.Should().BeOfType<List<ItemDto>>().Which.Capacity.Should().Be(3);
    }

    [Fact]
    public void MapList_IEnumerable_WithTypeInference_CoversAllRuntimeCollectionShapes()
    {
        var fromYield = Result<IEnumerable<ItemEntity>>.Success(YieldEntities()).MapList(ToDto);
        var fromHashSet = Result<IEnumerable<ItemEntity>>.Success(new HashSet<ItemEntity> { new(1, "alpha"), new(2, "beta"), new(3, "gamma") }).MapList(ToDto);
        var fromReadOnlyCol = Result<IEnumerable<ItemEntity>>.Success(new ReadOnlyCollectionWrapper<ItemEntity>(new ItemEntity(1, "alpha"), new ItemEntity(2, "beta"), new ItemEntity(3, "gamma"))).MapList(ToDto);
        var fromReadOnlyList = Result<IEnumerable<ItemEntity>>.Success(new ReadOnlyListWithoutEnumerator<ItemEntity>(new ItemEntity(4, "delta"), new ItemEntity(5, "epsilon"))).MapList(ToDto);

        fromYield.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"));
        fromHashSet.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"), new ItemDto(3, "GAMMA"));
        fromHashSet.Value.Should().BeOfType<List<ItemDto>>().Which.Capacity.Should().Be(3);
        fromReadOnlyCol.Value.Should().Equal(new ItemDto(1, "ALPHA"), new ItemDto(2, "BETA"), new ItemDto(3, "GAMMA"));
        fromReadOnlyCol.Value.Should().BeOfType<List<ItemDto>>().Which.Capacity.Should().Be(3);
        fromReadOnlyList.Value.Should().Equal(new ItemDto(4, "DELTA"), new ItemDto(5, "EPSILON"));
    }

    [Fact]
    public void MapList_AllOverloads_WithTypeInference_WhenEmpty_ShouldReturnEmptyList()
    {
        Result<List<ItemEntity>>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
        Result<ItemEntity[]>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
        Result<IReadOnlyList<ItemEntity>>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
        Result<IReadOnlyCollection<ItemEntity>>.Success(new ReadOnlyCollectionWrapper<ItemEntity>()).MapList(ToDto).Value.Should().BeEmpty();
        Result<IList<ItemEntity>>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
        Result<ICollection<ItemEntity>>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
        Result<IEnumerable<ItemEntity>>.Success([]).MapList(ToDto).Value.Should().BeEmpty();
    }

    [Fact]
    public void MapList_AllOverloads_WithTypeInference_WhenFailure_ShouldPreserveExactErrorWithoutInvokingMapFunc()
    {
        var error = Error.Validation("Items.Missing", "Items could not be loaded.");
        var invoked = 0;
        ItemDto Track(ItemEntity e)
        {
            invoked++;
            return ToDto(e);
        }

        var listMapped = Result<List<ItemEntity>>.Failure(error).MapList(Track);
        var arrayMapped = Result<ItemEntity[]>.Failure(error).MapList(Track);
        var roListMapped = Result<IReadOnlyList<ItemEntity>>.Failure(error).MapList(Track);
        var roColMapped = Result<IReadOnlyCollection<ItemEntity>>.Failure(error).MapList(Track);
        var iListMapped = Result<IList<ItemEntity>>.Failure(error).MapList(Track);
        var iColMapped = Result<ICollection<ItemEntity>>.Failure(error).MapList(Track);
        var enumMapped = Result<IEnumerable<ItemEntity>>.Failure(error).MapList(Track);

        invoked.Should().Be(0);
        foreach (var mapped in new[] { listMapped, arrayMapped, roListMapped, roColMapped, iListMapped, iColMapped, enumMapped })
        {
            mapped.IsFailure.Should().BeTrue();
            mapped.Error.Should().Be(error);
        }
    }

    [Fact]
    public void MapList_AllOverloads_WhenSuccessWithNullValue_ShouldThrowInvalidOperationExceptionWithMessage()
    {
        Func<ItemEntity, ItemDto> mapper = ToDto;

        ((Action)(() => Result<List<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<ItemEntity[]>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<IReadOnlyList<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<IReadOnlyCollection<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<IList<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<ICollection<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        ((Action)(() => Result<IEnumerable<ItemEntity>>.Success(null!).MapList(mapper)))
            .Should().Throw<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
    }

    [Fact]
    public void MapList_AllOverloads_WhenUninitializedResult_ShouldThrowInvalidOperationException()
    {
        ((Action)(() => default(Result<List<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<ItemEntity[]>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<IReadOnlyList<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<IReadOnlyCollection<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<IList<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<ICollection<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
        ((Action)(() => default(Result<IEnumerable<ItemEntity>>).MapList(ToDto))).Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void MapList_AllOverloads_WhenMapFuncNull_ShouldThrowArgumentNullException()
    {
        Func<ItemEntity, ItemDto> nullMapper = null!;
        var error = Error.Failure("Code", "Description");

        ((Action)(() => Result<List<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<ItemEntity[]>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IReadOnlyList<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IReadOnlyCollection<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IList<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<ICollection<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IEnumerable<ItemEntity>>.Success([]).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");

        ((Action)(() => Result<List<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<ItemEntity[]>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IReadOnlyList<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IReadOnlyCollection<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IList<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<ICollection<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
        ((Action)(() => Result<IEnumerable<ItemEntity>>.Failure(error).MapList(nullMapper)))
            .Should().Throw<ArgumentNullException>().WithParameterName("mapFunc");
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        var listResult = await Task.FromResult(Result<List<ItemEntity>>.Success([new(1, "a"), new(2, "b")])).MapListAsync(ToDto);
        var arrayResult = await Task.FromResult(Result<ItemEntity[]>.Success([new(2, "b"), new(3, "c")])).MapListAsync(ToDto);
        var roListResult = await Task.FromResult(Result<IReadOnlyList<ItemEntity>>.Success([new(3, "c"), new(4, "d")])).MapListAsync(ToDto);
        var roColResult = await Task.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success([new(4, "d"), new(5, "e")])).MapListAsync(ToDto);
        var iListResult = await Task.FromResult(Result<IList<ItemEntity>>.Success([new(5, "e"), new(6, "f")])).MapListAsync(ToDto);
        var iColResult = await Task.FromResult(Result<ICollection<ItemEntity>>.Success([new(6, "f"), new(7, "g")])).MapListAsync(ToDto);
        var enumResult = await Task.FromResult(Result<IEnumerable<ItemEntity>>.Success([new(7, "g"), new(8, "h")])).MapListAsync(ToDto);

        listResult.Value.Should().Equal(new ItemDto(1, "A"), new ItemDto(2, "B"));
        arrayResult.Value.Should().Equal(new ItemDto(2, "B"), new ItemDto(3, "C"));
        roListResult.Value.Should().Equal(new ItemDto(3, "C"), new ItemDto(4, "D"));
        roColResult.Value.Should().Equal(new ItemDto(4, "D"), new ItemDto(5, "E"));
        iListResult.Value.Should().Equal(new ItemDto(5, "E"), new ItemDto(6, "F"));
        iColResult.Value.Should().Equal(new ItemDto(6, "F"), new ItemDto(7, "G"));
        enumResult.Value.Should().Equal(new ItemDto(7, "G"), new ItemDto(8, "H"));
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WithTypeInference_WhenEmpty_ShouldReturnEmptyList()
    {
        (await Task.FromResult(Result<List<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<ItemEntity[]>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<IReadOnlyList<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success(new ReadOnlyCollectionWrapper<ItemEntity>())).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<IList<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<ICollection<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await Task.FromResult(Result<IEnumerable<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WithTypeInference_WhenFailure_ShouldPreserveError()
    {
        var error = Error.Conflict("Items.Conflict", "Conflict while fetching items.");
        var invoked = 0;
        ItemDto Track(ItemEntity e)
        {
            invoked++;
            return ToDto(e);
        }

        var results = new[]
        {
            await Task.FromResult(Result<List<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<ItemEntity[]>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<IReadOnlyList<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<IList<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<ICollection<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await Task.FromResult(Result<IEnumerable<ItemEntity>>.Failure(error)).MapListAsync(Track)
        };

        invoked.Should().Be(0);
        foreach (var mapped in results)
        {
            mapped.IsFailure.Should().BeTrue();
            mapped.Error.Should().Be(error);
        }
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WhenResultTaskNull_ShouldThrowArgumentNullException()
    {
        Func<ItemEntity, ItemDto> nullMapper = null!;

        Func<Task> actList = async () => await ((Task<Result<List<ItemEntity>>>)null!).MapListAsync(ToDto);
        Func<Task> actArray = async () => await ((Task<Result<ItemEntity[]>>)null!).MapListAsync(ToDto);
        Func<Task> actRoList = async () => await ((Task<Result<IReadOnlyList<ItemEntity>>>)null!).MapListAsync(ToDto);
        Func<Task> actRoCol = async () => await ((Task<Result<IReadOnlyCollection<ItemEntity>>>)null!).MapListAsync(ToDto);
        Func<Task> actIList = async () => await ((Task<Result<IList<ItemEntity>>>)null!).MapListAsync(ToDto);
        Func<Task> actICol = async () => await ((Task<Result<ICollection<ItemEntity>>>)null!).MapListAsync(ToDto);
        Func<Task> actEnum = async () => await ((Task<Result<IEnumerable<ItemEntity>>>)null!).MapListAsync(ToDto);

        Func<Task> actListBothNull = async () => await ((Task<Result<List<ItemEntity>>>)null!).MapListAsync(nullMapper);
        Func<Task> actArrayBothNull = async () => await ((Task<Result<ItemEntity[]>>)null!).MapListAsync(nullMapper);
        Func<Task> actRoListBothNull = async () => await ((Task<Result<IReadOnlyList<ItemEntity>>>)null!).MapListAsync(nullMapper);
        Func<Task> actRoColBothNull = async () => await ((Task<Result<IReadOnlyCollection<ItemEntity>>>)null!).MapListAsync(nullMapper);
        Func<Task> actIListBothNull = async () => await ((Task<Result<IList<ItemEntity>>>)null!).MapListAsync(nullMapper);
        Func<Task> actIColBothNull = async () => await ((Task<Result<ICollection<ItemEntity>>>)null!).MapListAsync(nullMapper);
        Func<Task> actEnumBothNull = async () => await ((Task<Result<IEnumerable<ItemEntity>>>)null!).MapListAsync(nullMapper);

        foreach (var act in new[]
        {
            actList, actArray, actRoList, actRoCol, actIList, actICol, actEnum,
            actListBothNull, actArrayBothNull, actRoListBothNull, actRoColBothNull, actIListBothNull, actIColBothNull, actEnumBothNull
        })
        {
            await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("resultTask");
        }
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WhenMapFuncNull_ShouldThrowArgumentNullExceptionBeforeAwaiting()
    {
        Func<ItemEntity, ItemDto> nullMapper = null!;
        var fault = new InvalidOperationException("Task should not be awaited when mapFunc is null.");

        Func<Task> actList = async () => await Task.FromException<Result<List<ItemEntity>>>(fault).MapListAsync(nullMapper);
        Func<Task> actArray = async () => await Task.FromException<Result<ItemEntity[]>>(fault).MapListAsync(nullMapper);
        Func<Task> actRoList = async () => await Task.FromException<Result<IReadOnlyList<ItemEntity>>>(fault).MapListAsync(nullMapper);
        Func<Task> actRoCol = async () => await Task.FromException<Result<IReadOnlyCollection<ItemEntity>>>(fault).MapListAsync(nullMapper);
        Func<Task> actIList = async () => await Task.FromException<Result<IList<ItemEntity>>>(fault).MapListAsync(nullMapper);
        Func<Task> actICol = async () => await Task.FromException<Result<ICollection<ItemEntity>>>(fault).MapListAsync(nullMapper);
        Func<Task> actEnum = async () => await Task.FromException<Result<IEnumerable<ItemEntity>>>(fault).MapListAsync(nullMapper);

        foreach (var act in new[] { actList, actArray, actRoList, actRoCol, actIList, actICol, actEnum })
        {
            await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("mapFunc");
        }
    }

    [Fact]
    public async Task MapListAsync_Task_AllOverloads_WhenSuccessWithNullValue_ShouldThrowInvalidOperationExceptionWithMessage()
    {
        Func<Task> actList = async () => await Task.FromResult(Result<List<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actArray = async () => await Task.FromResult(Result<ItemEntity[]>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actRoList = async () => await Task.FromResult(Result<IReadOnlyList<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actRoCol = async () => await Task.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actIList = async () => await Task.FromResult(Result<IList<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actICol = async () => await Task.FromResult(Result<ICollection<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actEnum = async () => await Task.FromResult(Result<IEnumerable<ItemEntity>>.Success(null!)).MapListAsync(ToDto);

        foreach (var act in new[] { actList, actArray, actRoList, actRoCol, actIList, actICol, actEnum })
        {
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        }
    }

    [Fact]
    public async Task MapListAsync_ValueTask_AllOverloads_WithTypeInference_WhenSuccess_ShouldMapAllItems()
    {
        var listResult = await ValueTask.FromResult(Result<List<ItemEntity>>.Success([new(1, "a"), new(2, "b")])).MapListAsync(ToDto);
        var arrayResult = await ValueTask.FromResult(Result<ItemEntity[]>.Success([new(2, "b"), new(3, "c")])).MapListAsync(ToDto);
        var roListResult = await ValueTask.FromResult(Result<IReadOnlyList<ItemEntity>>.Success([new(3, "c"), new(4, "d")])).MapListAsync(ToDto);
        var roColResult = await ValueTask.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success([new(4, "d"), new(5, "e")])).MapListAsync(ToDto);
        var iListResult = await ValueTask.FromResult(Result<IList<ItemEntity>>.Success([new(5, "e"), new(6, "f")])).MapListAsync(ToDto);
        var iColResult = await ValueTask.FromResult(Result<ICollection<ItemEntity>>.Success([new(6, "f"), new(7, "g")])).MapListAsync(ToDto);
        var enumResult = await ValueTask.FromResult(Result<IEnumerable<ItemEntity>>.Success([new(7, "g"), new(8, "h")])).MapListAsync(ToDto);

        listResult.Value.Should().Equal(new ItemDto(1, "A"), new ItemDto(2, "B"));
        arrayResult.Value.Should().Equal(new ItemDto(2, "B"), new ItemDto(3, "C"));
        roListResult.Value.Should().Equal(new ItemDto(3, "C"), new ItemDto(4, "D"));
        roColResult.Value.Should().Equal(new ItemDto(4, "D"), new ItemDto(5, "E"));
        iListResult.Value.Should().Equal(new ItemDto(5, "E"), new ItemDto(6, "F"));
        iColResult.Value.Should().Equal(new ItemDto(6, "F"), new ItemDto(7, "G"));
        enumResult.Value.Should().Equal(new ItemDto(7, "G"), new ItemDto(8, "H"));
    }

    [Fact]
    public async Task MapListAsync_ValueTask_AllOverloads_WithTypeInference_WhenEmpty_ShouldReturnEmptyList()
    {
        (await ValueTask.FromResult(Result<List<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<ItemEntity[]>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<IReadOnlyList<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success(new ReadOnlyCollectionWrapper<ItemEntity>())).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<IList<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<ICollection<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
        (await ValueTask.FromResult(Result<IEnumerable<ItemEntity>>.Success([])).MapListAsync(ToDto)).Value.Should().BeEmpty();
    }

    [Fact]
    public async Task MapListAsync_ValueTask_AllOverloads_WithTypeInference_WhenFailure_ShouldPreserveError()
    {
        var error = Error.NotFound("Items.NotFound", "No items found.");
        var invoked = 0;
        ItemDto Track(ItemEntity e)
        {
            invoked++;
            return ToDto(e);
        }

        var results = new[]
        {
            await ValueTask.FromResult(Result<List<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<ItemEntity[]>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<IReadOnlyList<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<IList<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<ICollection<ItemEntity>>.Failure(error)).MapListAsync(Track),
            await ValueTask.FromResult(Result<IEnumerable<ItemEntity>>.Failure(error)).MapListAsync(Track)
        };

        invoked.Should().Be(0);
        foreach (var mapped in results)
        {
            mapped.IsFailure.Should().BeTrue();
            mapped.Error.Should().Be(error);
        }
    }

    [Fact]
    public async Task MapListAsync_ValueTask_AllOverloads_WhenMapFuncNull_ShouldThrowArgumentNullExceptionBeforeAwaiting()
    {
        Func<ItemEntity, ItemDto> nullMapper = null!;
        var fault = new InvalidOperationException("ValueTask should not be awaited when mapFunc is null.");

        Func<Task> actList = async () => await new ValueTask<Result<List<ItemEntity>>>(Task.FromException<Result<List<ItemEntity>>>(fault)).MapListAsync(nullMapper);
        Func<Task> actArray = async () => await new ValueTask<Result<ItemEntity[]>>(Task.FromException<Result<ItemEntity[]>>(fault)).MapListAsync(nullMapper);
        Func<Task> actRoList = async () => await new ValueTask<Result<IReadOnlyList<ItemEntity>>>(Task.FromException<Result<IReadOnlyList<ItemEntity>>>(fault)).MapListAsync(nullMapper);
        Func<Task> actRoCol = async () => await new ValueTask<Result<IReadOnlyCollection<ItemEntity>>>(Task.FromException<Result<IReadOnlyCollection<ItemEntity>>>(fault)).MapListAsync(nullMapper);
        Func<Task> actIList = async () => await new ValueTask<Result<IList<ItemEntity>>>(Task.FromException<Result<IList<ItemEntity>>>(fault)).MapListAsync(nullMapper);
        Func<Task> actICol = async () => await new ValueTask<Result<ICollection<ItemEntity>>>(Task.FromException<Result<ICollection<ItemEntity>>>(fault)).MapListAsync(nullMapper);
        Func<Task> actEnum = async () => await new ValueTask<Result<IEnumerable<ItemEntity>>>(Task.FromException<Result<IEnumerable<ItemEntity>>>(fault)).MapListAsync(nullMapper);

        foreach (var act in new[] { actList, actArray, actRoList, actRoCol, actIList, actICol, actEnum })
        {
            await act.Should().ThrowAsync<ArgumentNullException>().WithParameterName("mapFunc");
        }
    }

    [Fact]
    public async Task MapListAsync_ValueTask_AllOverloads_WhenSuccessWithNullValue_ShouldThrowInvalidOperationExceptionWithMessage()
    {
        Func<Task> actList = async () => await ValueTask.FromResult(Result<List<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actArray = async () => await ValueTask.FromResult(Result<ItemEntity[]>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actRoList = async () => await ValueTask.FromResult(Result<IReadOnlyList<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actRoCol = async () => await ValueTask.FromResult(Result<IReadOnlyCollection<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actIList = async () => await ValueTask.FromResult(Result<IList<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actICol = async () => await ValueTask.FromResult(Result<ICollection<ItemEntity>>.Success(null!)).MapListAsync(ToDto);
        Func<Task> actEnum = async () => await ValueTask.FromResult(Result<IEnumerable<ItemEntity>>.Success(null!)).MapListAsync(ToDto);

        foreach (var act in new[] { actList, actArray, actRoList, actRoCol, actIList, actICol, actEnum })
        {
            await act.Should().ThrowAsync<InvalidOperationException>().WithMessage(ExpectedNullCollectionMessage);
        }
    }

    [Fact]
    public async Task MapAsync_WhenMapFuncNull_ShouldThrowArgumentNullExceptionBeforeAwaiting()
    {
        Func<ItemEntity, ItemDto> nullMapper = null!;
        var fault = new InvalidOperationException("Task should not be awaited when mapFunc is null.");

        Func<Task> actTask = async () => await Task.FromException<Result<ItemEntity>>(fault).MapAsync(nullMapper);
        Func<Task> actValueTask = async () => await new ValueTask<Result<ItemEntity>>(Task.FromException<Result<ItemEntity>>(fault)).MapAsync(nullMapper);

        await actTask.Should().ThrowAsync<ArgumentNullException>().WithParameterName("mapFunc");
        await actValueTask.Should().ThrowAsync<ArgumentNullException>().WithParameterName("mapFunc");
    }
}
