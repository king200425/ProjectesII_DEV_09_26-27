using UnityEngine;

public class CollapseBridge : MonoBehaviour
{
    public CollapseTile[] tiles;
    [Min(0.02f)] public float tileInterval = 0.25f;
    [Min(0), Tooltip("Zero-based index. Earlier tiles are safe until this tile is stepped on.")]
    public int triggerTileIndex;
    public bool resetOnPlayerRespawn;

    public bool IsActivated => activated;

    private bool activated;
    private bool playerInside;

    void OnEnable() => PlayerHealth.Respawned += OnPlayerRespawned;
    void OnDisable() => PlayerHealth.Respawned -= OnPlayerRespawned;

    void OnPlayerRespawned(PlayerHealth player)
    {
        if (resetOnPlayerRespawn) RestoreBridge();
    }

    public void RestoreBridge()
    {
        activated = false;
        playerInside = false;
        if (tiles == null) return;
        foreach (var tile in tiles)
            if (tile != null) tile.RestoreTile();
    }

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
        if (triggerTileIndex == 0) TryActivate();
    }

    public void NotifyPlayerOnTile(CollapseTile tile)
    {
        if (tiles == null) return;
        int index = System.Array.IndexOf(tiles, tile);
        if (index >= triggerTileIndex) TryActivate();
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
