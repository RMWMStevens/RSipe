using System.Text.Json;
using System.Text.Json.Serialization.Metadata;

namespace RSipe.Lib.Recipes;

// The size rule: the body of a save stays under what the server and Apache accept.
public static partial class RecipeRules
{
    /// <summary>
    /// The most bytes a save body may have. The app and Apache stop a request body at 1 MiB (1,048,576 bytes); this leaves
    /// a margin of 48,576 for fields added later.
    /// </summary>
    public const int BodyMax = 1_000_000;

    /// <summary>The field name of the error for a recipe that is too big: the rule is about the whole recipe.</summary>
    public const string BodyField = "recipe";

    /// <summary>
    /// Returns the bytes of the JSON body that sends <paramref name="recipe"/>, written the way the client writes it
    /// (<see cref="RSipeJsonContext"/>, so a letter such as <c>é</c> takes 6 bytes). It counts while writing and holds no copy of the body.
    /// </summary>
    public static long BodyBytes(RecipeSave recipe) => CountBytes(recipe, RSipeJsonContext.Default.RecipeSave);

    /// <summary>Returns the bytes of the JSON body that sends <paramref name="save"/>, as <see cref="BodyBytes(RecipeSave)"/> does.</summary>
    public static long BodyBytes(ContributedVariationSave save) => CountBytes(save, RSipeJsonContext.Default.ContributedVariationSave);

    private static long CountBytes<T>(T value, JsonTypeInfo<T> type)
    {
        using var counter = new ByteCounter();
        JsonSerializer.Serialize(counter, value, type);
        return counter.Length;
    }

    private static void CheckBodySize(List<RuleError> errors, long bytes)
    {
        if (bytes > BodyMax)
        {
            errors.Add(new(BodyField, RecipeRule.TooBig));
        }
    }

    // A stream that only counts the bytes written to it.
    private sealed class ByteCounter : Stream
    {
        private long _length;

        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => _length;

        public override long Position
        {
            get => _length;
            set => throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count) => _length += count;

        public override void Write(ReadOnlySpan<byte> buffer) => _length += buffer.Length;

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();
    }
}
