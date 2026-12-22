using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using Content.Server.Access.Systems;
using Content.Server._ft14.Holotape;
using Content.Server._ft14.PipBoy;
using Content.Server._ft14.WastelandMap;
using Content.Shared._ft14.Bunkers;
using Content.Shared._ft14.Holotape;
using Content.Shared._ft14.PipBoy;
using Content.Shared._ft14.WastelandMap;
using Content.Shared.Access.Components;
using Content.Shared.GameTicking;
using Content.Shared.StatusIcon;
using Robust.Server.GameObjects;
using Robust.Shared.ContentPack;
using Robust.Shared.Map;
using Robust.Shared.Player;
using Robust.Shared.Prototypes;
using Robust.Shared.Timing;
using Robust.Shared.Utility;

namespace Content.Server._ft14.Bunkers;

/// <summary>Computer desktop adapter reusing Pip-Boy locks, group history, direct messages, and wasteland maps.</summary>
public sealed partial class BunkerComputerSystem : EntitySystem // #Cythisiax Edited - partial (RA0049)
{
    [Dependency] private UserInterfaceSystem _ui=default!;
    [Dependency] private PipBoyNetworkSystem _network=default!;
    [Dependency] private IdCardSystem _ids=default!;
    [Dependency] private IGameTiming _time=default!;
    [Dependency] private IResourceManager _resources=default!;
    [Dependency] private IPrototypeManager _prototypes=default!;
    [Dependency] private PersonalBunkerSystem _bunkers=default!;
    [Dependency] private SharedTransformSystem _transform=default!;
    [Dependency] private WastelandMapSystem _maps=default!;
    [Dependency] private HolotapeSystem _holotapes=default!;
    // #Cythisiax Added - used to pop up computer messages on the pip-boy
    [Dependency] private PipBoyHubCartridgeSystem _pipBoyHub=default!;
    public sealed class SavedProfile
    {
        public string Description {get;set;}="";
        public string Icon {get;set;}="";
    }
    private sealed class Profile(string key,EntityUid card,uint number,string name,SavedProfile saved)
    {
        public readonly string Key=key;
        public readonly EntityUid Card=card;
        public readonly uint Number=number;
        public readonly string Name=name;
        public readonly SavedProfile Saved=saved;
        public TimeSpan LastSend=TimeSpan.FromSeconds(-60);
        public ComputerProfile View()=>new(Number,Name,Saved.Description,Saved.Icon);
    }
    private Dictionary<string,SavedProfile> _saved=new();
    private readonly Dictionary<string,Profile> _profiles=new();
    private readonly Dictionary<(EntityUid,EntityUid),uint> _selected=new();
    private readonly Dictionary<(EntityUid,EntityUid),string> _signatures=new();
    private static readonly ResPath SavePath=new("/computer_profiles.json");
    private uint _nextNumber=1_000_000;
    private uint? _publicGroup;
    private long _revision;
    private float _elapsed;

