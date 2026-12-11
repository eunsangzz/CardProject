public interface ICommand
{
    void Execute();
    void Undo();
#if UNITY_EDITOR
    string DebugName { get; }
#endif
}
