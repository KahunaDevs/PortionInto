using Kitchen;
using KitchenData;
using KitchenMods;
using Unity.Collections;
using Unity.Entities;
using UnityEngine;

namespace PortionInto
{
    /// <summary>
    /// Times a player holding Act on a surface with a portionable item in their hands.
    ///
    /// The game already has a transfer from a held, fully split item to whatever the player is
    /// facing, but a held item never gets split progress, so it never happens. This system
    /// counts the normal portioning time itself and, when it is up, marks the held item as split
    /// just before the game proposes transfers. The game then moves the portion, counts it off
    /// the item and plays the sound.
    /// </summary>
    [UpdateInGroup(typeof(ItemTransferSetup))]
    public class PortionOntoSurfaceSystem : GameSystemBase, IModSystem
    {
        // The process ID the game uses for splitting an item.
        private const int SplitProcess = -1;

        private EntityQuery _players;
        private EntityQuery _portioning;

        protected override void Initialise()
        {
            base.Initialise();
            _players = GetEntityQuery(typeof(CPlayer), typeof(CItemHolder));
            _portioning = GetEntityQuery(typeof(CPortioning));
            Debug.Log("[PortionInto] Loaded. Hold Act on a surface to portion the item you are holding.");
        }

        protected override void OnUpdate()
        {
            // Drop the timers of players who have left.
            using (NativeArray<Entity> states = _portioning.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity state in states)
                {
                    if (!Has<CItemHolder>(EntityManager.GetComponentData<CPortioning>(state).Player))
                    {
                        EntityManager.DestroyEntity(state);
                    }
                }
            }

            using (NativeArray<Entity> players = _players.ToEntityArray(Allocator.Temp))
            {
                foreach (Entity player in players)
                {
                    UpdatePlayer(player);
                }
            }
        }

        private void UpdatePlayer(Entity player)
        {
            // Once Act is let go, it may drop a last portion again.
            if (Has<CHoldingAfterPortion>(player) && !IsHoldingAct(player))
            {
                EntityManager.RemoveComponent<CHoldingAfterPortion>(player);
            }

            Entity state = FindState(player);

            if (!TryGetPortioning(player, out Entity item, out CSplittableItem split, out Entity surface, out bool isHeld))
            {
                // Letting go or looking away starts again, as it does on a counter.
                if (state != Entity.Null)
                {
                    EntityManager.DestroyEntity(state);
                }

                return;
            }

            CPortioning portioning = default;
            if (state != Entity.Null)
            {
                portioning = EntityManager.GetComponentData<CPortioning>(state);
            }

            if (state == Entity.Null || portioning.Item != item || portioning.Surface != surface)
            {
                // A new timer gets a new entity, so that its progress bar moves with it.
                if (state != Entity.Null)
                {
                    EntityManager.DestroyEntity(state);
                }

                state = EntityManager.CreateEntity(typeof(CPortioning));
                portioning = new CPortioning { Player = player, Item = item, Surface = surface };
            }

            // An instant portioning tool finishes the job at once, as it does on a counter.
            Entity instantTool = Entity.Null;
            if (Require(player, out CToolUser toolUser)
                && Has<CInstantProcessTool>(toolUser.CurrentTool)
                && !Has<CInstantProcessToolOnCooldown>(toolUser.CurrentTool))
            {
                instantTool = toolUser.CurrentTool;
            }

            portioning.Speed = GetSpeed(player, split);
            portioning.Progress = instantTool != Entity.Null
                ? 1f
                : Mathf.Clamp01(portioning.Progress + Time.DeltaTime * portioning.Speed);

            // The game only transfers while the button is held, not on the frame it goes down.
            if (portioning.Progress < 1f || !isHeld)
            {
                Set(state, portioning);
                return;
            }

            Set(item, new CItemUndergoingProcess
            {
                Process = SplitProcess,
                Progress = 1f,
                Actor = player
            });
            Set<CHoldingAfterPortion>(player);

            if (instantTool != Entity.Null)
            {
                // Makes the game put the tool on cooldown once the portion has moved.
                Set(surface, new CInstantlyCompleteSplit { Tool = instantTool });
            }

            EntityManager.DestroyEntity(state);
        }

        private bool IsHoldingAct(Entity player)
        {
            return Require(player, out CAttemptingInteraction attempt)
                && attempt.Type == InteractionType.Act
                && attempt.IsHeld;
        }

