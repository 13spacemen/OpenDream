namespace OpenDreamRuntime.Objects.Types;

public sealed class DreamObjectSound : DreamObject {
    public ushort Channel, Volume;
    public float Offset;
    public byte Repeat { get; set => field = Math.Clamp(value, (byte)0, (byte)2); }
    public DreamValue File;

    // Until they're set, these read as null, as in BYOND
    private bool _channelIsNull, _offsetIsNull, _repeatIsNull;

    public DreamObjectSound(DreamObjectDefinition objectDefinition) : base(objectDefinition) {
        if (objectDefinition.TryGetVariable("channel", out var channel)) {
            _channelIsNull = channel.IsNull;
            channel.TryGetValueAsInteger(out var channelValue);
            Channel = (ushort)channelValue;
        }

        if (objectDefinition.TryGetVariable("volume", out var volume)) {
            volume.TryGetValueAsInteger(out var volumeValue);
            Volume = (ushort)volumeValue;
        }

        if (objectDefinition.TryGetVariable("offset", out var offset)) {
            _offsetIsNull = offset.IsNull;
            offset.TryGetValueAsFloat(out Offset);
        }

        if (objectDefinition.TryGetVariable("repeat", out var repeat)) {
            _repeatIsNull = repeat.IsNull;
            Repeat = (byte)repeat.UnsafeGetValueAsFloat();
        }

        objectDefinition.TryGetVariable("file", out File);
    }

    protected override bool TryGetVar(string varName, out DreamValue value) {
        switch (varName) {
            case "channel": value = _channelIsNull ? DreamValue.Null : new(Channel); return true;
            case "volume": value = new(Volume); return true;
            case "offset": value = _offsetIsNull ? DreamValue.Null : new(Offset); return true;
            case "repeat": value = _repeatIsNull ? DreamValue.Null : new(Repeat); return true;
            case "file": File.IncRef(); value = File; return true;
            default: return base.TryGetVar(varName, out value);
        }
    }

    protected override void SetVar(string varName, DreamValue value) {
        switch (varName) {
            case "channel":
                _channelIsNull = value.IsNull;
                Channel = (ushort)value.UnsafeGetValueAsFloat();
                break;
            case "volume": Volume = (ushort)value.UnsafeGetValueAsFloat(); break;
            case "offset":
                _offsetIsNull = value.IsNull;
                Offset = value.UnsafeGetValueAsFloat();
                break;
            case "repeat":
                _repeatIsNull = value.IsNull;
                Repeat = (byte)value.UnsafeGetValueAsFloat();
                break;
            case "file":
                value.IncRef();
                File.DecRef();
                File = value;
                break;
            default: base.SetVar(varName, value); break;
        }
    }
}
