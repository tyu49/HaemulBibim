using Unity.Netcode;

namespace HaemulBibim.Board
{
    /// <summary>백화점. 기획표의 가격으로 아이템을 사고, 가진 아이템을 되판다.</summary>
    public sealed class BoardShop : BoardFacility
    {
        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void BuyRpc(BoardItemType type, RpcParams rpc = default)
        {
            if (!IsVisitor(rpc) || (int)type >= items.Catalog.Count) return;
            int price = items.Catalog[type].price;
            if (status.GetMoney(Visitor) < price || !items.TryAdd(Visitor, type)) return;
            status.Transfer(Visitor, -price);
            TransactionSoundRpc();
        }

        [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
        public void SellRpc(int slot, BoardItemType expected, RpcParams rpc = default)
        {
            if (!IsVisitor(rpc)) return;
            var bag = items.Peek(Visitor);
            if ((uint)slot >= (uint)bag.Count || bag[slot] != expected) return;
            items.RemoveAt(Visitor, slot);
            status.Transfer(Visitor, items.Catalog.SellPrice(expected));
            TransactionSoundRpc();
        }
    }
}
