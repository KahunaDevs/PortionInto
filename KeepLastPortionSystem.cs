using Kitchen;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;

namespace PortionInto
{
    /// <summary>
    /// Keeps the last portion in the player's hands.
    ///
    /// Taking the second-to-last slice of a pizza turns what is left into a single slice that the
    /// game puts down whenever Act is held. Act is still held from portioning at that moment, so
    /// the last slice would follow the other one straight away. This cancels that transfer until
    /// the player lets go.
    /// </summary>
    [UpdateInGroup(typeof(ItemTransferEarlyPrune))]
    public class KeepLastPortionSystem : GameSystemBase, IModSystem
    {
        private EntityQuery _proposals;

        protected override void Initialise()
        {
            base.Initialise();
            _proposals = GetEntityQuery(typeof(CItemTransferProposal), typeof(CInteractionTransferProposal));
        }

        protected override void OnUpdate()
        {
            using NativeArray<Entity> proposals = _proposals.ToEntityArray(Allocator.Temp);
            foreach (Entity entity in proposals)
            {
                Entity player = EntityManager.GetComponentData<CInteractionTransferProposal>(entity).Interactor;
                CItemTransferProposal proposal = EntityManager.GetComponentData<CItemTransferProposal>(entity);
                if (proposal.Source == player
                    && Has<CHoldingAfterPortion>(player)
                    && Require(proposal.Item, out CSplittableItem split)
                    && split.SplitAsSelf)
                {
                    proposal.Status = ItemTransferStatus.Pruned;
                    proposal.PrunedBy = this;
                    Set(entity, proposal);
                }
            }
        }
    }
}
