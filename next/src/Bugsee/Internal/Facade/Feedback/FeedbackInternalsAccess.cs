using System.Runtime.CompilerServices;

// The separate Bugsee.Feedback package registers its native extension with the internal IFeedbackExtension / FeedbackHub and raises the
// public BugseeFeedback.MessageSent event through them. The grant is declared here (a file P6 owns) and not in Bugsee.csproj (G0 owns it);
// docs/facade/p6-ui-requests.md asks G0 to move it next to the other InternalsVisibleTo items.
[assembly: InternalsVisibleTo("Bugsee.Feedback")]
