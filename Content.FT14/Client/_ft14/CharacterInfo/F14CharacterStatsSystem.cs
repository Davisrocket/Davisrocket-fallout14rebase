using Content.Client.CharacterInfo;
using Content.Shared._ft14.PlayerData.Components;
using Content.Shared._ft14.Special;
using Content.Shared._ft14.Special.Components;
using Robust.Client.UserInterface.Controls;

namespace Content.Client._ft14.CharacterInfo;

/// <summary>
/// Adds SPECIAL and the lifetime statistics to the character window. Both are read from the networked components.
/// </summary>
public sealed partial class F14CharacterStatsSystem : EntitySystem
{
    [Dependency] private SharedSpecialSystem _special = default!;

    public override void Initialize()
    {
        base.Initialize();

        SubscribeLocalEvent<CharacterInfoSystem.GetCharacterInfoControlsEvent>(OnGetCharacterInfoControls);
    }

    private void OnGetCharacterInfoControls(ref CharacterInfoSystem.GetCharacterInfoControlsEvent ev)
    {
        if (TryComp<SpecialComponent>(ev.Entity, out var special))
        {
            var box = MakeSection("character-info-special-label");
            foreach (var stat in SpecialStats.All)
            {
                var key = $"special-component-examine-character-{stat.ToString().ToLowerInvariant()}";
                box.AddChild(new Label
                {
                    Text = Loc.GetString(key,
                        ("base", _special.GetBase(ev.Entity, stat, special)),
                        ("modifier", _special.GetModifier(ev.Entity, stat, special)),
                        ("total", _special.GetEffective(ev.Entity, stat, special))),
                });
            }

            ev.Controls.Add(box);
        }

        if (TryComp<PersistentPlayerDataComponent>(ev.Entity, out var data))
        {
            var box = MakeSection("character-info-stats-label");
            box.AddChild(new Label
            {
                Text = Loc.GetString("f14-character-info-stats",
                    ("kills", data.MobKills),
                    ("deaths", data.Deaths),
                    ("rounds", data.RoundsPlayed)),
            });
            ev.Controls.Add(box);
        }
    }

    private BoxContainer MakeSection(string title)
    {
        var box = new BoxContainer { Orientation = BoxContainer.LayoutOrientation.Vertical };
        box.AddChild(new Label
        {
            Text = Loc.GetString(title),
            HorizontalAlignment = Robust.Client.UserInterface.Control.HAlignment.Center,
            Margin = new Thickness(0, 6, 0, 0),
        });
        return box;
    }
}
