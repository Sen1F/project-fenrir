using Fenrir.Config;
using Fenrir.Save;

namespace Fenrir.Awakening
{
    public class ElementSeedService
    {
        public Element GetSlotElement(int slotIndex)
        {
            var seed = KeychainBridge.GetOrCreateSeed(slotIndex);
            return ElementDistribution.Derive(seed);
        }

        /// <summary>
        /// The slot's reroll lives in the Keychain beside its seed, not in the save, so deleting
        /// the save or reinstalling the app does not give it back (AWAKENING_SYSTEM.md, reroll rules).
        /// </summary>
        public bool IsRerollUsed(int slotIndex) => KeychainBridge.IsRerollUsed(slotIndex);

        /// <summary>
        /// Spends the slot's reroll and rolls a new element, excluding the current one.
        /// The flag is written before the roll, so quitting before the save cannot restore it.
        /// Reroll still uses the full distribution — the player may land on
        /// the same tier (just not the identical element).
        /// </summary>
        public Element Reroll(int slotIndex, Element current)
        {
            KeychainBridge.MarkRerollUsed(slotIndex);

            Element result;
            int attempts = 0;
            do
            {
                result = ElementDistribution.Derive(System.Guid.NewGuid());
                attempts++;
            }
            while (result == current && attempts < 20);

            return result;
        }
    }
}
