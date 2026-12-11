namespace BGJ26.Bench
{
    /// <summary>Anything the player's hand can pick up and put down on the bench.</summary>
    public interface IBenchGrabbable
    {
        void OnGrabbed();
        void OnReleased();
    }
}
