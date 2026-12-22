using System;
using System.Collections.Generic;
using Content.Shared._ft14.PipBoy;
using Content.Shared._ft14.WastelandMap;
using Robust.Shared.Serialization;
namespace Content.Shared._ft14.Bunkers;
[Serializable,NetSerializable]
public enum ComputerAction:byte {Refresh,PublicSend,DirectSend,SelectChat,ProfileSave,SetPassword,Unlock,Lock}
[Serializable,NetSerializable]
public sealed class ComputerMessage(ComputerAction action,string text="",uint number=0,string icon="") : BoundUserInterfaceMessage
{
    public readonly ComputerAction Action=action;
    public readonly string Text=text;
    public readonly uint Number=number;
    public readonly string Icon=icon;
}
[Serializable,NetSerializable]
public sealed record ComputerProfile(uint Number,string Name,string Description,string Icon);
// #Cythisiax Added - replaces the DeltaV NanoChatMessage the desktop used for direct messages. Same Content and SenderId
// members, so the client chat view reads it the same way. Built from the Pip-Boy direct message log on the server.
[Serializable,NetSerializable]
public sealed record ComputerDirectMessage(TimeSpan Timestamp,string Content,uint SenderId);
[Serializable,NetSerializable]
public sealed class ComputerDesktopState
{
    public bool Locked;
    public bool HasPassword;
    public ComputerProfile Own=new(0,"","","");
    public List<ComputerProfile> Profiles=new();
    public List<PipBoyGroupMessage> PublicMessages=new();
    public List<PipBoyDirectoryEntry> Directory=new();
    public List<ComputerDirectMessage> DirectMessages=new(); // #Cythisiax Changed - was List<NanoChatMessage>
    public uint SelectedChat;
    public WastelandMapBoundUserInterfaceState? Map;
}
[Serializable,NetSerializable]
public sealed class ComputerDesktopUpdate(ComputerDesktopState state) : BoundUserInterfaceMessage
{
    public readonly ComputerDesktopState State=state;
}
