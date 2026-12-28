using System.Collections.Generic;
using _Member.tyu.Scripts.Player.Wallet;
using UnityEngine;

public class Player : MonoBehaviour, IPlayer
{
    public Wallet MyWallet { get; private set; }
    public JobHolder MyJobHolder { get; private set;}
    public StatHolder MyStatHolder { get; private set;}
    
    
    
}