    public override void Initialize()
    {
        base.Initialize();
        try{if(_resources.UserData.Exists(SavePath))_saved=JsonSerializer.Deserialize<Dictionary<string,SavedProfile>>(_resources.UserData.ReadAllText(SavePath))??new();}
        catch(Exception ex){Log.Error("Failed to load computer profiles: "+ex.Message);}
        SubscribeLocalEvent<BunkerComputerComponent,ComputerMessage>(OnMessage);
        SubscribeLocalEvent<BunkerComputerComponent,BoundUIOpenedEvent>(OnOpen);
        SubscribeLocalEvent<RoundRestartCleanupEvent>(OnRoundCleanup);
    }
    private Profile GetProfile(EntityUid actor)
    {
        var name=Name(actor);
        var account=TryComp<ActorComponent>(actor,out var session)?session.PlayerSession.UserId.UserId.ToString("N"):"entity:"+actor;
        var key=account+":"+name;
        if(_profiles.TryGetValue(key,out var profile))return profile;
        if(!_saved.TryGetValue(key,out var saved))saved=new SavedProfile();
        var card=Spawn(); // #Cythisiax Fixed - RA0045 use EntitySystem Spawn proxy
        EnsureComp<IdCardComponent>(card);EnsureComp<PipBoyNetworkComponent>(card); // #Cythisiax Changed - was a NanoChat card
        while(_network.FindCardByNumber(_nextNumber)!=null)_nextNumber++;
        var number=_nextNumber++;_network.SetNumber(card,number);_ids.TryChangeFullName(card,name);
        profile=new Profile(key,card,number,name,saved);_profiles[key]=profile;return profile;
    }
    private uint PublicGroup()
    {
        if(_publicGroup is {} id && _network.GetGroup(id)!=null)return id;
        var group=_network.CreateGroup("Wasteland public computer channel",0);_publicGroup=group;return group;
    }
    private void OnOpen(EntityUid uid,BunkerComputerComponent comp,BoundUIOpenedEvent args)
    {
        if(args.UiKey.Equals(HolotapeUiKey.Key))Push(uid,args.Actor,true);
    }
    private void OnMessage(EntityUid uid,BunkerComputerComponent comp,ComputerMessage msg)
    {
        var security=EnsureComp<PipBoyNetworkComponent>(uid);
        if(security.IsLocked && msg.Action!=ComputerAction.Unlock && msg.Action!=ComputerAction.Refresh){Push(uid,msg.Actor,true);return;}
        var profile=GetProfile(msg.Actor);
        var text=(msg.Text??"").Trim();
        switch(msg.Action)
        {
            case ComputerAction.Unlock:_network.TryUnlock((uid,security),text);break;
            // #Cythisiax Fixed - anyone at the computer used to be able to set a password or lock it, so a visitor
            // could lock the owner out of their own computer for good. Now only the owner can
            case ComputerAction.Lock:
                if(!CanManageSecurity(uid,comp,msg.Actor,profile))return;
                _network.Lock((uid,security));break;
            case ComputerAction.SetPassword:
                if(!CanManageSecurity(uid,comp,msg.Actor,profile))return;
                if(text.Length<=32)
                {
                    _network.SetPassword((uid,security),text.Length==0?null:text);
                    comp.OwnerKey=text.Length==0?null:profile.Key;
                }
                break;
            case ComputerAction.ProfileSave:
                var iconId=msg.Icon??"";
                if(iconId.Length>0 && (!_prototypes.TryIndex<JobIconPrototype>(iconId,out var icon)||icon.Icon==null))return;
                profile.Saved.Description=text[..Math.Min(160,text.Length)];profile.Saved.Icon=iconId;
                _saved[profile.Key]=profile.Saved;
                try{_resources.UserData.WriteAllText(SavePath,JsonSerializer.Serialize(_saved));}
                catch(Exception ex){Log.Error("Failed to save computer profile: "+ex.Message);}
                break;
            case ComputerAction.SelectChat:_selected[(uid,msg.Actor)]=msg.Number;break;
            case ComputerAction.PublicSend:
            case ComputerAction.DirectSend:
                if(text.Length==0 || _time.CurTime-profile.LastSend<TimeSpan.FromSeconds(.5))return;
                profile.LastSend=_time.CurTime;text=text[..Math.Min(PipBoyDirectMessage.MaxContentLength,text.Length)];
                if(msg.Action==ComputerAction.PublicSend)
                    _network.AddGroupMessage(PublicGroup(),new PipBoyGroupMessage(_time.CurTime,text,profile.Number,Name(msg.Actor)));
                else SendDirect(uid,msg.Actor,profile,msg.Number,text);
                break;
        }
        _revision++;
        if(msg.Action is ComputerAction.Lock or ComputerAction.Unlock or ComputerAction.SetPassword)
            foreach(var actor in _ui.GetActors(uid,HolotapeUiKey.Key).ToArray())_holotapes.RefreshTerminalState(uid,actor);
        RefreshOpen();
    }
    // #Cythisiax Added - the room owner can always manage it. Otherwise only whoever set the password can,
    // and if no password is set yet anyone can claim it by setting one
    private bool CanManageSecurity(EntityUid uid,BunkerComputerComponent comp,EntityUid actor,Profile profile)
    {
        if(_bunkers.IsRoomOwner(uid,actor))return true;
        return comp.OwnerKey==null || comp.OwnerKey==profile.Key;
    }
    private void SendDirect(EntityUid computer,EntityUid actor,Profile source,uint number,string text)
    {
        var target=_network.FindCardByNumber(number);if(target==null||number==source.Number)return;
        // #Cythisiax Changed - the direct message log now lives on PipBoyNetworkComponent, both sides keep a copy
        if(!_network.SendDirectMessage(source.Number,number,text))return;
        // #Cythisiax Fixed - computer messages never popped up on the pip-boy, now they buzz it and show the pop-up like pip-boy messages do
        var body=text.Length<=64?text:text[..64]+" [...]";
        _pipBoyHub.NotifyCardHolder(target.Value,Loc.GetString("pipboy-notif-message-title",("sender",source.Name)),body);
        _selected[(computer,actor)]=number;
    }
    public ComputerDesktopState BuildState(EntityUid uid,EntityUid actor)
    {
        var profile=GetProfile(actor);var security=EnsureComp<PipBoyNetworkComponent>(uid);
        var state=new ComputerDesktopState{Locked=security.IsLocked,HasPassword=security.Password!=null,Own=profile.View()};
        if(state.Locked)return state;
        state.PublicMessages=_network.GetGroup(PublicGroup())!.Messages.ToList();
        state.Profiles=_profiles.Values.Select(p=>p.View()).ToList();
        state.Directory=_network.GetDirectory(profile.Number);
        foreach(var item in _profiles.Values.Where(p=>p.Number!=profile.Number))state.Directory.Add(new PipBoyDirectoryEntry(item.Number,item.Name));
        state.SelectedChat=_selected.GetValueOrDefault((uid,actor));
        if(state.SelectedChat!=0)state.DirectMessages=_network.GetMessagesWith(profile.Card,state.SelectedChat).TakeLast(200).Select(m=>new ComputerDirectMessage(m.Timestamp,m.Content,m.Outgoing?profile.Number:m.PeerNumber)).ToList(); // #Cythisiax Changed - built from the Pip-Boy direct message log
        var coordinates=_bunkers.GetExteriorCoordinates(uid);
        var outside=_transform.ToMapCoordinates(coordinates);
        state.Map=_maps.BuildState(new WastelandMapComponent(),outside.MapId);
        return state;
    }
    private void Push(EntityUid uid,EntityUid actor,bool force=false)
    {
        if(!Exists(actor))return;
        var profile=GetProfile(actor);
        var signature=_revision+":"+(_network.GetLastMessageTime(profile.Card)?.Ticks??0)+":"+BunkerComputerSecurity.IsLocked(EntityManager,uid);
        if(!force&&_signatures.GetValueOrDefault((uid,actor))==signature)return;
        _signatures[(uid,actor)]=signature;
        // Personal messages are never placed in the terminal's shared/broadcast UI state.
        _ui.ServerSendUiMessage(uid,HolotapeUiKey.Key,new ComputerDesktopUpdate(BuildState(uid,actor)),actor);
    }
    private void RefreshOpen()
    {
        var query=EntityQueryEnumerator<BunkerComputerComponent>();
        while(query.MoveNext(out var uid,out _))foreach(var actor in _ui.GetActors(uid,HolotapeUiKey.Key).ToArray())Push(uid,actor);
    }
    public override void Update(float frameTime)
    {
        _elapsed+=frameTime;if(_elapsed<2)return;_elapsed=0;RefreshOpen();
    }
    private void OnRoundCleanup(RoundRestartCleanupEvent args)
    {
        if(_publicGroup is {} group)_network.RemoveGroup(group);_publicGroup=null;
        foreach(var profile in _profiles.Values)if(Exists(profile.Card))QueueDel(profile.Card);
        _profiles.Clear();_selected.Clear();_signatures.Clear();_nextNumber=1_000_000;_revision++;
    }
}
