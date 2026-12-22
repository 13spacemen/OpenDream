using System.Collections.Generic;
using JetBrains.Annotations;
using Lidgren.Network;
using Robust.Shared.GameObjects;
using Robust.Shared.Network;
using Robust.Shared.Serialization;

namespace OpenDreamShared.Network.Messages {
    public sealed class MsgUpdateStatPanels : NetMessage {
        public override MsgGroups MsgGroup => MsgGroups.EntityEvent;

        /// <summary>
        /// A line of a panel
        /// </summary>
        /// <param name="AtomRef">If it has an atom, its ref to click it with</param>
        /// <param name="AppearanceId">The ID of the atom's appearance to show its icon with, or 0 if it has none that the player can see</param>
        /// <param name="Suffix">The atom's suffix, in a column of its own</param>
        /// <param name="Target">The atom's entity to list its verbs with, unless it's a turf or an area</param>
        public readonly record struct Line(string Name, string Value, string? AtomRef = null, uint AppearanceId = 0, string Suffix = "", NetEntity Target = default);

        /// <summary>
        /// Each panel's lines
        /// </summary>
        public readonly Dictionary<string, List<Line>> StatPanels;

        public MsgUpdateStatPanels(Dictionary<string, List<Line>> statPanels) {
            StatPanels = statPanels;
        }

        [UsedImplicitly]
        public MsgUpdateStatPanels() {
            StatPanels = new();
        }

        public override void ReadFromBuffer(NetIncomingMessage buffer, IRobustSerializer serializer) {
            var countTabs = buffer.ReadVariableInt32();
            StatPanels.EnsureCapacity(countTabs);

            for (var i = 0; i < countTabs; i++) {
                var title = buffer.ReadString();
                var countLines = buffer.ReadVariableInt32();
                var lines = new List<Line>(countLines);

                for (var l = 0; l < countLines; l++) {
                    var name = buffer.ReadString();
                    var value = buffer.ReadString();

                    if (buffer.ReadBoolean())
                        lines.Add(new(name, value, buffer.ReadString(), buffer.ReadVariableUInt32(), buffer.ReadString(), buffer.ReadNetEntity()));
                    else
                        lines.Add(new(name, value));
                }

                StatPanels.Add(title, lines);
            }
        }

        public override void WriteToBuffer(NetOutgoingMessage buffer, IRobustSerializer serializer) {
            buffer.WriteVariableInt32(StatPanels.Count);
            foreach (var (title, lines) in StatPanels) {
                buffer.Write(title);
                buffer.WriteVariableInt32(lines.Count);

                foreach (var line in lines) {
                    buffer.Write(line.Name);
                    buffer.Write(line.Value);

                    buffer.Write(line.AtomRef != null);
                    if (line.AtomRef != null) {
                        buffer.Write(line.AtomRef);
                        buffer.WriteVariableUInt32(line.AppearanceId);
                        buffer.Write(line.Suffix);
                        buffer.Write(line.Target);
                    }
                }
            }
        }
    }
}
