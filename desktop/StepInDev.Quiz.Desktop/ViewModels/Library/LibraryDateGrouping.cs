using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace StepInDev.Quiz.Desktop.ViewModels;

/// <summary>Shared contract for collapsible group rows (user folders and virtual date buckets).</summary>
public interface ILibraryGroupNode : IExpandableTreeNode
{
    string Name { get; }
    ObservableCollection<LibraryItemNodeViewModel> Items { get; }
}

public enum LibraryDateBucket
{
    Today = 0,
    Yesterday = 1,
    Last7Days = 2,
    Last30Days = 3,
    Older = 4,
    NeverTaken = 5
}

public static class LibraryDateBucketClassifier
{
    public static LibraryDateBucket Classify(DateTimeOffset? timestamp, DateTimeOffset now)
    {
        if (timestamp is not DateTimeOffset value)
        {
            return LibraryDateBucket.NeverTaken;
        }

        // Classify in now's calendar, not the host TZ — NowProvider/tests inject offsets.
        var today = DateOnly.FromDateTime(now.DateTime);
        var itemDate = DateOnly.FromDateTime(value.ToOffset(now.Offset).DateTime);
        var daysAgo = today.DayNumber - itemDate.DayNumber;

        return daysAgo switch
        {
            <= 0 => LibraryDateBucket.Today,
            1 => LibraryDateBucket.Yesterday,
            <= 7 => LibraryDateBucket.Last7Days,
            <= 30 => LibraryDateBucket.Last30Days,
            _ => LibraryDateBucket.Older
        };
    }

    public static string DisplayName(LibraryDateBucket bucket) => bucket switch
    {
        LibraryDateBucket.Today => "Сегодня",
        LibraryDateBucket.Yesterday => "Вчера",
        LibraryDateBucket.Last7Days => "За последние 7 дней",
        LibraryDateBucket.Last30Days => "За последние 30 дней",
        LibraryDateBucket.Older => "Ранее",
        LibraryDateBucket.NeverTaken => "Не проводились",
        _ => "Ранее"
    };
}

public sealed partial class LibraryDateGroupNodeViewModel : ViewModelBase, ILibraryGroupNode
{
    public LibraryDateGroupNodeViewModel(LibraryDateBucket bucket)
    {
        Bucket = bucket;
        Name = LibraryDateBucketClassifier.DisplayName(bucket);
        Items.CollectionChanged += (_, _) => ItemCount = Items.Count;
    }

    public LibraryDateBucket Bucket { get; }

    public string Name { get; }

    [ObservableProperty]
    public partial bool IsExpanded { get; set; } = true;

    [ObservableProperty]
    public partial int ItemCount { get; set; }

    public ObservableCollection<LibraryItemNodeViewModel> Items { get; } = [];
}
