namespace SwipeClean.Levels
{
    public sealed class PrototypeLevel
    {
        public static readonly PrototypeLevel Fingerprint = new PrototypeLevel("level_01", "第 1 关 · 擦亮玻璃",
            "滑动手指擦掉指纹", 0.85f, 0.90f);
        public static readonly PrototypeLevel Dust = new PrototypeLevel("level_02", "第 2 关 · 满屏薄灰",
            "拖动干布擦灰，或按住气吹把灰尘吹出边缘", 0.87f, 0.92f);

        public string Id { get; }
        public string Title { get; }
        public string Hint { get; }
        public float InspectThreshold { get; }
        public float CompletionThreshold { get; }

        private PrototypeLevel(string id, string title, string hint, float inspectThreshold, float completionThreshold)
        {
            Id = id;
            Title = title;
            Hint = hint;
            InspectThreshold = inspectThreshold;
            CompletionThreshold = completionThreshold;
        }

        public ObjectiveEvaluator CreateObjective() => new ObjectiveEvaluator(InspectThreshold, CompletionThreshold);
    }
}
