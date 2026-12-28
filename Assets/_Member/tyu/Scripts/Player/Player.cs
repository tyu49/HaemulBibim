using System.Collections.Generic;
using _Member.tyu.Scripts.Player.Wallet;
using UnityEngine;

public class Player : MonoBehaviour, IPlayer
{
    public Wallet MyWallet { get; private set; }
    public JobHolder MyJobHolder { get; private set; }
    public StatHolder MyStatHolder { get; private set; }

    private void Awake()
    {
        EnsureComponents();
    }

    public void EnsureComponents()
    {
        if (MyWallet == null)
            MyWallet = new Wallet();

        if (MyJobHolder == null)
            MyJobHolder = new JobHolder();

        if (MyStatHolder == null)
            MyStatHolder = new StatHolder();
    }

    public void InitializeMoney(int startingMoney)
    {
        EnsureComponents();
        MyWallet.Money = startingMoney;
    }
}
