using OpenDreamRuntime.Procs;
using OpenDreamRuntime.Procs.Native;
using BlendType = OpenDreamRuntime.Objects.DreamIconOperationBlend.BlendType;

namespace OpenDreamRuntime.Objects.Types;

public sealed class DreamObjectIcon : DreamObject {
    public DreamIcon Icon;

    public DreamObjectIcon(DreamObjectDefinition objectDefinition) : base(objectDefinition) {
        Icon = new(DreamManager, DreamResourceManager);
    }

    public override void Initialize(DreamProcArguments args) {
        base.Initialize(args);

        // TODO confirm BYOND behavior of invalid args for icon, dir, and frame
        DreamValue icon = args.GetArgument(0);
        DreamValue state = args.GetArgument(1);
        DreamValue dir = args.GetArgument(2);
        DreamValue frame = args.GetArgument(3);
        DreamValue moving = args.GetArgument(4);

        if (!icon.IsNull) {
            if (icon.TryGetValueAsDreamObject<DreamObjectIcon>(out var iconObj)) {
                // Copy directly only when no constructor selectors were supplied; otherwise filter the source DMI.
                if (state.IsNull && dir.IsNull && frame.IsNull && moving.IsNull) {
                    Icon.CopyFrom(iconObj.Icon);
                } else {
                    Icon.InsertStates(iconObj.Icon.GenerateDMI(), state, dir, frame);
                }
            } else {
                if (!DreamResourceManager.TryLoadIcon(icon, out var iconRsc))
                    throw new DMException($"Cannot create an icon from {icon}");

                Icon.InsertStates(iconRsc, state, dir, frame);
            }
        }
    }

    protected override bool TryGetVar(string varName, out DreamValue value) {
        switch (varName) {
            case "icon":
                // TODO: Figure out what this gives you (whatever ref ID 0xC is)
                value = DreamValue.Null;
                return true;
            default:
                return base.TryGetVar(varName, out value);
        }
    }

    protected override void SetVar(string varName, DreamValue value) {
        switch (varName) {
            case "icon":
                break;
            default:
                base.SetVar(varName, value);
                break;
        }
    }

    public DreamObjectIcon Clone() {
        var newIcon = new DreamObjectIcon(ObjectDefinition) {
            Icon = Icon //TODO: actually clone the icon
        };

        return newIcon;
    }

    public void Turn(DreamValue angle) {
        if(Icon.Width != Icon.Height)
            return;

        if (!angle.TryGetValueAsFloat(out var degrees) || degrees == 0)
            return;

        Icon.ApplyOperation(new DreamIconOperationTurn(degrees));
    }

    #region Operators

    // The operators are short for Blend(). As in BYOND, "a - b" makes a new icon of the same type, and "a -= b" changes this one,
    // also for other vars that hold it. BYOND ignores operator procs of /icon subtypes.

    /// <summary>
    /// Do what <c>icon + value</c>, <c>icon * value</c> and such do to an icon
    /// </summary>
    /// <param name="icon">The icon to change. Stays as it is if this throws.</param>
    /// <param name="type">The operator's kind of blending</param>
    /// <param name="value">A color, an icon file or an /icon. Multiplying also takes a number.</param>
    public static void ApplyOperator(DreamIcon icon, BlendType type, DreamValue value) {
        if (type == BlendType.Multiply && value.TryGetValueAsFloat(out var intensity)) {
            if (intensity >= 0) // BYOND does nothing with a negative one, as in SetIntensity()
                icon.ApplyOperation(new DreamIconOperationSetIntensity(intensity, intensity, intensity));

            return;
        }

        DreamProcNativeIcon.Blend(icon, value, type, 1, 1); // Lined up, as Blend() is by default
    }

    /// <summary>
    /// Get the number to multiply by for <c>icon / value</c>
    /// </summary>
    public static DreamValue GetDivisor(DreamValue value) {
        if (!value.TryGetValueAsFloat(out var divisor))
            throw new DMException($"An icon can't be divided by {value}");
        if (divisor == 0)
            throw new DMException("Division by zero");

        return new DreamValue(1 / divisor);
    }

    private DreamValue Blended(BlendType type, DreamValue value) {
        var icon = new DreamIcon(DreamManager, DreamResourceManager);

        icon.CopyFrom(Icon);
        ApplyOperator(icon, type, value);
        return new DreamValue(new DreamObjectIcon(ObjectDefinition) { Icon = icon });
    }

    private DreamValue Blend(BlendType type, DreamValue value) {
        ApplyOperator(Icon, type, value);
        IncRef();
        return new DreamValue(this);
    }

    public override DreamValue OperatorAdd(DreamValue b, DMProcState state) => Blended(BlendType.Add, b);
    public override DreamValue OperatorAppend(DreamValue b) => Blend(BlendType.Add, b);
    public override DreamValue OperatorSubtract(DreamValue b, DMProcState state) => Blended(BlendType.Subtract, b);
    public override DreamValue OperatorRemove(DreamValue b) => Blend(BlendType.Subtract, b);
    public override DreamValue OperatorMultiply(DreamValue b, DMProcState state) => Blended(BlendType.Multiply, b);
    public override DreamValue OperatorMultiplyRef(DreamValue b, DMProcState state) => Blend(BlendType.Multiply, b);
    public override DreamValue OperatorDivide(DreamValue b, DMProcState state) => Blended(BlendType.Multiply, GetDivisor(b));
    public override DreamValue OperatorDivideRef(DreamValue b, DMProcState state) => Blend(BlendType.Multiply, GetDivisor(b));
    public override DreamValue OperatorOr(DreamValue b, DMProcState state) => Blended(BlendType.Or, b);
    public override DreamValue OperatorCombine(DreamValue b, DMProcState state) => Blend(BlendType.Or, b);
    public override DreamValue OperatorAnd(DreamValue b, DMProcState state) => Blended(BlendType.And, b);
    public override DreamValue OperatorMask(DreamValue b, DMProcState state) => Blend(BlendType.And, b);

    #endregion Operators
}
