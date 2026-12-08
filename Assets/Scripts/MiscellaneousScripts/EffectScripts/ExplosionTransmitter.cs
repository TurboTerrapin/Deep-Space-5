/*
    ExplosionTransmitter.cs
    - Just used to separate Explosion.cs from NetworkBehaviour so you can have explosions on non-network objects
    Contributor(s): Jake Schott
    Last Updated: 12/6/2026
*/

using Unity.Netcode;
using UnityEngine;

public class ExplosionTransmitter : NetworkBehaviour
{

    [Rpc(SendTo.Everyone)]
    public void transmitExplosionRPC(float ed)
    {
        GetComponent<Explosion>().explode(ed);
    }

    [Rpc(SendTo.Everyone)]
    public void transmitExplosionRPC(float s, float ed)
    {
        GetComponent<Explosion>().explode(s, ed);
    }

    [Rpc(SendTo.Everyone)]
    public void transmitExplosionRPC(float s, float ed, Color c)
    {
        GetComponent<Explosion>().explode(s, ed, c);
    }

    [Rpc(SendTo.Everyone)]
    public void transmitExplosionRPC(float s, float ed, Color b, Color a)
    {
        GetComponent<Explosion>().explode(s, ed, b, a);
    }
}
