using System.Runtime.CompilerServices;

// The editor regression harness validates internal gameplay contracts without exposing them to game callers.
[assembly: InternalsVisibleTo("Assembly-CSharp-Editor")]
