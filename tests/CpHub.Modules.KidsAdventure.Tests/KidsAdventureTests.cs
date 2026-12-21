using CpHub.Contracts;
using CpHub.Modules.KidsAdventure.Application;
using CpHub.Modules.KidsAdventure.Domain;
using CpHub.Modules.KidsAdventure.Infrastructure;
using CpHub.SharedKernel;
using Microsoft.Extensions.DependencyInjection;

namespace CpHub.Modules.KidsAdventure.Tests;

public class KidsAdventureTests
{
    private sealed class FakeClock : IClock
    {
        public DateTime UtcNow { get; set; } = new(2026, 12, 19, 20, 0, 0, DateTimeKind.Utc);
        public DateOnly TunisToday => DateOnly.FromDateTime(UtcNow);
    }

    private sealed class RecordingEventBus : IEventBus
    {
        public List<IDomainEvent> Events { get; } = [];

        public Task PublishAsync<T>(T @event, CancellationToken ct = default) where T : IDomainEvent
        {
            Events.Add(@event);
            return Task.CompletedTask;
        }
    }

    private sealed class FakeJudgeService(Verdict verdict, string output) : IJudgeService
    {
        public int RunCalls { get; private set; }
        public int SubmitCalls { get; private set; }

        public Task<RunResult> RunAsync(RunRequest request, CancellationToken ct = default)
        {
            RunCalls++;
            return Task.FromResult(new RunResult(verdict, output, null, 12));
        }

        public Task<SubmissionResult> SubmitAsync(SubmitRequest request, CancellationToken ct = default)
        {
            SubmitCalls++;
            return Task.FromResult(new SubmissionResult(1, verdict, 15, 2, 2, [], []));
        }

        public Task<SubmissionResult?> GetResultAsync(int submissionId, CancellationToken ct = default)
            => Task.FromResult<SubmissionResult?>(null);
    }

    private static (KidsAdventureService Service, RecordingEventBus Bus, InMemoryKidsRepository Repo) CreateSut(
        IJudgeService? judge = null)
    {
        var services = new ServiceCollection();
        if (judge is not null)
            services.AddSingleton(judge);

        var sp = services.BuildServiceProvider();
        var catalog = new JsonAdventureCatalog();
        var repo = new InMemoryKidsRepository();
        var adapter = new KidsJudgeAdapter(sp);
        var bus = new RecordingEventBus();
        var clock = new FakeClock();
        return (new KidsAdventureService(catalog, repo, adapter, bus, clock), bus, repo);
    }

