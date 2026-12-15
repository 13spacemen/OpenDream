using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using OpenDreamShared.Dream;
using Robust.Shared.Serialization.Manager.Attributes;

namespace Content.Tests;

/// <summary>
/// Filters key the client's cache of filter shaders (ClientAppearanceSystem.GetFilterShader),
/// so equal params must give equal filters with the same hash, frame after frame
/// </summary>
[TestFixture]
public sealed class DreamFilterKeyTests {
    private static IEnumerable<Type> FilterTypes => DreamFilter.AllTypes.Append(typeof(DreamFilter));

    /// <summary>
    /// Any other field takes part in the record's equality and hash too, and a field the client changes while drawing
    /// made every lookup miss: a new shader each frame, and a cache that grew with the round
    /// </summary>
    [Test]
    public void EveryFieldIsAFilterParam([ValueSource(nameof(FilterTypes))] Type filterType) {
        var fields = filterType.GetFields(BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

        foreach (var field in fields) {
            Assert.That(field.GetCustomAttribute<DataFieldAttribute>(), Is.Not.Null,
                $"{filterType.Name}.{field.Name} isn't a filter param");
        }
    }

    [Test]
    public void BlurPassesFindTheirCachedShader() {
        // DreamIcon runs a blur as two passes, making the second pass's filter with a "with" copy each frame
        var blur = new DreamFilterBlur { FilterType = "blur", Size = 2f };
        var cache = new Dictionary<DreamFilter, int> {
            [blur] = 1,
            [blur with { FilterType = "blur_vertical" }] = 2
        };

        Assert.That(cache[blur with { FilterType = "blur_vertical" }], Is.EqualTo(2));
        Assert.That(cache[new DreamFilterBlur { FilterType = "blur", Size = 2f }], Is.EqualTo(1));
        Assert.That(cache.ContainsKey(blur with { Size = 3f }), Is.False);
    }
}
