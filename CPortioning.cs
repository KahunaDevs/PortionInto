using KitchenMods;
using Unity.Entities;

namespace PortionInto
{
    /// <summary>
    /// One player part-way through portioning the item in their hands onto a surface. It lives on
    /// an entity of its own, which is destroyed as soon as the player stops.
    ///
    /// The progress can't be kept on the held item, as it is for an item on a counter: the game
    /// removes unfinished processes from items that players are holding at the end of each frame.
    /// </summary>
    public struct CPortioning : IModComponent
    {
        public Entity Player;
        public Entity Item;
        public Entity Surface;
        public float Progress;
        public float Speed;
    }
}
