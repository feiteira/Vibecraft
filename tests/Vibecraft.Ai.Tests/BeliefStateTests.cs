using Vibecraft.Ai.Belief;
using Vibecraft.Sim;

namespace Vibecraft.Ai.Tests;

public class BeliefStateTests
{
    [Fact]
    public void Update_TracksVisibilityAndRetainsLastSeen()
    {
        var belief = new BeliefState();

        belief.Update(10, new[] { new VisibleEnemy(7, "choir.wolfpack", new Vec2(2f, 3f)) });

        Assert.True(belief.TryGetContact(7, out var contact));
        Assert.NotNull(contact);
        Assert.True(contact!.IsCurrentlyVisible);
        Assert.Equal(10, contact.LastSeenTick);
        Assert.Equal(new Vec2(2f, 3f), contact.LastSeenPosition);

        belief.Update(20, Array.Empty<VisibleEnemy>());

        Assert.True(belief.TryGetContact(7, out var stale));
        Assert.NotNull(stale);
        Assert.False(stale!.IsCurrentlyVisible);
        Assert.Equal(10, stale.LastSeenTick);
        Assert.Equal(new Vec2(2f, 3f), stale.LastSeenPosition);

        belief.Update(30, new[] { new VisibleEnemy(7, "choir.wolfpack", new Vec2(4f, 5f)) });

        Assert.True(belief.TryGetContact(7, out var refreshed));
        Assert.NotNull(refreshed);
        Assert.True(refreshed!.IsCurrentlyVisible);
        Assert.Equal(30, refreshed.LastSeenTick);
        Assert.Equal(new Vec2(4f, 5f), refreshed.LastSeenPosition);
    }

    [Fact]
    public void Update_TracksBuildingsAndSortsContacts()
    {
        var belief = new BeliefState();
        belief.Update(1, new[]
        {
            new VisibleEnemy(9, "rorgh.weaver", new Vec2(1f, 1f)),
            new VisibleEnemy(3, "earthans.barracks", new Vec2(2f, 2f), IsBuilding: true)
        });

        var contacts = belief.KnownEnemies.ToArray();

        Assert.Equal(new[] { 3, 9 }, contacts.Select(contact => contact.UnitId));
        Assert.True(contacts[0].IsBuilding);
        Assert.False(contacts[1].IsBuilding);
    }

    [Fact]
    public void Update_RejectsDuplicateAndInvalidVisibleEnemies()
    {
        var belief = new BeliefState();

        Assert.Throws<ArgumentException>(() => belief.Update(0, new[]
        {
            new VisibleEnemy(1, "a", Vec2.Zero),
            new VisibleEnemy(1, "b", Vec2.Zero)
        }));
        Assert.Throws<ArgumentException>(() => belief.Update(0, new[]
        {
            new VisibleEnemy(1, " ", Vec2.Zero)
        }));
        Assert.Throws<ArgumentException>(() => belief.Update(0, new[]
        {
            new VisibleEnemy(1, "a", new Vec2(float.PositiveInfinity, 0f))
        }));
        Assert.Throws<ArgumentOutOfRangeException>(() => belief.Update(-1, Array.Empty<VisibleEnemy>()));
    }

    [Fact]
    public void Forget_RemovesContact()
    {
        var belief = new BeliefState();
        belief.Update(1, new[] { new VisibleEnemy(1, "a", Vec2.Zero) });

        Assert.True(belief.Forget(1));
        Assert.False(belief.Forget(1));
        Assert.Empty(belief.KnownEnemies);
    }
}
