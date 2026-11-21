using UnityEditor;
using UnityEditor.Compilation;
using UnityEngine;

namespace SpaceShooter.EditorTools
{
    /// <summary>
    /// The run builds its state in code (stats, pools, UI), which Unity's in-play-mode hot reload cannot restore.
    /// If scripts start compiling while playing, exit Play mode cleanly instead of continuing with broken state.
    /// (Equivalent to Preferences > General > Script Changes While Playing > Stop Playing And Recompile.)
    /// </summary>
    [InitializeOnLoad]
    public static class StopPlayOnRecompile
    {
        static StopPlayOnRecompile()
        {
            CompilationPipeline.compilationStarted += _ =>
            {
                if (!EditorApplication.isPlaying) return;
                Debug.Log("[SpaceShooter] Scripts changed during Play mode - stopping play. Press Play again.");
                EditorApplication.isPlaying = false;
            };
        }
    }
}
