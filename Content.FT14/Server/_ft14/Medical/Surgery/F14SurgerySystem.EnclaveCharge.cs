// #Cythisiax Added - cutting the Enclave's brain stem charge out, reworked from the fork's EnclaveMicroBombSystem
// (Content.Server/_Misfits/Enclave). AGPL-3.0, see Content.FT14/LICENSE-AGPLv3.txt.
using Content.Server._ft14.Enclave;
using Content.Shared.Damage;
using Content.Shared.Damage.Prototypes;
using Robust.Shared.Prototypes;

namespace Content.Server._ft14.Medical.Surgery;

public sealed partial class F14SurgerySystem
{
    [Dependency] private EnclaveMicroBombSystem _microBomb = default!;

    private static readonly ProtoId<DamageTypePrototype> ChargeDamageType = "Cellular";
    private const int ChargeDamage = 35;

    private void RemoveEnclaveCharge(EntityUid user, EntityUid body)
    {
        if (!_microBomb.TryRemoveCharge(body))
            return;

        var damage = new DamageSpecifier(_proto.Index(ChargeDamageType), ChargeDamage);
        _damageable.TryChangeDamage(body, damage, ignoreResistances: true, origin: user);
        _popup.PopupEntity(Loc.GetString("enclave-charge-surgery-removed"), body, user);
    }
}
