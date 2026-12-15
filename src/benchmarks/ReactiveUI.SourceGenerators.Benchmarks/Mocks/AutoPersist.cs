using System.Runtime.Serialization;
using ReactiveUI.Reactive;
using ReactiveUI.SourceGenerators;

namespace Mocks.AutoPersist__N__;

[DataContract]
[AutoPersist]
public partial class SettingsState : ReactiveObject
{
    [DataMember]
    public string Title { get; set; } = string.Empty;

    [DataMember]
    public int Volume { get; set; }

    [DataMember]
    public bool DarkMode { get; set; }

    public int Ephemeral { get; set; }
}

[DataContract]
[AutoPersist]
public partial class SessionState : ReactiveObject
{
    [DataMember]
    public string User { get; set; } = string.Empty;

    [DataMember]
    public long LastSeen { get; set; }
}
