// Copyright © Erickson Lopez. MIT License.
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using EricksonLopez.Result;

namespace EricksonLopez.Mapper.Result;

/// <summary>
/// Provides functional mapping extension methods for <see cref="Result{T}"/> instances.
/// </summary>
public static class ResultMappingExtensions
{
    private const string NullCollectionMessage = "Result succeeded with a null collection value.";

    /// <summary>
    /// Projects the success value of a <see cref="Result{T}"/> using the specified mapping delegate.
    /// </summary>
    /// <typeparam name="TSource">The source value type.</typeparam>
    /// <typeparam name="TDest">The destination value type.</typeparam>
    /// <param name="result">The source result instance.</param>
    /// <param name="mapFunc">The delegate used to transform the success value.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the projected value if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    public static Result<TDest> Map<TSource, TDest>(
        this Result<TSource> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<TDest>.Failure(result.Error);
        }

        return Result<TDest>.Success(mapFunc(result.Value));
    }

    /// <summary>
    /// Projects the success value of an asynchronous <see cref="Result{T}"/> task using the specified mapping delegate.
    /// </summary>
    /// <typeparam name="TSource">The source value type.</typeparam>
    /// <typeparam name="TDest">The destination value type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform the success value.</param>
    /// <returns>
    /// A task representing the asynchronous operation.
    /// The task result contains the projected <see cref="Result{T}"/>.
    /// </returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    public static async Task<Result<TDest>> MapAsync<TSource, TDest>(
        this Task<Result<TSource>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.Map(mapFunc);
    }

    /// <summary>
    /// Projects the success value of an asynchronous <see cref="Result{T}"/> value task using the specified mapping delegate.
    /// </summary>
    /// <typeparam name="TSource">The source value type.</typeparam>
    /// <typeparam name="TDest">The destination value type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform the success value.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains the projected <see cref="Result{T}"/>.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    public static async ValueTask<Result<TDest>> MapAsync<TSource, TDest>(
        this ValueTask<Result<TSource>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.Map(mapFunc);
    }

    /// <summary>
    /// Projects a sequence of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the collection.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<IEnumerable<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);

        if (source is IReadOnlyList<TSource> readOnlyList)
        {
            return Result<IReadOnlyList<TDest>>.Success(MapReadOnlyListCore(readOnlyList, mapFunc));
        }

        var list = source switch
        {
            ICollection<TSource> collection => new List<TDest>(collection.Count),
            IReadOnlyCollection<TSource> readOnlyCollection => new List<TDest>(readOnlyCollection.Count),
            _ => new List<TDest>()
        };

        foreach (var item in source)
        {
            list.Add(mapFunc(item));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects a list of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the list.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<List<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        var list = new List<TDest>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            list.Add(mapFunc(source[i]));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects an array of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the array.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<TSource[]> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        var list = new List<TDest>(source.Length);
        for (var i = 0; i < source.Length; i++)
        {
            list.Add(mapFunc(source[i]));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects a read-only list of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the read-only list.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<IReadOnlyList<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        return Result<IReadOnlyList<TDest>>.Success(MapReadOnlyListCore(source, mapFunc));
    }

    /// <summary>
    /// Projects a read-only collection of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the read-only collection.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<IReadOnlyCollection<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        var list = new List<TDest>(source.Count);
        foreach (var item in source)
        {
            list.Add(mapFunc(item));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects a mutable list interface contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the list.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<IList<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        var list = new List<TDest>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            list.Add(mapFunc(source[i]));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects a collection of items contained in a successful <see cref="Result{T}"/> into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="result">The source result containing the collection.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A new <see cref="Result{T}"/> containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException"><paramref name="result"/> succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static Result<IReadOnlyList<TDest>> MapList<TSource, TDest>(
        this Result<ICollection<TSource>> result,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        if (result.IsFailure)
        {
            return Result<IReadOnlyList<TDest>>.Failure(result.Error);
        }

        var source = result.Value ?? throw new InvalidOperationException(NullCollectionMessage);
        var list = new List<TDest>(source.Count);
        foreach (var item in source)
        {
            list.Add(mapFunc(item));
        }

        return Result<IReadOnlyList<TDest>>.Success(list);
    }

    /// <summary>
    /// Projects a sequence of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<IEnumerable<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a list of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<List<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects an array of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<TSource[]>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a read-only list of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<IReadOnlyList<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a read-only collection of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<IReadOnlyCollection<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a mutable list interface contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<IList<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a collection of items contained in an asynchronous <see cref="Result{T}"/> task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>A task representing the asynchronous operation containing the mapped list if successful; otherwise, the original error.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="resultTask"/> or <paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async Task<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this Task<Result<ICollection<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(resultTask);
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a sequence of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<IEnumerable<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a list of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<List<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects an array of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<TSource[]>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a read-only list of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<IReadOnlyList<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a read-only collection of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<IReadOnlyCollection<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a mutable list interface contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<IList<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    /// <summary>
    /// Projects a collection of items contained in an asynchronous <see cref="Result{T}"/> value task into a read-only list of <typeparamref name="TDest"/>.
    /// </summary>
    /// <typeparam name="TSource">The source element type.</typeparam>
    /// <typeparam name="TDest">The destination element type.</typeparam>
    /// <param name="resultTask">The asynchronous value task returning the source result.</param>
    /// <param name="mapFunc">The delegate used to transform each item.</param>
    /// <returns>
    /// A <see cref="ValueTask{TResult}"/> representing the asynchronous (or synchronously completed) operation.
    /// The result contains a new <see cref="Result{T}"/> with the mapped list if successful; otherwise, the original error.
    /// </returns>
    /// <remarks>
    /// Because <see cref="ValueTask{TResult}"/> is a value type (struct), <paramref name="resultTask"/> cannot be
    /// <see langword="null"/> and no null check is performed for it. Only <paramref name="mapFunc"/> is validated.
    /// </remarks>
    /// <exception cref="ArgumentNullException"><paramref name="mapFunc"/> is <see langword="null"/>.</exception>
    /// <exception cref="InvalidOperationException">The underlying result succeeded with a <see langword="null"/> collection value or is uninitialized.</exception>
    public static async ValueTask<Result<IReadOnlyList<TDest>>> MapListAsync<TSource, TDest>(
        this ValueTask<Result<ICollection<TSource>>> resultTask,
        Func<TSource, TDest> mapFunc)
    {
        ArgumentNullException.ThrowIfNull(mapFunc);

        var result = await resultTask.ConfigureAwait(false);
        return result.MapList(mapFunc);
    }

    private static List<TDest> MapReadOnlyListCore<TSource, TDest>(
        IReadOnlyList<TSource> source,
        Func<TSource, TDest> mapFunc)
    {
        var list = new List<TDest>(source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            list.Add(mapFunc(source[i]));
        }

        return list;
    }
}