    [Fact]
    public void Catalog_loads_all_three_courses_and_training_letters()
    {
        var catalog = new JsonAdventureCatalog();
        var course1 = catalog.GetQuestsForPlace(1);
        var course2 = catalog.GetQuestsForPlace(3);
        var course3 = catalog.GetQuestsForPlace(5);

        Assert.Equal(5, course1.Count);
        Assert.Equal(4, course2.Count);
        Assert.Equal(4, course3.Count);
        Assert.Equal(13, catalog.GetAllQuests().Count);
        Assert.Equal("What is a program? Output with cout", course1[0].Manuscript.PedagogicalTitle);
        foreach (var quest in catalog.GetAllQuests())
        {
            Assert.NotNull(quest.Manuscript.LineByLine);
            Assert.True(quest.Manuscript.LineByLine!.Count >= 2, $"Quest {quest.Slug} missing LineByLine");
            Assert.NotNull(quest.Manuscript.Sections);
            Assert.True(quest.Manuscript.Sections!.Count >= 3, $"Quest {quest.Slug} should have at least 3 manuscript sections");
            Assert.Contains(quest.Manuscript.Resources, r => r.Url.StartsWith("https://", StringComparison.Ordinal));
            Assert.NotNull(quest.Puzzle.Questions);
            Assert.True(quest.Puzzle.Questions!.Count >= 3, $"Quest {quest.Slug} missing 3 puzzle questions");
            Assert.NotNull(quest.Spell.Blanks);
            Assert.Equal(3, quest.Spell.Blanks!.Count);
        }

        var variablesQuest = catalog.GetQuestBySlug("spice-stall");
        Assert.NotNull(variablesQuest);
        var variablesContent = string.Join(" ", variablesQuest!.Manuscript.Sections!.Select(s => $"{s.Heading} {s.Body} {s.CodeSnippet} {s.CalloutTitle} {s.CalloutText}"));
        Assert.Contains("int", variablesContent);
        Assert.Contains("double", variablesContent);
        Assert.Contains("char", variablesContent);
        Assert.Contains("string", variablesContent);
        Assert.Contains("bool", variablesContent);

        var functionsQuest = catalog.GetQuestBySlug("lighthouse-code");
        Assert.NotNull(functionsQuest);
        Assert.True(functionsQuest!.Manuscript.Sections!.Count >= 5);
        var functionsContent = string.Join(" ", functionsQuest.Manuscript.Sections.Select(s => $"{s.Heading} {s.Body} {s.CodeSnippet} {s.CalloutTitle} {s.CalloutText}"));
        Assert.Contains("void", functionsContent);
        Assert.Contains("scope", functionsContent, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("int&", functionsContent);
        Assert.Equal("Lantern Souk", course1[2].StoryTitle);
        Assert.Equal("Dune Fortress", course2[3].StoryTitle);
        Assert.Equal("Beacon of Hope", course3[3].StoryTitle);
        Assert.Equal(3, catalog.GetTrainingProblems().Count);
        Assert.Equal(2, catalog.GetVillageLessons().Count);
        Assert.Equal(3, catalog.GetCourseTrials().Count);
        Assert.All(catalog.GetCourseTrials(), t => Assert.Equal(3, t.Variants.Count));
    }

    [Theory]
    [InlineData(false, false, 0, false, 0)]
    [InlineData(true, true, 0, true, 1)]
    [InlineData(true, false, 2, true, 1)]
    [InlineData(true, false, 0, false, 2)]
    [InlineData(true, false, 1, false, 2)]
    [InlineData(true, false, 0, true, 3)]
    [InlineData(true, false, 1, true, 3)]
    public void StarRules_compute_expected_stars(
        bool passed, bool usedHint, int mistakes, bool riddleSolved, int expectedStars)
    {
        Assert.Equal(expectedStars, StarRules.ComputeStars(passed, usedHint, mistakes, riddleSolved));
    }

    [Fact]
    public async Task Quest_unlocks_sequentially_and_training_hall_opens_after_quest_5()
    {
        var (sut, _, _) = CreateSut();

        var lockedScene = await sut.GetSceneAsync(1, "lantern-souk");
        Assert.True(lockedScene.IsFailure);

        var hallBefore = await sut.GetTrainingHallAsync(1);
        Assert.False(hallBefore.IsUnlocked);

        // Complete quests 1 through 5
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        await sut.RunSpellAsync(1, "spice-stall", "int a, b;||>> a >> b||a + b");
        await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");
        await sut.RunSpellAsync(1, "carpet-weaver", "0||i <= 4||i");
        var boss = await sut.RunSpellAsync(1, "clock-tower", "gears > 1||2||steps++");

        Assert.True(boss.IsSuccess);
        Assert.True(boss.Value!.Passed);
        Assert.True(boss.Value.TrainingUnlockedNow);

        var hallAfter = await sut.GetTrainingHallAsync(1);
        Assert.True(hallAfter.IsUnlocked);

        var world = await sut.GetWorldMapAsync(1);
        Assert.True(world.Status.ZitounaUnlocked);
    }

    [Fact]
    public async Task Lantern_souk_full_flow_handles_notes_mistakes_hints_riddle_and_backpack()
    {
        var (sut, bus, _) = CreateSut();

        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        await sut.RunSpellAsync(1, "spice-stall", "int a, b;||>> a >> b||a + b");

        var note = await sut.SaveNoteAsync(1, "lantern-souk", "Starts at 0 so < 3 lights 0,1,2.");
        Assert.True(note.IsSuccess);

        var puzzle = await sut.CheckPuzzleAsync("lantern-souk", 1, 0);
        Assert.True(puzzle.Passed);

        // One mistake costs 1 life
        var wrong = await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||2||i++");
        Assert.True(wrong.IsSuccess);
        Assert.False(wrong.Value!.Passed);
        Assert.Equal(2, wrong.Value.Status.Lives);
        Assert.Equal(2, wrong.Value.LitLanternCount);

        // Passing with <= 1 mistake and no hint gives 2 stars
        var pass = await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");
        Assert.True(pass.IsSuccess);
        Assert.True(pass.Value!.Passed);
        Assert.Equal(2, pass.Value.StarsEarned);
        Assert.Equal(3, pass.Value.LitLanternCount);

        // Solving master's riddle upgrades to 3 stars
        var riddle = await sut.SolveRiddleAsync(1, "lantern-souk", 1);
        Assert.True(riddle.IsSuccess);
        Assert.Equal(3, riddle.Value!.StarsEarned);

        var backpack = await sut.GetBackpackAsync(1);
        Assert.Equal(3, backpack.UnlockedCards.Count);
        Assert.Single(backpack.Notes);
        Assert.Contains(bus.Events.OfType<QuestCompleted>(), e => e.QuestId == 3 && e.Stars == 3);
    }

    [Fact]
    public async Task Hint_caps_quest_at_one_star()
    {
        var (sut, _, _) = CreateSut();

        await sut.RevealHintAsync(1, "gate-of-the-medina", "nudge");
        var res = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");

        Assert.True(res.IsSuccess);
        Assert.Equal(1, res.Value!.StarsEarned);
        Assert.True(res.Value.UsedHint);
    }

    [Fact]
    public async Task Adapter_uses_live_IJudgeService_when_registered()
    {
        var fakeJudge = new FakeJudgeService(Verdict.Accepted, "0 1 2 ");
        var (sut, _, repo) = CreateSut(fakeJudge);

        // Pre-complete quests 1 and 2 so quest 3 is unlocked
        await repo.UpsertQuestProgressAsync(new QuestProgressRecord(1, 1, 2, false, 0, false, DateTime.UtcNow));
        await repo.UpsertQuestProgressAsync(new QuestProgressRecord(1, 2, 2, false, 0, false, DateTime.UtcNow));

        var lantern = await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");

        Assert.True(lantern.IsSuccess);
        Assert.True(lantern.Value!.Passed);
        Assert.True(fakeJudge.RunCalls > 0);
    }

    [Fact]
    public async Task FileKidsRepository_persists_notes_and_progress_across_restarts()
    {
        var tempFile = Path.Combine(Path.GetTempPath(), $"kids-test-{Guid.NewGuid():N}.json");
        try
        {
            var repo1 = new FileKidsRepository(tempFile);
            await repo1.UpsertNoteAsync(1, 3, "Remember i < 3 stops at 2", DateTime.UtcNow);
            await repo1.UpsertQuestProgressAsync(new QuestProgressRecord(1, 3, 2, false, 0, false, DateTime.UtcNow));

            // New instance reading same file simulates app restart
            var repo2 = new FileKidsRepository(tempFile);
            var note = await repo2.GetNoteAsync(1, 3);
            var prog = await repo2.GetQuestProgressAsync(1, 3);

            Assert.NotNull(note);
            Assert.Equal("Remember i < 3 stops at 2", note!.Text);
            Assert.NotNull(prog);
            Assert.Equal(2, prog!.Stars);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Fact]
    public async Task Courses_2_and_3_unlock_sequentially_and_add_TechFennec_and_Felfel()
    {
        var (sut, _, _) = CreateSut();

        // Course 2 & 3 start locked
        Assert.True((await sut.GetSceneAsync(1, "oasis-crossroads")).IsFailure);
        Assert.True((await sut.GetSceneAsync(1, "coral-pier")).IsFailure);

        // Complete Course 1 (quests 1..5)
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        await sut.RunSpellAsync(1, "spice-stall", "int a, b;||>> a >> b||a + b");
        await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");
        await sut.RunSpellAsync(1, "carpet-weaver", "0||i <= 4||i");
        await sut.RunSpellAsync(1, "clock-tower", "gears > 1||2||steps++");

        // Course 2 stays locked until Course 1's Final Trial is passed
        Assert.True((await sut.GetSceneAsync(1, "oasis-crossroads")).IsFailure);
        await PassCourseTrialAsync(sut, 1, "the-medina");

        // Now Course 2 opens and world defaults to The Oasis (Home stops not counted -> Place 2 & 3!)
        var worldCourse2 = await sut.GetWorldMapAsync(1);
        Assert.Equal("The Oasis", worldCourse2.CurrentPlaceTitle);
        Assert.Equal(2, worldCourse2.CurrentPlaceOrder);
        Assert.Equal(0, worldCourse2.Places.First(p => p.Slug == "home-village").Order);
        Assert.Equal(2, worldCourse2.Places.First(p => p.Slug == "the-oasis").Order);
        Assert.Equal(3, worldCourse2.Places.First(p => p.Slug == "the-island").Order);
        Assert.True((await sut.GetSceneAsync(1, "oasis-crossroads")).IsSuccess);
        Assert.True((await sut.GetSceneAsync(1, "coral-pier")).IsFailure);

        // Complete Course 2 (quests 6..9) and pass its Mix trial
        await sut.RunSpellAsync(1, "oasis-crossroads", ">=||\"Oasis\"||else");
        await sut.RunSpellAsync(1, "mirage-edge", "<=||&&||<");
        await sut.RunSpellAsync(1, "palm-grove", "dates||2||4");
        await sut.RunSpellAsync(1, "dune-fortress", "a[0]||i < 5||>");
        Assert.True((await sut.GetSceneAsync(1, "coral-pier")).IsFailure);
        await PassCourseTrialAsync(sut, 1, "the-oasis");

        // Tech-Fennec joined, Course 3 opens
        var worldCourse3 = await sut.GetWorldMapAsync(1);
        Assert.Equal("The Island", worldCourse3.CurrentPlaceTitle);
        Assert.True(worldCourse3.Party.First(p => p.Key == "tech-fennec").IsUnlocked);
        Assert.False(worldCourse3.Party.First(p => p.Key == "felfel").IsUnlocked);

        // Clicking The Medina switches mascot & persists across reloads
        var medinaView = await sut.GetWorldMapAsync(1, "the-medina");
        Assert.Equal("The Medina", medinaView.CurrentPlaceTitle);
        Assert.True(medinaView.Places.First(p => p.Slug == "the-medina").IsCurrent);
        var remembered = await sut.GetWorldMapAsync(1);
        Assert.Equal("The Medina", remembered.CurrentPlaceTitle);
        Assert.True(remembered.Places.First(p => p.Slug == "the-medina").IsCurrent);

        // Complete Course 3 (quests 10..13) and pass its Coding Problem trial
        await sut.RunSpellAsync(1, "coral-pier", "%||==||\"Sail\"");
        await sut.RunSpellAsync(1, "lighthouse-code", "int||return||x * 2");
        await sut.RunSpellAsync(1, "bottle-cove", "string||size()||s.size() - 1");
        await sut.RunSpellAsync(1, "beacon-of-hope", "i < (int)sky.size()||==||stars++");
        await PassCourseTrialAsync(sut, 1, "the-island");

        var finalWorld = await sut.GetWorldMapAsync(1);
        Assert.True(finalWorld.Party.All(p => p.IsUnlocked));

        var backpack = await sut.GetBackpackAsync(1);
        Assert.Equal(13, backpack.TotalCardsCount);
        Assert.Equal(13, backpack.UnlockedCards.Count);
        Assert.Equal(13, backpack.Manuscripts.Count);
    }

    private static async Task PassCourseTrialAsync(KidsAdventureService sut, int userId, string placeSlug)
    {
        var trial = await sut.GetCourseTrialAsync(userId, placeSlug);
        Assert.True(trial.IsSuccess, $"Expected trial '{placeSlug}' to be unlocked");

        var variant = trial.Value!.ActiveVariant;
        var quizAnswers = new Dictionary<string, string>();
        var blankAnswers = new Dictionary<string, string[]>();
        var codeAnswers = new Dictionary<string, string>();

        foreach (var item in variant.Items)
        {
            if (item.Kind == CourseTrialItemKind.Quiz)
            {
                quizAnswers[item.Id] = item.CorrectOptionIndex.ToString();
            }
            else if (item.Kind == CourseTrialItemKind.CodeBlanks)
            {
                blankAnswers[item.Id] = item.Blanks!.Select(b => b.ExpectedValue).ToArray();
            }
            else
            {
                codeAnswers[item.Id] = item.Id switch
                {
                    "i-a-code" => "int main(){ int n, s=0; cin >> n; while(n>0){ s += n % 10; n /= 10; } cout << s; }",
                    "i-b-code" => "int main(){ string s; cin >> s; int c=0; for(int i=0;i<(int)s.size();i++) if(s[i]=='S') c++; cout << c; }",
                    "i-c-code" => "int main(){ int n,b,c=0; cin >> n; for(int i=0;i<n;i++){ cin >> b; if(b % 2 == 0) c++; } cout << c; }",
                    _ => string.Empty
                };
            }
        }

        var submit = await sut.SubmitCourseTrialAsync(userId, placeSlug, variant.Id, quizAnswers, blankAnswers, codeAnswers);
        Assert.True(submit.IsSuccess);
        Assert.True(submit.Value!.SubmittedPassed);
    }

    [Fact]
    public async Task Lesson1_puzzle_questions_and_backpack_manuscripts_work_from_start()
    {
        var (sut, _, _) = CreateSut();

        // Lesson 1 manuscript is accessible in the backpack immediately
        var backpack = await sut.GetBackpackAsync(1);
        Assert.Single(backpack.Manuscripts);
        Assert.Equal("What is a program? Output with cout", backpack.Manuscripts[0].LessonTitle);
        Assert.Equal("/kids/quests/gate-of-the-medina/manuscript", backpack.Manuscripts[0].ManuscriptUrl);

        // Multi-question puzzle checks each question independently
        var q1Wrong = await sut.CheckPuzzleAsync("gate-of-the-medina", 0, 0);
        Assert.False(q1Wrong.Passed);
        var q1Right = await sut.CheckPuzzleAsync("gate-of-the-medina", 1, 0);
        Assert.True(q1Right.Passed);
        var q2Right = await sut.CheckPuzzleAsync("gate-of-the-medina", 2, 1);
        Assert.True(q2Right.Passed);
        var q3Right = await sut.CheckPuzzleAsync("gate-of-the-medina", 1, 2);
        Assert.True(q3Right.Passed);

        // Partial wrong blank fails the multi-blank spell cleanly
        var wrongSpell = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||\"1 + 2\"||\"Enter!\";");
        Assert.True(wrongSpell.IsSuccess);
        Assert.False(wrongSpell.Value!.Passed);
        Assert.Equal(3, wrongSpell.Value.Tests.Count);
        Assert.False(wrongSpell.Value.Tests[0].Passed);
        Assert.False(wrongSpell.Value.Tests[1].Passed);
        Assert.True(wrongSpell.Value.Tests[2].Passed);
    }

    [Fact]
    public async Task Zero_lives_redirects_to_manuscript_once_per_lesson_and_refills_hearts()
    {
        var (sut, _, _) = CreateSut();

        // 1st and 2nd mistakes lower lives from 3 -> 2 -> 1 without redirecting
        var m1 = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";");
        Assert.False(m1.Value!.RedirectToManuscriptForReview);
        Assert.Equal(2, m1.Value.Status.Lives);

        var m2 = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";");
        Assert.False(m2.Value!.RedirectToManuscriptForReview);
        Assert.Equal(1, m2.Value.Status.Lives);

