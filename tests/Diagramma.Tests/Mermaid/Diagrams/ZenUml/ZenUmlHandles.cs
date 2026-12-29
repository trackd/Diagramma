using Diagramma.Mermaid.Diagrams.ZenUml;

namespace Diagramma.Tests.Mermaid.Diagrams.ZenUml;

/// <summary>What a handle may not have, as a default handle, so a test can compare it in one expression.</summary>
internal static class ZenUmlHandles {
    extension(ZenUmlStatement statement) {
        internal ZenUmlParticipant From => statement.TryGetFrom(out ZenUmlParticipant from) ? from : default;
        internal ZenUmlParticipant To => statement.TryGetTo(out ZenUmlParticipant to) ? to : default;
    }

    extension(ZenUmlParticipant participant) {
        internal ZenUmlGroup Group => participant.TryGetGroup(out ZenUmlGroup group) ? group : default;
        internal ZenUmlStatement Creation => participant.TryGetCreation(out ZenUmlStatement creation) ? creation : default;
    }

    extension(ZenUmlDiagram diagram) {
        internal ZenUmlParticipant Starter => diagram.TryGetStarter(out ZenUmlParticipant starter) ? starter : default;
    }

    extension(ZenUmlReference reference) {
        internal ZenUmlParticipant Participant => reference.TryGetParticipant(out ZenUmlParticipant participant) ? participant : default;
    }
}
