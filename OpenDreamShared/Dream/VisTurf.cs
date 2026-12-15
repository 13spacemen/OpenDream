using System;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Dream;

/// <summary>
/// A turf in an atom's vis_contents, by its coordinates on the map
/// </summary>
/// <remarks>
/// Clients know every turf's appearance from the map's tiles, so this is all they need to draw one
/// </remarks>
[Serializable, NetSerializable]
public readonly record struct VisTurf(int X, int Y, int Z);
