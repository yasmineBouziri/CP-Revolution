namespace CpHub.Modules.Judge.Domain;

internal enum ProblemKind
{
    Standard = 1,
    KidsHarness = 2
}

internal static class CppTemplates
{
    public const string EmptyCpp17 =
"""
#include <bits/stdc++.h>
using namespace std;

int main() {

    return 0;
}
""";
}
