using CpHub.Modules.Judge.Domain;

namespace CpHub.Modules.Judge.Infrastructure;

/// <summary>
/// Seeds 20 problems with sample and hidden tests (spec section 7.9 &amp; Appendix C).
/// Users always start with an empty C++17 template (no solutions pre-filled).
/// </summary>
internal static class SeedData
{
    public static (IReadOnlyList<Problem> Problems, IReadOnlyList<JudgeTestSet> TestSets) Create()
    {
        var now = new DateTime(2026, 12, 1, 0, 0, 0, DateTimeKind.Utc);
        var specs = new (
            int Id,
            string Slug,
            string Title,
            string Topic,
            int Diff,
            int TimeMs,
            int TopicId,
            string Statement,
            string ExIn,
            string ExOut,
            string[] Hints,
            JudgeTestCase[] Tests)[]
        {
            (1, "sum-of-evens", "Sum of evens", "Prefix sums", 1, 1000, 1,
                "Given an integer n, print the sum of all even numbers from 1 to n.",
                "10", "30",
                ["Loop from 2 to n in steps of 2, or use the arithmetic series formula.", "Use 64-bit long long to avoid overflow for large n."],
                [new("Test 1", "10\n", "30", false), new("Test 2", "1\n", "0", false), new("Test 3", "100\n", "2550", true), new("Test 4", "1000000\n", "250000500000", true)]),

            (2, "a-plus-b", "A + B", "C++ syntax and I/O", 1, 1000, 1,
                "Given two integers a and b, print their sum a + b.",
                "2 3", "5",
                ["Read both numbers with cin >> a >> b.", "Use long long because |a|, |b| <= 10^9."],
                [new("Test 1", "2 3\n", "5", false), new("Test 2", "-5 12\n", "7", true), new("Test 3", "1000000000 1000000000\n", "2000000000", true)]),

            (3, "even-or-odd", "Even or Odd", "Conditions and loops", 1, 1000, 2,
                "Given an integer n, print \"Even\" if n is divisible by 2, otherwise print \"Odd\".",
                "7", "Odd",
                ["Check n % 2 == 0."],
                [new("Test 1", "7\n", "Odd", false), new("Test 2", "4\n", "Even", false), new("Test 3", "0\n", "Even", true)]),

            (4, "max-of-three", "Maximum of Three", "Conditions and loops", 1, 1000, 2,
                "Given three integers a, b, and c, print the largest among them.",
                "3 9 5", "9",
                ["Use max({a, b, c}) from <algorithm>."],
                [new("Test 1", "3 9 5\n", "9", false), new("Test 2", "-10 -2 -5\n", "-2", true), new("Test 3", "4 4 4\n", "4", true)]),

            (5, "factorial-mod", "Factorial Modulo 10^9+7", "Conditions and loops", 1, 1000, 2,
                "Given n (0 <= n <= 10^5), compute n! modulo 1000000007.",
                "5", "120",
                ["Take % MOD after every multiplication."],
                [new("Test 1", "5\n", "120", false), new("Test 2", "0\n", "1", true), new("Test 3", "20\n", "146326063", true)]),

            (6, "reverse-array", "Reverse the Array", "Arrays and strings", 1, 1000, 3,
                "Given an integer n followed by n integers, print the array in reverse order.",
                "4\n1 2 3 4", "4 3 2 1",
                ["Store elements in a vector<int> and iterate backwards."],
                [new("Test 1", "4\n1 2 3 4\n", "4 3 2 1", false), new("Test 2", "1\n9\n", "9", true), new("Test 3", "5\n10 20 30 40 50\n", "50 40 30 20 10", true)]),

            (7, "palindrome-check", "Palindrome String", "Arrays and strings", 1, 1000, 3,
                "Given a lowercase string s, print \"YES\" if it reads the same forwards and backwards, otherwise \"NO\".",
                "racecar", "YES",
                ["Compare s[i] with s[n - 1 - i]."],
                [new("Test 1", "racecar\n", "YES", false), new("Test 2", "cphub\n", "NO", false), new("Test 3", "a\n", "YES", true)]),

            (8, "count-vowels", "Count Vowels", "Arrays and strings", 1, 1000, 3,
                "Given a lowercase word s, count how many characters are vowels (a, e, i, o, u).",
                "tunisia", "4",
                ["Loop over each character c in s and check if it is one of a, e, i, o, u."],
                [new("Test 1", "tunisia\n", "4", false), new("Test 2", "sky\n", "0", true), new("Test 3", "aeiou\n", "5", true)]),

            (9, "gcd-lcm", "GCD and LCM", "Number theory", 2, 1000, 4,
                "Given two positive integers a and b, print their greatest common divisor and least common multiple.",
                "12 18", "6 36",
                ["Use std::gcd(a, b) and (a / g) * b to prevent overflow."],
                [new("Test 1", "12 18\n", "6 36", false), new("Test 2", "7 13\n", "1 91", true), new("Test 3", "100000 100000\n", "100000 100000", true)]),

            (10, "prime-test", "Primality Test", "Number theory", 2, 1000, 4,
                "Given n (1 <= n <= 10^9), print \"YES\" if n is prime, otherwise \"NO\".",
                "17", "YES",
                ["Check divisors d from 2 up to sqrt(n). Remember 1 is not prime."],
                [new("Test 1", "17\n", "YES", false), new("Test 2", "1\n", "NO", false), new("Test 3", "999999937\n", "YES", true), new("Test 4", "999999938\n", "NO", true)]),

            (11, "range-sum-queries", "Range Sum Queries", "Prefix sums", 2, 1500, 5,
                "Given an array of n integers and q queries [l, r] (1-indexed), print the sum of elements from index l to r for each query.",
                "5 2\n1 2 3 4 5\n1 3\n2 5", "6\n14",
                ["Build prefix array p where p[i+1] = p[i] + a[i]. Answer is p[r] - p[l - 1]."],
                [new("Test 1", "5 2\n1 2 3 4 5\n1 3\n2 5\n", "6\n14", false), new("Test 2", "3 1\n-1 4 -2\n1 3\n", "1", true)]),

            (12, "distinct-count", "Count Distinct Numbers", "Sorting", 2, 1500, 6,
                "Given n integers, print how many distinct values appear in the array.",
                "6\n2 3 2 2 5 3", "3",
                ["Sort the array and count adjacent elements that differ."],
                [new("Test 1", "6\n2 3 2 2 5 3\n", "3", false), new("Test 2", "3\n7 7 7\n", "1", true)]),

            (13, "two-sum-sorted", "Two Sum in Sorted Array", "Two pointers", 2, 1500, 7,
                "Given a sorted array of n integers and target x, print \"YES\" if two different indices sum to x, else \"NO\".",
                "5 9\n1 2 4 5 8", "YES",
                ["Place pointer l at 0 and r at n - 1, moving inward based on a[l] + a[r]."],
                [new("Test 1", "5 9\n1 2 4 5 8\n", "YES", false), new("Test 2", "4 10\n1 2 3 4\n", "NO", true)]),

            (14, "lower-bound-search", "First Element >= X", "Binary search", 2, 1500, 8,
                "Given a sorted array of n integers and target x, print the 1-based index of the first element >= x, or -1 if none exists.",
                "5 4\n1 2 4 4 7", "3",
                ["Binary search on [0, n - 1] or use std::lower_bound."],
                [new("Test 1", "5 4\n1 2 4 4 7\n", "3", false), new("Test 2", "3 10\n1 2 3\n", "-1", false), new("Test 3", "4 -5\n-10 -5 0 5\n", "2", true)]),

            (15, "activity-selection", "Maximum Non-Overlapping Events", "Greedy", 3, 1500, 9,
                "Given n events with start and end times [l, r], find the maximum number of non-overlapping events you can attend.",
                "3\n1 3\n2 5\n4 6", "2",
                ["Sort events by end time r ascending and greedily pick the earliest finishing compatible event."],
                [new("Test 1", "3\n1 3\n2 5\n4 6\n", "2", false), new("Test 2", "4\n1 10\n2 3\n4 5\n6 7\n", "3", true)]),

            (16, "kadane-max-subarray", "Maximum Subarray Sum", "Dynamic programming", 3, 2000, 10,
                "Given n integers (possibly negative), find the maximum sum of any non-empty contiguous subarray.",
                "8\n-1 3 -2 5 3 -5 2 2", "9",
                ["Track current best ending at i: cur = max(a[i], cur + a[i])."],
                [new("Test 1", "8\n-1 3 -2 5 3 -5 2 2\n", "9", false), new("Test 2", "3\n-5 -2 -9\n", "-2", true)]),

            (17, "fibonacci-dp", "Nth Fibonacci Mod 10^9+7", "Dynamic programming", 3, 1000, 10,
                "Given n (0 <= n <= 10^6), print F(n) mod 1000000007 where F(0)=0, F(1)=1, F(n)=F(n-1)+F(n-2).",
                "10", "55",
                ["Compute iteratively in O(n) time and O(1) memory."],
                [new("Test 1", "10\n", "55", false), new("Test 2", "0\n", "0", true), new("Test 3", "50\n", "586268941", true)]),

            (18, "connected-components", "Connected Components", "Graphs: BFS and DFS", 3, 2000, 11,
                "Given an undirected graph with n vertices and m edges, print the number of connected components.",
                "5 3\n1 2\n2 3\n4 5", "2",
                ["Run BFS or DFS from every unvisited vertex."],
                [new("Test 1", "5 3\n1 2\n2 3\n4 5\n", "2", false), new("Test 2", "4 0\n", "4", true)]),

            (19, "shortest-unweighted", "Shortest Path in Grid", "Shortest paths", 4, 2000, 12,
                "Given n vertices, m unweighted edges, find the shortest distance from vertex 1 to vertex n, or -1 if unreachable.",
                "4 4\n1 2\n2 3\n3 4\n1 4", "1",
                ["Standard BFS from vertex 1 gives shortest path in unweighted graphs."],
                [new("Test 1", "4 4\n1 2\n2 3\n3 4\n1 4\n", "1", false), new("Test 2", "3 1\n1 2\n", "-1", true)]),

            (20, "knapsack-01", "0/1 Knapsack", "Dynamic programming", 4, 2000, 10,
                "Given n items with weight w[i] and value v[i], and capacity W, find the maximum total value with total weight <= W.",
                "3 4\n1 15\n3 20\n4 30", "35",
                ["Iterate capacity w from W down to w[i] in 1D DP: dp[w] = max(dp[w], dp[w - w[i]] + v[i])."],
                [new("Test 1", "3 4\n1 15\n3 20\n4 30\n", "35", false), new("Test 2", "2 2\n3 10\n4 20\n", "0", true)])
        };

        var problems = new List<Problem>(specs.Length);
        var testSets = new List<JudgeTestSet>(specs.Length);

        foreach (var s in specs)
        {
            problems.Add(new Problem(
                s.Id,
                s.Slug,
                s.Title,
                s.Statement,
                s.Topic,
                s.Diff,
                s.TimeMs,
                256,
                ProblemKind.Standard,
                isPublished: true,
                s.ExIn,
                s.ExOut,
                s.Hints,
                [s.TopicId],
                now));

            testSets.Add(new JudgeTestSet(s.Id, s.Tests));
        }

        return (problems, testSets);
    }
}
