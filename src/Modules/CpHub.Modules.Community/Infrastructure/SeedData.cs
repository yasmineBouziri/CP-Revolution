using CpHub.Contracts;
using CpHub.Modules.Community.Application;
using CpHub.Modules.Community.Domain;

namespace CpHub.Modules.Community.Infrastructure;

/// <summary>Demo feed (spec appendix C): a question with a pinned mentor answer, a shared problem, a tip, kids-visible posts, a kid question.</summary>
internal static class SeedData
{
    public static void Fill(InMemoryCommunityStore store, DateTime now)
    {
        var q1 = Post.Create("seed-dp-1", PostKind.Question, 2, Categories.HelpWithProblem, ["dp", "knapsack"],
            "Why does my knapsack give the wrong answer on test 3?",
            "I loop over capacities from small to large and every item seems to be counted more than once.\n\nWhat am I missing?",
            new CodeSnippet("cpp", "for (int i = 0; i < n; i++)\n  for (int c = w[i]; c <= W; c++)\n    dp[c] = max(dp[c], dp[c - w[i]] + v[i]);"),
            null, null, kidsVisible: false, now.AddHours(-5));
        var pinned = q1.AddAnswer("seed-ans-1", 7, true,
            "In 0/1 knapsack each item is used once, so loop capacities **from W down to w[i]**. Going upward reuses the item you just placed: that is the unbounded version.",
            new CodeSnippet("cpp", "for (int c = W; c >= w[i]; c--)"), now.AddHours(-4));
        q1.AddAnswer("seed-ans-2", 3, false, "Also check that `dp` is `long long`: test 3 probably overflows.", null, now.AddHours(-3));
        q1.Accept(pinned.Id, 2, false);
        q1.ToggleHelpful(1);
        q1.ToggleHelpful(3);
        q1.ToggleAnswerHelpful(pinned.Id, 2);
        q1.AddComment(new Comment { Id = "seed-c-1", AuthorId = 2, Text = "That was it, thank you!", CreatedAt = now.AddHours(-3.5) }, pinned.Id);
        store.AddPostAsync(q1).GetAwaiter().GetResult();

        var problem = ProblemUrl.Parse("https://codeforces.com/problemset/problem/1900/A")!;
        var p2 = Post.Create("seed-prob-1", PostKind.Problem, 3, Categories.HelpWithProblem, ["greedy", "implementation"],
            "Codeforces 1900A: nice warm-up for greedy",
            "Short problem, good to practise reading the statement carefully. Try it before reading the answers.",
            null, null, problem, kidsVisible: false, now.AddDays(-1));
        p2.AddAnswer("seed-ans-3", 1, false, "Count the blocks of empty cells: a block of 3 or more means the answer is 2.", null, now.AddHours(-20));
        store.AddPostAsync(p2).GetAwaiter().GetResult();

        var p3 = Post.Create("seed-tip-1", PostKind.Tip, 7, Categories.LearningPath, ["tips", "debugging"],
            "Stress testing in 10 minutes",
            "Write a brute force, a random generator and a loop that compares both outputs. It finds the bug faster than staring at the code.",
            new CodeSnippet("bash", "for i in $(seq 1 500); do ./gen $i > in; ./sol < in > a; ./brute < in > b; cmp -s a b || break; done"),
            null, null, kidsVisible: true, now.AddDays(-2));
        p3.ToggleHelpful(1);
        p3.ToggleHelpful(2);
        store.AddPostAsync(p3).GetAwaiter().GetResult();

        var p4 = Post.Create("seed-event-1", PostKind.Tip, 9, Categories.ContestsAndEvents, ["tcpc", "teams"],
            "Looking for a third teammate for TCPC",
            "We are two INSAT students (green and cyan). Training on Saturdays at the club. Reply here if you are interested.",
            null, null, null, kidsVisible: false, now.AddDays(-3));
        store.AddPostAsync(p4).GetAwaiter().GetResult();

        var p5 = Post.Create("seed-kids-1", PostKind.Question, 8, Categories.LearningPath, ["loops", "beginners"],
            "What is a loop, in one picture?",
            "A loop is a robot repeating the same step until a rule says stop. `for` counts the steps, `while` checks the rule each time.",
            null, null, null, kidsVisible: true, now.AddDays(-4));
        store.AddPostAsync(p5).GetAwaiter().GetResult();

        store.AddKidQuestionAsync(new KidQuestion
        {
            Id = "seed-kq-1", KidId = 20, Text = "Why does my robot stop after one step?", Context = "Quest: The lost lantern",
            CreatedAt = now.AddHours(-2)
        }).GetAwaiter().GetResult();
    }
}
