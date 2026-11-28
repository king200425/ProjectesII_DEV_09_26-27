using UnityEngine;

public class CollapseBridge : MonoBehaviour
{
    public CollapseTile[] tiles;
    [Min(0.02f)] public float tileInterval = 0.25f;

    private bool activated;
    private bool playerInside;

    void OnTriggerEnter2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() == null)
            return;

        playerInside = true;
    }

    void OnTriggerStay2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() == null)
            return;

        playerInside = true;
    }

    public void NotifyPlayerOnTile()
    {
        TryActivate();
    }

    void OnTriggerExit2D(Collider2D other)
    {
        if (other.GetComponentInParent<PlayerHealth>() == null)
            return;

        playerInside = false;
        if (activated && AllTilesReady())
            activated = false;
    }

    void Update()
    {
        if (activated && !playerInside && AllTilesReady())
            activated = false;
    }

    void TryActivate()
    {
        if (activated || !AllTilesReady())
            return;

        activated = true;

        for (int i = 0; i < tiles.Length; i++)
        {
            if (tiles[i] != null)
                tiles[i].ActivateWithDelay(i * tileInterval);
        }
    }

    bool AllTilesReady()
    {
        if (tiles == null)
            return true;

        foreach (CollapseTile tile in tiles)
        {
            if (tile != null && !tile.IsReady)
                return false;
        }

        return true;
    }
}