        private Entity FindState(Entity player)
        {
            using NativeArray<Entity> states = _portioning.ToEntityArray(Allocator.Temp);
            foreach (Entity state in states)
            {
                if (EntityManager.GetComponentData<CPortioning>(state).Player == player)
                {
                    return state;
                }
            }

            return Entity.Null;
        }

        /// <summary>
        /// Whether the player is holding Act on a surface that can take a portion of the item in
        /// their hands.
        /// </summary>
        private bool TryGetPortioning(Entity player, out Entity item, out CSplittableItem split, out Entity surface, out bool isHeld)
        {
            item = Entity.Null;
            split = default;
            surface = Entity.Null;
            isHeld = false;

            if (!Require(player, out CAttemptingInteraction attempt)
                || attempt.Type != InteractionType.Act
                || attempt.Mode != InteractionMode.Items
                || attempt.TransferOnly
                || attempt.Result == InteractionResult.Performed)
            {
                return false;
            }

            item = EntityManager.GetComponentData<CItemHolder>(player).HeldItem;
            surface = attempt.Target;
            isHeld = attempt.IsHeld;

            // Act on a burning appliance puts the fire out.
            if (item == Entity.Null
                || surface == Entity.Null
                || !Has<CAppliance>(surface)
                || Has<CIsOnFire>(surface)
                || Has<CPreventItemTransfer>(surface))
            {
                return false;
            }

            return Require(item, out split)
                && Require(item, out CItem held)
                && TryGetPortion(split, held, out CItem portion, out bool mergeOnly)
                && CanReceive(surface, portion, mergeOnly, split.RefuseSplitWith);
        }

        /// <summary>
        /// The item that one portion will be, following the game's split transfers. Some can only
        /// be merged into another item, such as a plate, and not put down on their own.
        /// </summary>
        private bool TryGetPortion(CSplittableItem split, CItem held, out CItem portion, out bool mergeOnly)
        {
            portion = default;
            mergeOnly = false;

            // Items that split by merging are served by the game without any portioning time, and
            // self-splitting ones are already a single portion.
            if (split.RemainingCount <= 0 || split.AllowMergeSplit || split.SplitAsSelf)
            {
                return false;
            }

            if (split.CopySplit)
            {
                return !split.PreventExplicitSplit
                    && split.SubItem != 0
                    && TryMakeFromComponents(split.SubItem, held.Items, out portion);
            }

            if (!split.SplitByComponents)
            {
                return !split.PreventExplicitSplit
                    && split.SubItem != 0
                    && TryMakeItem(split.SubItem, out portion);
            }

            ItemList components = default;
            foreach (int component in held.Items)
            {
                if (component != split.SplitByComponentsHolder)
                {
                    components.Add(component);
                }
            }

            if (split.SplitByComponentsWrapper != 0)
            {
                return TryMakeFromComponents(split.SplitByComponentsWrapper, components, out portion);
            }

            mergeOnly = split.PreventExplicitSplit;
            if (components.Count == 1)
            {
                return TryMakeItem(components[0], out portion);
            }

            // A loose set of ingredients has no item ID of its own.
            portion = new CItem { Items = components, IsGroup = true, Category = ItemCategory.Generic };
            return components.Count > 0;
        }

        /// <summary>A portion that is a plain item of its own.</summary>
        private bool TryMakeItem(int id, out CItem item)
        {
            item = default;
            if (!Data.TryGet(id, out Item data))
            {
                return false;
            }

            item = new CItem { ID = id, Category = data.ItemCategory, Items = new ItemList(id) };
            return true;
        }

        /// <summary>
        /// A portion that carries over components from the item it came from, as copied and wrapped
        /// portions do. A cookie, for example, keeps those of its tray. Only item groups that
        /// collapse into a single item drop them.
        /// </summary>
        private bool TryMakeFromComponents(int id, ItemList components, out CItem item)
        {
            if (!TryMakeItem(id, out item))
            {
                return false;
            }

            if (!(Data.TryGet(id, out Item data) && data is ItemGroup group && group.AutoCollapsing))
            {
                item.IsGroup = true;
                item.Items = components;
            }

            return true;
        }

