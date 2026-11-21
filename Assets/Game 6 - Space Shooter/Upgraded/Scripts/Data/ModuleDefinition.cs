using System.Collections.Generic;
using UnityEngine;

namespace SpaceShooter
{
    public enum ModuleBehaviour { None, WingmanDrone, SideCannons, Deflector, Overcharger }

    /// <summary>A detachable ship module: bought once in the hangar, equipped into one of the loadout slots.</summary>
    [CreateAssetMenu(menuName = "Space Shooter/Module")]
    public class ModuleDefinition : ScriptableObject
    {
        public string id = "module";
        public string displayName = "Module";
        [TextArea] public string description = "";
        public Sprite icon;
        [Min(0)] public int cost = 300;
        public List<StatModifier> modifiers = new List<StatModifier>();
        public ModuleBehaviour behaviour = ModuleBehaviour.None;
    }
}
