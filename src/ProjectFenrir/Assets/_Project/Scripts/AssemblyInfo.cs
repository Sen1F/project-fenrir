using System.Runtime.CompilerServices;

// The automated playthrough reads a few internals (where saves go, the running duel) so that the
// game needs no behaviour of its own for tests.
[assembly: InternalsVisibleTo("Fenrir.Tests.PlayMode")]
