using _Member.tyu.Scripts.Player.Wallet;

public interface IPlayer
{
    Wallet MyWallet { get; }
    JobHolder MyJobHolder { get; }
    StatHolder MyStatHolder { get; }
}