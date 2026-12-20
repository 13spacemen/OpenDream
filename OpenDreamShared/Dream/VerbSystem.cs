using System;
using System.Collections.Generic;
using JetBrains.Annotations;
using Robust.Shared.Analyzers;
using Robust.Shared.GameObjects;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Dream;

[Virtual]
public class VerbSystem : EntitySystem {
    [Serializable, NetSerializable]
    public struct VerbInfo {
        /// <summary>
        /// Display name of the verb
        /// <code>/mob/verb/show_inventory() becomes "show inventory"</code>
        /// or <code>set name = "Show Inventory"</code>
        /// </summary>
        public string Name;

        /// <summary>
        /// The verb panel this verb shows in
        /// <code>set category = "Debug"</code>
        /// </summary>
        public string Category;

        /// <summary>
        /// The "invisibility" attribute of this verb
        /// <code>set invisibility = 50</code>
        /// </summary>
        public sbyte Invisibility;

        /// <summary>
        /// The "hidden" attribute of this verb
        /// <code>set hidden = TRUE</code>
        /// </summary>
        public bool HiddenAttribute;

        /// <summary>
        /// If this verb should be shown in the popup menu. Defaults to true.
        /// <code>set popup_menu = TRUE</code>
        /// </summary>
        public bool ShowInPopupAttribute;

        /// <summary>
        /// Where the verb's src must be for the client to be able to execute it.
        /// <code>set src = usr</code>
        /// </summary>
        public VerbAccessibility Accessibility;

        /// <summary>
        /// Range, in turfs, that the client must be within for this verb to be accessible.
        /// This only applies when accessibility is one of the range types (range/view)
        /// </summary>
        public int Range;

        /// <summary>
        /// The arguments of this verb
        /// </summary>
        public VerbArg[] Arguments;

        /// <returns>The text used to execute this verb in an INPUT control</returns>
        [Pure]
        public string GetCommandName() =>
            Name.ToLowerInvariant().Replace(" ", "-"); // Case-insensitive, dashes instead of spaces

        [Pure]
        public string GetCategoryOrDefault(string defaultCategory) =>
            string.IsNullOrWhiteSpace(Category) ? defaultCategory : Category;

        // TODO: Hidden verbs probably shouldn't be sent to the client in the first place?
        [Pure]
        public bool IsHidden(bool ignoreHiddenAttr, sbyte seeInvisibility) =>
            (!ignoreHiddenAttr && (HiddenAttribute || Name.StartsWith('.'))) || seeInvisibility < Invisibility;

        // If the verb's first argument is an atom type, it takes that type as a target
        [Pure]
        public DreamValueType? GetTargetType() {
            if (Arguments.Length == 0)
                return null;

            var types = Arguments[0].Types & ~DreamValueType.Null;
            if (types == DreamValueType.Anything && Arguments[0].List == VerbArgList.Values)
                return null; // As in BYOND, the values in a list without a type don't count as targets

            return types;
        }

        public override string ToString() => GetCommandName();
    }

    [Serializable, NetSerializable]
    public struct VerbArg {
        /// <summary>
        /// Name of the argument
        /// </summary>
        public string Name;

        /// <summary>
        /// Types the argument is allowed to be
        /// </summary>
        public DreamValueType Types;

        /// <summary>
        /// Where the values the player picks this argument from come from. Only the server has them.
        /// </summary>
        public VerbArgList List;
    }

    [Serializable, NetSerializable]
    public enum VerbArgList : byte {
        /// <summary>There's no list: the player enters the value</summary>
        None,

        /// <summary>The argument's own list: <c>mob/M in mob_list</c></summary>
        Values,

        /// <summary>What's in view(), as with every atom or <c>as anything</c> argument that has no list of its own</summary>
        View
    }

    /// <summary>
    /// An argument that the player picked from the verb's list, or typed, by its name. Those in the list all have different ones.
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class VerbArgChoice(string name, int? requestId = null) {
        public string Name = name;

        /// <summary>The <see cref="RequestVerbChoicesEvent"/> that gave the name, or null if it was typed</summary>
        public int? RequestId = requestId;

        public override string ToString() => Name;
    }

    [Serializable, NetSerializable]
    public enum VerbAccessibility : byte {
        View,
        InView,
        OView,
        InOView,
        Range,
        InRange,
        ORange,
        InORange,
        InWorld,
        Usr,
        InUsr,
        UsrLoc,
        UsrGroup
    }