        /// <summary>
        /// Follows the game's rules for putting an item on a surface, so that the progress bar only
        /// shows where the portion can actually go.
        /// </summary>
        private bool CanReceive(Entity surface, CItem portion, bool mergeOnly, int refuseMergeWith)
        {
            if (Require(surface, out CItemHolder holder))
            {
                bool refusesInsertion = Require(surface, out CItemHolderPreventTransfer prevent) && prevent.PreventInsertingInto;
                bool filtered = Require(surface, out CItemHolderFilter filter);

                if (holder.HeldItem != Entity.Null)
                {
                    if (!refusesInsertion
                        && !(filtered && filter.NoDirectInsertion)
                        && !Has<CItemHolderPreventMergeIntoHeld>(surface)
                        && CanMerge(holder.HeldItem, portion, refuseMergeWith))
                    {
                        return true;
                    }
                }
                else if (!mergeOnly
                    && !refusesInsertion
                    && !Has<CCrateInbox>(surface)
                    && Data.TryGet(portion.ID, out Item data)
                    && (filtered
                        ? !filter.NoDirectInsertion && filter.AllowCategory(data.ItemCategory)
                        : data.ItemCategory == ItemCategory.Generic)
                    && (!Require(surface, out CItemHolderOnlySpecificItem only) || only.ItemID == portion.ID))
                {
                    return true;
                }
            }

            return !mergeOnly && (CanStock(surface, portion) || CanStore(surface, portion));
        }

        private bool CanMerge(Entity target, CItem portion, int refuseMergeWith)
        {
            // An item that is itself being portioned by this button press is left alone.
            if (!Require(target, out CItem existing)
                || (refuseMergeWith != 0 && existing.ID == refuseMergeWith)
                || (Require(target, out CSplittableItem split) && split.RemainingCount > 0 && !split.AllowMergeSplit))
            {
                return false;
            }

            MergeCondition portionCondition = MergeCondition.All;
            if (Data.TryGet(portion.ID, out Item data) && data.Properties != null)
            {
                foreach (IItemProperty property in data.Properties)
                {
                    if (property is CPreventItemMerge preventMerge)
                    {
                        portionCondition = preventMerge.Condition;
                    }
                }
            }

            Require(target, out CPreventItemMerge targetCondition);
            var context = new EntityContext(EntityManager);
            return context.AttemptItemMerge(out _, portion.ID, existing.ID, portion.Items, existing.Items,
                portionCondition, targetCondition.Condition, only_test: true);
        }

        /// <summary>Prep stations and other places that keep a count of one kind of item.</summary>
        private bool CanStock(Entity surface, CItem portion)
        {
            // A provider with no maximum is an endless supply, which would swallow the portion.
            if (!Require(surface, out CItemProvider provider)
                || provider.PreventReturns
                || provider.Maximum <= 0
                || provider.Available >= provider.Maximum)
            {
                return false;
            }

            if (Require(surface, out CDynamicItemProvider dynamic) && provider.Available == 0)
            {
                // Empty, so it takes on whatever kind of item is put in first.
                return Data.TryGet(portion.ID, out Item data) && data.ItemStorageFlags.HasFlag(dynamic.StorageFlags);
            }

            return provider.ProvidedItem == portion.ID && provider.ProvidedComponents.IsEquivalent(portion.Items);
        }

        /// <summary>Appliances that hold several separate items.</summary>
        private bool CanStore(Entity surface, CItem portion)
        {
            return Has<CAcceptIntoStorage>(surface)
                && Require(surface, out CItemStorage storage)
                && RequireBuffer(surface, out DynamicBuffer<CItemStored> stored)
                && storage.Capacity > stored.Length
                && Data.TryGet(portion.ID, out Item data)
                && data.ItemCategory == ItemCategory.Generic;
        }

        /// <summary>The same rate as the game uses to split an item on a counter.</summary>
        private float GetSpeed(Entity player, CSplittableItem split)
        {
            float players = 1f;
            if (Require(player, out CToolUser toolUser)
                && Require(toolUser.CurrentTool, out CProcessTool tool)
                && tool.Process == SplitProcess)
            {
                players = tool.Factor;
            }

            if (HasStatus(RestaurantStatus.PlayersProcessFaster))
            {
                players += 0.25f;
            }

            float speed = split.SplitSpeed * players;
            if (Has<SCheatInstantProcesses>())
            {
                speed *= 10f;
            }

            return Has<SCheatNoProcesses>() ? 0f : speed;
        }
    }
}
