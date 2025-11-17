public interface ICombatEvent {
    string Id { get; }
    void Arm(HazardEventDef def, BattleContext ctx);
    void Tick(int currentTurn);
    void Disarm();
}