        // 3rd mistake hits 0 -> triggers manuscript review redirect and refills lives to 3
        var m3 = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";");
        Assert.True(m3.Value!.RedirectToManuscriptForReview);
        Assert.Equal(3, m3.Value.Status.Lives);

        var manuscript = await sut.GetManuscriptAsync(1, "gate-of-the-medina", "lives");
        Assert.False(string.IsNullOrWhiteSpace(manuscript.Value!.ReviewNotice));

        // Hitting 0 lives a second time in the same lesson does NOT redirect again
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";"); // 2
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";"); // 1
        var m6 = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout >>||1 + 2||\"Enter!\";"); // 0 again
        Assert.False(m6.Value!.RedirectToManuscriptForReview);
        Assert.Equal(0, m6.Value.Status.Lives);
    }

    [Fact]
    public async Task Retake_clears_spell_blanks_while_preserving_earned_stars_and_riddle_review()
    {
        var (sut, _, _) = CreateSut();

        var pass = await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        Assert.True(pass.Value!.Passed);
        var riddle = await sut.SolveRiddleAsync(1, "gate-of-the-medina", 1);
        Assert.True(riddle.Value!.RiddleSolved);
        Assert.Equal(3, riddle.Value.StarsEarned);

        // Normal reload preserves solved state and keeps riddle review visible
        var revisit = await sut.GetSpellAsync(1, "gate-of-the-medina");
        Assert.True(revisit.Value!.RiddleSolved);
        Assert.False(string.IsNullOrWhiteSpace(revisit.Value.RiddleFeedback));

        // Retake clears blanks & test results while keeping earned stars and riddle review
        var retake = await sut.GetSpellAsync(1, "gate-of-the-medina", retake: true);
        Assert.True(retake.Value!.IsRetaking);
        Assert.False(retake.Value.Passed);
        Assert.Equal(3, retake.Value.StarsEarned);
        Assert.All(retake.Value.CurrentBlankChoices, c => Assert.Null(c));
        Assert.Empty(retake.Value.Tests);
        Assert.True(retake.Value.RiddleSolved);
    }

    [Fact]
    public async Task HopeLight_scales_across_all_courses_and_stays_below_100_while_more_worlds_remain()
    {
        var (sut, _, _) = CreateSut();

        var initial = await sut.GetWorldMapAsync(1);
        Assert.Equal(0, initial.Status.HopeLight);

        // Complete all 13 quests + 3 course trials across the 3 current courses
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        await sut.RunSpellAsync(1, "spice-stall", "int a, b;||>> a >> b||a + b");
        await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");
        await sut.RunSpellAsync(1, "carpet-weaver", "0||i <= 4||i");
        await sut.RunSpellAsync(1, "clock-tower", "gears > 1||2||steps++");
        await PassCourseTrialAsync(sut, 1, "the-medina");
        await sut.RunSpellAsync(1, "oasis-crossroads", ">=||\"Oasis\"||else");
        await sut.RunSpellAsync(1, "mirage-edge", "<=||&&||<");
        await sut.RunSpellAsync(1, "palm-grove", "dates||2||4");
        await sut.RunSpellAsync(1, "dune-fortress", "a[0]||i < 5||>");
        await PassCourseTrialAsync(sut, 1, "the-oasis");
        await sut.RunSpellAsync(1, "coral-pier", "%||==||\"Sail\"");
        await sut.RunSpellAsync(1, "lighthouse-code", "int||return||x * 2");
        await sut.RunSpellAsync(1, "bottle-cove", "string||size()||s.size() - 1");
        await sut.RunSpellAsync(1, "beacon-of-hope", "i < (int)sky.size()||==||stars++");
        await PassCourseTrialAsync(sut, 1, "the-island");

        var after3Courses = await sut.GetWorldMapAsync(1);
        Assert.Equal(58, after3Courses.Status.HopeLight);
        Assert.True(after3Courses.Status.HopeLight < 100);

        // Solve all 3 Training Hall letters
        await sut.SubmitTrainingAsync(1, "kids-hello-medina", "int main(){ cout << \"Salam Medina!\"; }");
        await sut.SubmitTrainingAsync(1, "kids-two-stars-sum", "int main(){ int a,b; cin >> a >> b; cout << a + b; }");
        await sut.SubmitTrainingAsync(1, "kids-sum-one-to-n", "int main(){ int n, s=0; cin >> n; for(int i=1;i<=n;i++) s+=i; cout << s; }");

        var afterTraining = await sut.GetWorldMapAsync(1);
        Assert.Equal(73, afterTraining.Status.HopeLight);
        Assert.True(afterTraining.Status.HopeLight < 100);
    }

    [Fact]
    public async Task TrainingHall_exposes_practice_ide_layout_and_custom_input_run()
    {
        var (sut, _, _) = CreateSut();

        var hall = await sut.GetTrainingHallAsync(1);
        Assert.Null(hall.SelectedLetter);
        Assert.Equal("/kids/training/run", hall.RunUrl);
        Assert.Equal("/kids/training/submit", hall.SubmitUrl);
        Assert.All(hall.Letters, l =>
        {
            Assert.Equal("/kids/training/run", l.Ide.RunActionUrl);
            Assert.Equal("/kids/training/submit", l.Ide.SubmitActionUrl);
            Assert.False(string.IsNullOrWhiteSpace(l.ExpectedOutput));
        });

        var selected = await sut.GetTrainingHallAsync(1, "kids-two-stars-sum");
        Assert.NotNull(selected.SelectedLetter);
        Assert.Equal("A + B", selected.SelectedLetter!.ProblemTitle);

        var runRes = await sut.RunTrainingAsync(
            1,
            "kids-two-stars-sum",
            "int main(){ int a,b; cin >> a >> b; cout << a + b; }",
            "12 30");
        Assert.True(runRes.Passed);
        Assert.Equal("42", runRes.Output);
    }

    [Fact]
    public async Task Kids_community_starts_clean_and_persists_new_posts()
    {
        var (sut, _, _) = CreateSut();

        var initial = await sut.GetCommunityAsync(1);
        Assert.Empty(initial.Posts);

        var afterPost = await sut.CreateCommunityPostAsync(
            1, "Tips & tricks", "Check semicolons!", "Always end cout lines with ;", "cout << 5;");
        Assert.True(afterPost.Posted);
        Assert.Single(afterPost.Posts);
        Assert.Contains(afterPost.Posts, p => p.Title == "Check semicolons!" && p.KidsVisible);
    }

    [Fact]
    public async Task Course_trial_rotates_random_variant_on_fail_and_unlocks_transition_story_on_pass()
    {
        var (sut, _, _) = CreateSut();

        // Trial is locked before all quests of The Medina are solved
        Assert.True((await sut.GetCourseTrialAsync(1, "the-medina")).IsFailure);

        // Complete all 5 quests in The Medina
        await sut.RunSpellAsync(1, "gate-of-the-medina", "cout <<||1 + 2||\"Enter!\";");
        await sut.RunSpellAsync(1, "spice-stall", "int a, b;||>> a >> b||a + b");
        await sut.RunSpellAsync(1, "lantern-souk", "int i = 0||3||i++");
        await sut.RunSpellAsync(1, "carpet-weaver", "0||i <= 4||i");
        await sut.RunSpellAsync(1, "clock-tower", "gears > 1||2||steps++");

        var firstLoad = await sut.GetCourseTrialAsync(1, "the-medina");
        Assert.True(firstLoad.IsSuccess);
        var firstVariantId = firstLoad.Value!.ActiveVariant.Id;

        // Transition story is still locked before passing
        Assert.True((await sut.GetCourseTransitionStoryAsync(1, "the-medina")).IsFailure);

        // Submit wrong answers -> fail & retake loads another random variant
        var wrongQuiz = firstLoad.Value.ActiveVariant.Items
            .ToDictionary(i => i.Id, i => ((i.CorrectOptionIndex + 1) % 4).ToString());
        var failedSubmit = await sut.SubmitCourseTrialAsync(
            1, "the-medina", firstVariantId, wrongQuiz, new Dictionary<string, string[]>(), new Dictionary<string, string>());
        Assert.True(failedSubmit.IsSuccess);
        Assert.False(failedSubmit.Value!.SubmittedPassed);
        Assert.Equal(0, failedSubmit.Value.LastScore);
        Assert.All(failedSubmit.Value.ItemResults, r =>
        {
            Assert.False(r.Passed);
            Assert.False(string.IsNullOrWhiteSpace(r.CorrectAnswerText));
        });

        var nextRetake = await sut.GetCourseTrialAsync(1, "the-medina");
        Assert.NotEqual(firstVariantId, nextRetake.Value!.ActiveVariant.Id);

        // Now pass the trial and verify Transition Story unlocks
        await PassCourseTrialAsync(sut, 1, "the-medina");
        var story = await sut.GetCourseTransitionStoryAsync(1, "the-medina", justUnlocked: true);
        Assert.True(story.IsSuccess);
        Assert.Equal(3, story.Value!.Story.Beats.Count);
        Assert.Equal("/kids?place=the-oasis", story.Value.Story.NextUrl);

        // Offline C++ runner evaluates code without emitting fake TestResult rows
        var harborRun = await sut.RunCourseTrialProblemAsync(
            1,
            "the-island",
            "island-a",
            "i-a-code",
            "int main(){ int n, s=0; cin >> n; while(n>0){ s += n % 10; n /= 10; } cout << s; }",
            "1234");
        Assert.True(harborRun.Passed);
        Assert.False(harborRun.UsedLiveJudge);
        Assert.Null(harborRun.Tests);

        // When IJudgeService is registered, real Judge verdicts populate automatically
        var (liveJudgeSut, _, _) = CreateSut(new FakeJudgeService(Verdict.Accepted, "10"));
        var liveRun = await liveJudgeSut.RunCourseTrialProblemAsync(
            1, "the-island", "island-a", "i-a-code", "int main(){}", "1234");
        Assert.True(liveRun.Passed);
        Assert.True(liveRun.UsedLiveJudge);
        Assert.NotNull(liveRun.Tests);
        Assert.Single(liveRun.Tests!);
        Assert.Equal(Verdict.Accepted, liveRun.Tests![0].Verdict);
    }

    [Fact]
    public async Task AskMentor_persists_questions_and_links_quest_title()
    {
        var (sut, _, _) = CreateSut();

        var posted = await sut.SubmitMentorQuestionAsync(
            1, "gate-of-the-medina", "Why does cout need quotes for words?");
        Assert.True(posted.MentorPosted);
        Assert.Single(posted.Questions);
        Assert.Equal("Gate of the Medina", posted.Questions[0].QuestTitle);

        var reloaded = await sut.GetAskMentorAsync(1);
        Assert.Single(reloaded.Questions);
        Assert.Equal("Why does cout need quotes for words?", reloaded.Questions[0].QuestionText);
    }
}
