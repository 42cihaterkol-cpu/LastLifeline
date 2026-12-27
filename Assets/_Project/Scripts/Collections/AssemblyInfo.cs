using System.Runtime.CompilerServices;

// Katman: Game.Collections. Test assembly'sinin internal test kancalarına
// (örn. ArrayStack<T>.GetRawSlot) erişmesine izin verir.
[assembly: InternalsVisibleTo("Game.Tests.EditMode")]
