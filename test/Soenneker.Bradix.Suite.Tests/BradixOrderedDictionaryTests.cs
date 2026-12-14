using System.Threading.Tasks;
using System.Threading;

namespace Soenneker.Bradix.Suite.Tests;

public sealed class BradixOrderedDictionaryTests
{
    [Test]
    public async Task Indexed_collection_tracks_adjacent_moves_and_tail_edits()
    {
        var dictionary = new BradixOrderedDictionary<int, int>();
        for (int i = 0; i < 128; i++) dictionary.Set(i, i);
        _ = dictionary.IndexOf(-1);
        _ = dictionary.IndexOf(127);

        dictionary.SetAfter(4, 2, 2);
        dictionary.SetBefore(3, 5, 5);
        dictionary.SetBefore(127, 128, 128);
        dictionary.Delete(125);
        dictionary.DeleteAt(-1);

        await Assert.That(dictionary.IndexOf(5)).IsEqualTo(2);
        await Assert.That(dictionary.IndexOf(2)).IsEqualTo(5);
        await Assert.That(dictionary.IndexOf(128)).IsEqualTo(126);
        await Assert.That(dictionary.IndexOf(125)).IsEqualTo(-1);
        await Assert.That(dictionary.IndexOf(127)).IsEqualTo(-1);
        for (int i = 0; i < dictionary.Count; i++)
            await Assert.That(dictionary.IndexOf(dictionary.KeyAt(i))).IsEqualTo(i);
    }

    [Test]
    public async Task Large_collection_preserves_positions_across_appends_moves_and_removals()
    {
        var dictionary = new BradixOrderedDictionary<int, int>();
        for (int i = 0; i < 64; i++) dictionary.Set(i, i);
        await Assert.That(dictionary.IndexOf(50)).IsEqualTo(50);
        await Assert.That(dictionary.IndexOf(40)).IsEqualTo(40);
        await Assert.That(dictionary.IndexOf(63)).IsEqualTo(63);
        dictionary.Set(64, 64);
        await Assert.That(dictionary.IndexOf(64)).IsEqualTo(64);
        dictionary.Insert(0, 40, 400);
        await Assert.That(dictionary.IndexOf(40)).IsEqualTo(0);
        await Assert.That(dictionary.IndexOf(0)).IsEqualTo(1);
        dictionary.DeleteAt(0);
        await Assert.That(dictionary.IndexOf(40)).IsEqualTo(-1);
        await Assert.That(dictionary.IndexOf(0)).IsEqualTo(0);
        dictionary.Delete(0);
        await Assert.That(dictionary.IndexOf(1)).IsEqualTo(0);
        dictionary.Clear();
        await Assert.That(dictionary.IndexOf(1)).IsEqualTo(-1);
    }

    [Test]
    public async ValueTask DeleteAt_preserves_order_and_supports_negative_indices(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();
        dictionary.Set("alpha", 1).Set("beta", 2).Set("gamma", 3).Set("delta", 4);

        await Assert.That(dictionary.DeleteAt(1)).IsTrue();
        await Assert.That(dictionary.ContainsKey("beta")).IsFalse();
        await Assert.That(string.Join(",", dictionary.Keys)).IsEqualTo("alpha,gamma,delta");
        await Assert.That(dictionary.DeleteAt(-1)).IsTrue();
        await Assert.That(dictionary.DeleteAt(-2)).IsTrue();
        await Assert.That(dictionary.Count).IsEqualTo(1);
        await Assert.That(dictionary.At(0)).IsEqualTo(3);
        await Assert.That(dictionary.DeleteAt(-2)).IsFalse();
        await Assert.That(dictionary.DeleteAt(1)).IsFalse();
        await Assert.That(dictionary.DeleteAt(0)).IsTrue();
        await Assert.That(dictionary.DeleteAt(0)).IsFalse();
    }

    [Test]
    public async ValueTask Set_preserves_existing_key_position(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();

        dictionary.Set("alpha", 1);
        dictionary.Set("beta", 2);
        dictionary.Set("alpha", 3);

        await Assert.That(string.Join(",", dictionary.Keys)).IsEqualTo("alpha,beta");
        await Assert.That(dictionary["alpha"]).IsEqualTo(3);
    }

    [Test]
    public async ValueTask Insert_moves_existing_key_to_requested_position(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();

        dictionary.Set("alpha", 1);
        dictionary.Set("beta", 2);
        dictionary.Set("blue", 3);
        dictionary.Insert(0, "blue", 30);

        await Assert.That(string.Join(",", dictionary.Keys)).IsEqualTo("blue,alpha,beta");
        await Assert.That(dictionary["blue"]).IsEqualTo(30);
    }

    [Test]
    public async ValueTask Relative_moves_preserve_values_at_the_end_of_the_collection(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();
        dictionary.Set("a", 1).Set("b", 2).Set("c", 3);
        dictionary.SetBefore("c", "a", 4);
        await Assert.That(string.Join(",", dictionary.Keys)).IsEqualTo("b,a,c");
        dictionary.SetAfter("c", "b", 5);
        await Assert.That(string.Join(",", dictionary.Keys)).IsEqualTo("a,c,b");
        await Assert.That(dictionary.From("c", int.MaxValue)).IsEqualTo(5);
        await Assert.That(dictionary.KeyFrom("b", int.MaxValue)).IsEqualTo("b");
    }

    [Test]
    public async ValueTask Before_after_and_from_follow_current_order(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();

        dictionary.Set("alpha", 1);
        dictionary.Set("beta", 2);
        dictionary.Set("gamma", 3);

        await Assert.That(dictionary.Before("beta")?.Key).IsEqualTo("alpha");
        await Assert.That(dictionary.After("beta")?.Key).IsEqualTo("gamma");
        await Assert.That(dictionary.From("alpha", 2)).IsEqualTo(3);
        await Assert.That(dictionary.From("beta", -1)).IsEqualTo(1);
    }

    [Test]
    public async ValueTask Before_and_after_return_null_at_boundaries_and_for_missing_keys(CancellationToken cancellationToken)
    {
        var dictionary = new BradixOrderedDictionary<string, int>();

        dictionary.Set("alpha", 1);
        dictionary.Set("beta", 2);
        dictionary.Set("gamma", 3);

        await Assert.That(dictionary.Before("alpha")).IsNull();
        await Assert.That(dictionary.After("gamma")).IsNull();
        await Assert.That(dictionary.Before("missing")).IsNull();
        await Assert.That(dictionary.After("missing")).IsNull();
    }
}
