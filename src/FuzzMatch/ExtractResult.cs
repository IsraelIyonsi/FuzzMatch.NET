namespace FuzzMatch;

/// <summary>
/// A single match produced by the <see cref="Process"/> extraction methods.
/// </summary>
/// <typeparam name="T">The choice element type.</typeparam>
/// <param name="Choice">The matched element exactly as it appeared in the choices.</param>
/// <param name="Score">The similarity score between 0 and 100 assigned by the scorer.</param>
/// <param name="Index">The zero-based position of the element in the original choices sequence.</param>
public sealed record ExtractResult<T>(T Choice, double Score, int Index);
