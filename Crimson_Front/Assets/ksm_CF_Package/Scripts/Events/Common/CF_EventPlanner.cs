using System;
using System.Collections.Generic;

public static class CF_EventPlanner {
    public static IEnumerable<HazardEventDef> Build(int seed, CF_MapProfile map) {
        var rng = new Random(seed);
        if (map != null && map.preconfiguredEvents != null) {
            foreach (var def in map.preconfiguredEvents) yield return def;
        }
        // TODO: seed 기반 절차 배치(추후)
    }
}
