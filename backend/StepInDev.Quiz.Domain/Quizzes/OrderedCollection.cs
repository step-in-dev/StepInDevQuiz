namespace StepInDev.Quiz.Domain.Quizzes;

internal static class OrderedCollection
{
    public static void Sync<T>(List<T> target, IReadOnlyList<T> desired)
        where T : class
    {
        for (var i = 0; i < desired.Count; i++)
        {
            var item = desired[i];
            var currentIndex = target.IndexOf(item);
            if (currentIndex < 0)
            {
                target.Insert(i, item);
            }
            else if (currentIndex != i)
            {
                target.RemoveAt(currentIndex);
                target.Insert(i, item);
            }
        }

        if (target.Count > desired.Count)
        {
            target.RemoveRange(desired.Count, target.Count - desired.Count);
        }
    }
}
