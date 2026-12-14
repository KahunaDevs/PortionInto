using Kitchen;
using KitchenMods;
using Unity.Entities;

namespace PortionInto
{
    /// <summary>
    /// Shows the game's own portioning progress bar over the surface. The game doesn't show one
    /// for anything a player is holding.
    /// </summary>
    public class PortioningIndicatorSystem : IndicatorManager, IModSystem
    {
        protected override ViewType ViewType => ViewType.ProgressView;

        protected override ViewMode ViewMode => ViewMode.World;

        protected override EntityQuery GetCandidateQuery()
        {
            return GetEntityQuery(typeof(CPortioning));
        }

        protected override bool ShouldHaveIndicator(Entity candidate)
        {
            return Require(candidate, out CPortioning portioning) && Has<CPosition>(portioning.Surface);
        }

        protected override Entity CreateIndicator(Entity source)
        {
            Entity indicator = base.CreateIndicator(source);
            EntityManager.AddComponent<CProgressIndicator>(indicator);
            EntityManager.AddComponent<CPosition>(indicator);
            UpdateIndicator(indicator, source);
            return indicator;
        }

        protected override void UpdateIndicator(Entity indicator, Entity source)
        {
            if (Require(source, out CPortioning portioning) && Require(portioning.Surface, out CPosition position))
            {
                base.UpdateIndicator(indicator, source);
                EntityManager.SetComponentData(indicator, new CProgressIndicator
                {
                    Process = -1,
                    Progress = portioning.Progress,
                    CurrentChange = portioning.Speed
                });
                EntityManager.SetComponentData(indicator, new CPosition(position));
            }
        }
    }
}