    [Serializable, NetSerializable]
    public sealed class AllVerbsEvent(List<VerbInfo> verbs) : EntityEventArgs {
        public List<VerbInfo> Verbs = verbs;
    }

    [Serializable, NetSerializable]
    public sealed class RegisterVerbEvent(int verbId, VerbInfo verbInfo) : EntityEventArgs {
        public int VerbId = verbId;
        public VerbInfo VerbInfo = verbInfo;
    }

    [Serializable, NetSerializable]
    public sealed class UpdateClientVerbsEvent(List<int> verbIds) : EntityEventArgs {
        public List<int> VerbIds = verbIds;
    }

    [Serializable, NetSerializable]
    public sealed class ExecuteVerbEvent(ClientObjectReference src, int verbId, object?[] arguments) : EntityEventArgs {
        public ClientObjectReference Src = src;
        public int VerbId = verbId;
        public object?[] Arguments = arguments;
    }

    /// <summary>
    /// Asks the server for the names of what the player can pick for an argument of a verb
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class RequestVerbChoicesEvent(int requestId, ClientObjectReference src, int verbId, object?[] arguments, string filter) : EntityEventArgs {
        public int RequestId = requestId;
        public ClientObjectReference Src = src;
        public int VerbId = verbId;

        /// <summary>The arguments before this one, which its list can depend on</summary>
        public object?[] Arguments = arguments;

        /// <summary>Only names with this in them are asked for</summary>
        public string Filter = filter;
    }

    [Serializable, NetSerializable]
    public sealed class VerbChoicesEvent(int requestId, string[]? names, bool hasMore) : EntityEventArgs {
        /// <summary>The most names the server sends. With more than this, the player is asked for a part of the name first.</summary>
        public const int MaxNames = 500;

        public int RequestId = requestId;

        /// <summary>Null if the arguments before this one aren't valid</summary>
        public string[]? Names = names;

        public bool HasMore = hasMore;
    }

    /// <summary>
    /// Tells the player that their verb didn't run, as one of the arguments wasn't valid
    /// </summary>
    [Serializable, NetSerializable]
    public sealed class InvalidVerbArgumentEvent(int verbId, string argument) : EntityEventArgs {
        public int VerbId = verbId;
        public string Argument = argument;
    }

    [Serializable, NetSerializable]
    public sealed class RegisterRepeatVerbEvent(ClientObjectReference src, int verbId) : EntityEventArgs {
        public ClientObjectReference Src = src;
        public int VerbId = verbId;
    }

    [Serializable, NetSerializable]
    public sealed class UnregisterRepeatVerbEvent(ClientObjectReference src, int verbId) : EntityEventArgs {
        public ClientObjectReference Src = src;
        public int VerbId = verbId;
    }
}

public static class VerbAccessibilityExtensions {
    /// <summary>
    /// Whether this is a "set src in ...", where the user picks one of the objects, rather than a "set src = ..."
    /// </summary>
    public static bool IsIn(this VerbSystem.VerbAccessibility accessibility) =>
        accessibility
            is VerbSystem.VerbAccessibility.InView
            or VerbSystem.VerbAccessibility.InOView
            or VerbSystem.VerbAccessibility.InRange
            or VerbSystem.VerbAccessibility.InORange
            or VerbSystem.VerbAccessibility.InWorld
            or VerbSystem.VerbAccessibility.InUsr;

    public static bool IsO(this VerbSystem.VerbAccessibility accessibility) =>
        accessibility
            is VerbSystem.VerbAccessibility.OView
            or VerbSystem.VerbAccessibility.InOView
            or VerbSystem.VerbAccessibility.ORange
            or VerbSystem.VerbAccessibility.InORange;

    public static bool IsRange(this VerbSystem.VerbAccessibility accessibility) =>
        accessibility
            is VerbSystem.VerbAccessibility.ORange
            or VerbSystem.VerbAccessibility.InORange
            or VerbSystem.VerbAccessibility.Range
            or VerbSystem.VerbAccessibility.InRange;

    public static bool IsView(this VerbSystem.VerbAccessibility accessibility) =>
        accessibility
            is VerbSystem.VerbAccessibility.OView
            or VerbSystem.VerbAccessibility.InOView
            or VerbSystem.VerbAccessibility.View
            or VerbSystem.VerbAccessibility.InView;
}
