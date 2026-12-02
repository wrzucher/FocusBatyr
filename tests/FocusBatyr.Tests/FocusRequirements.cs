using ControlBatyr.Requirements;
using Microsoft.Extensions.Time.Testing;
using Xunit;

namespace FocusBatyr.Tests;

public sealed partial class ScopeRequirements
{
    /// <summary>D6. `CancellationToken`, `Scope` and `Projection` parameters are supplied by the library, not read as facts.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task The_library_supplies_cancellation_scope_and_projection()
    {
        // The guide uses this visit, its cancellation token, and the exhibit brief.
        var guide = new Guide(
            role => role.Instruction("Prepare the label.").Field(nameof(Label.Text), "Label text"),
            duties => duties.Per<Exhibit>().Fact((Scope scope, CancellationToken ct, Projection view) =>
            {
                Assert.Equal(Ct, ct);
                return new Label($"{view.Instruction} {((Artifact?)scope.Entry<Artifact>()?.Value)?.Material}");
            }));
        var store = new ScopeStore([guide]);
        var turn = store.Open<Exhibit>().Then<Turn>();
        var given = turn.Set(new Artifact("Stone"), "desk");

        // Ask for the label with the visit's token.
        var label = await turn.GetAsync<Label>(Ct);

        // The inputs came from the visit and the guide's role.
        Assert.Empty(store.Check());
        Assert.Equal(new Label("Prepare the label. Stone"), label);
        Assert.Equal(given, Assert.Single(turn.Entry<Label>()!.InputIds));
    }

    /// <summary>A11. A confirmation check that takes a `Projection` is an error at store creation: only code confirms.</summary>
    [Fact]
    [Requirement<FactDuty>(nameof(FactDuty.ConfirmWith))]
    public void A_confirmation_check_taking_a_projection_is_rejected_at_store_creation()
    {
        // The cataloger proposes to confirm a label using a role's view.
        var cataloger = new Cataloger(duties => duties.Per<Exhibit>()
            .Fact(() => new Label("Vessel")).ConfirmWith((Projection view) => true));

        // Register the cataloger's confirmation procedure.
        var error = Assert.Throws<InvalidOperationException>(() => new ScopeStore([cataloger]));

        // The error identifies the forbidden confirmation input.
        Assert.Contains(nameof(Cataloger), error.Message);
        Assert.Contains(nameof(Label), error.Message);
        Assert.Contains(nameof(Projection), error.Message);
    }

    /// <summary>C2. `Check` names every staff member whose duty takes a `Projection` but that describes no role.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Check))]
    public void Check_names_every_projection_duty_author_without_a_role()
    {
        // Two staff members ask for a view but have supplied no brief.
        var store = new ScopeStore([
            new Cataloger(duties => duties.Per<Exhibit>().Fact((Projection view) => new Label("Vessel"))),
            new Registrar(duties => duties.Per<Exhibit>().Asked((Projection view) => new Guidebook("Vessels"))),
        ]);

        // Review the staff setup before opening an exhibit.
        var problems = store.Check();

        // Both unbriefed staff members are named.
        Assert.Equal(2, problems.Count);
        Assert.Contains(problems, problem => problem.Contains(nameof(Cataloger)));
        Assert.Contains(problems, problem => problem.Contains(nameof(Registrar)));
    }

    /// <summary>L1. A duty with a `Projection` parameter receives what its author's role sees on this chain at that moment.</summary>
    [Fact]
    [Requirement<Scope>(nameof(Scope.GetAsync))]
    public async Task A_projection_shows_its_authors_view_on_the_current_chain()
    {
        // The guide has a material report and asks the installer for this visit's lighting.
        var guide = new Guide(
            role => role.Instruction("Write a label.")
                .Lens<Artifact>("Material", artifact => artifact.Material)
                .Lens<Lighting>("Lighting", lighting => $"Level {lighting.Level}")
                .Field(nameof(Label.Text), "Label text"),
            duties => duties.Per<Exhibit>().Fact((Projection view, Lighting lighting) =>
            {
                Assert.Equal(nameof(Guide), view.Role);
                Assert.Equal("Write a label.", view.Instruction);
                return new Label(string.Join(", ", view.Cards.Select(card => card.Text)));
            }));
        var installer = new Registrar(duties => duties.Per<Turn>().Fact(() => new Lighting(3)));
        var exhibit = new ScopeStore([guide, installer]).Open<Exhibit>();
        exhibit.Then<Turn>().Set(new Artifact("Glass"), "other desk");
        var turn = exhibit.Then<Turn>();
        turn.Set(new Artifact("Clay"), "desk");

        // Ask on this visit for a label that will be filed at the exhibit.
        var label = await turn.GetAsync<Label>(Ct);

        // The guide sees the local report and the lighting already resolved for this visit.
        Assert.Equal(new Label("Clay, Level 3"), label);
    }

    /// <summary>L2. A role sees a fact only through a lens declared for its kind.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Lens))]
    public async Task A_role_sees_facts_only_through_declared_lenses()
    {
        // The guide is briefed on the artifact, while the desk also has a lighting report.
        var turn = GuideView(role => role.Lens<Artifact>("Material", artifact => artifact.Material))
            .Open<Exhibit>().Then<Turn>();
        turn.Set(new Artifact("Clay"), "desk");
        turn.Set(new Lighting(3), "installer");

        // Open the guide's view.
        var result = await turn.AskAsync<GuideViewResult>(Ct);

        // Only the material report appears in the brief.
        Assert.Equal(nameof(Artifact), Assert.Single(result!.View.Cards).Kind);
        Assert.Empty(result.View.InstructionCards);
    }

    /// <summary>L3. The same fact is shown to two roles in the words of each role's lens.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Lens))]
    public async Task Two_roles_see_the_same_fact_in_the_words_of_their_own_lenses()
    {
        // The guide and reviewer describe the same material for different audiences.
        var guide = new Guide(
            role => role.Lens<Artifact>("Label material", artifact => $"Made of {artifact.Material}.")
                .Field(nameof(Label.Text), "Visitor label"),
            duties => duties.Per<Turn>().Fact((Projection view) => new Label(Assert.Single(view.Cards).Text)));
        var reviewer = new Reviewer(
            role => role.Lens<Artifact>("Catalog material", artifact => $"Material={artifact.Material}")
                .Field(nameof(Guidebook.Text), "Catalog description"),
            duties => duties.Per<Turn>().Fact((Projection view) => new Guidebook(Assert.Single(view.Cards).Text)));
        var turn = new ScopeStore([guide, reviewer]).Open<Exhibit>().Then<Turn>();
        turn.Set(new Artifact("clay"), "desk");

        // Ask both staff members about the artifact.
        var label = await turn.GetAsync<Label>(Ct);
        var catalog = await turn.GetAsync<Guidebook>(Ct);

        // Each staff member receives their own wording.
        Assert.Equal(new Label("Made of clay."), label);
        Assert.Equal(new Guidebook("Material=clay"), catalog);
    }

    /// <summary>L4. A lens never computes: it shows only facts already in the chain.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Lens))]
    public async Task A_lens_reads_already_filed_facts_without_computing_them()
    {
        // The material lab can assess an artifact on demand.
        var assessments = 0;
        var lab = new Registrar(duties => duties.Per<Exhibit>().Fact(() =>
        {
            assessments++;
            return new Artifact("Clay");
        }));
        var turn = GuideView(role => role.Lens<Artifact>("Material", artifact => artifact.Material), lab)
            .Open<Exhibit>().Then<Turn>();

        // Open the brief before and after ordering the assessment.
        var before = await turn.AskAsync<GuideViewResult>(Ct);
        Assert.Equal(0, assessments);
        await turn.GetAsync<Artifact>(Ct);
        var after = await turn.AskAsync<GuideViewResult>(Ct);

        // Only the brief after the assessment includes the material.
        Assert.Empty(before!.View.Cards);
        Assert.Equal("Clay", Assert.Single(after!.View.Cards).Text);
        Assert.Equal(1, assessments);
    }


    /// <summary>L5. A lens shows the newest visible version, including a stale one nobody asked for in this turn, and never a hidden one.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Lens))]
    public async Task A_lens_shows_the_newest_visible_version_even_if_stale_until_hidden()
    {
        // The desk has a draft, and the cataloger withdraws the official label after a visitor comment.
        var calls = 0;
        var cataloger = new Cataloger(duties => duties.Per<Exhibit>()
            .Fact(() => ++calls == 1 ? new Label("Vessel") : null).StaleWhen<VisitorLog>());
        var exhibit = GuideView(role => role.Lens<Label>("Filed label", label => label.Text), cataloger).Open<Exhibit>();
        var older = exhibit.Set(new Label("Draft"), "desk");
        var first = exhibit.Then<Turn>();
        first.Say<VisitorLog>("visitor", "Please review the draft.");
        await first.GetAsync<Label>(Ct);
        var filed = first.Entry<Label>()!.Id;

        // Open the brief before and after the cataloger reviews the new comment.
        var turn = exhibit.Then<Turn>();
        turn.Say<VisitorLog>("visitor", "Could this be a lamp?");
        var before = await turn.AskAsync<GuideViewResult>(Ct);
        Assert.Equal(1, calls);
        Assert.Null(await turn.GetAsync<Label>(Ct));
        var after = await turn.AskAsync<GuideViewResult>(Ct);

        // The stale label was shown until the review hid it.
        Assert.NotEqual(older, filed);
        Assert.Equal(new Card(nameof(Label), "Filed label", "Vessel", filed), Assert.Single(before!.View.Cards));
        Assert.Empty(after!.View.Cards);
    }

    /// <summary>L6. A lens that renders empty text shows nothing for that fact.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Lens))]
    public async Task A_lens_rendering_empty_text_leaves_the_fact_out()
    {
        // The guide omits materials that cannot be identified.
        var exhibit = GuideView(role => role.Lens<Artifact>("Material", artifact => artifact.Material)).Open<Exhibit>();
        exhibit.Set(new Artifact("Clay"), "earlier report");
        exhibit.Set(new Artifact(""), "revised report");

        // Open the brief after the revised report.
        var result = await exhibit.Then<Turn>().AskAsync<GuideViewResult>(Ct);

        // The lens leaves that material out even though a record exists.
        Assert.Empty(result!.View.Cards);
        Assert.Empty(result.View.AbsentKinds);
    }

    /// <summary>L7. `LensInInstruction` puts the card into the instruction part of the projection instead of the context.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.LensInInstruction))]
    public async Task An_instruction_lens_puts_its_card_in_the_instruction_part()
    {
        // This exhibit's prior label belongs with the guide's instructions.
        var exhibit = GuideView(role => role.LensInInstruction<Label>("Prior label", label => label.Text)).Open<Exhibit>();
        var id = exhibit.Set(new Label("Vessel"), "desk");

        // Open the guide's brief.
        var result = await exhibit.Then<Turn>().AskAsync<GuideViewResult>(Ct);

        // The prior label is part of the instruction.
        Assert.Equal(new Card(nameof(Label), "Prior label", "Vessel", id), Assert.Single(result!.View.InstructionCards));
        Assert.Empty(result.View.Cards);
    }

    /// <summary>L8. A stream lens shows each line with its speaker's position: counterpart, self or nearby; lines of a hidden speaker are left out; speakers not named take the `Others` position, hidden by default.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Stream))]
    public async Task A_stream_lens_positions_visible_speakers_and_defaults_to_hidden()
    {
        // The guide sees visitor questions, their own replies, and public comments.
        var exhibit = GuideView(role => role
            .Stream<VisitorLog>(log => log.Actor("visitor", ActorPosition.Counterpart)
                .Actor("guide", ActorPosition.Self).Actor("desk", ActorPosition.Hidden).Others(ActorPosition.Nearby))
            .Stream<DeskLog>(log => log.Actor("guide", ActorPosition.Self))).Open<Exhibit>();
        var visit = exhibit.Then<Turn>();
        var question = visit.Say<VisitorLog>("visitor", "What is this?");
        visit.Say<VisitorLog>("desk", "Internal note.");
        var reply = visit.Say<VisitorLog>("guide", "A vessel.");
        var comment = visit.Say<VisitorLog>("observer", "It has a handle.");
        visit.Say<DeskLog>("desk", "Desk note.");
        var reminder = visit.Say<DeskLog>("guide", "Check the handle.");

        // Open the brief on a later visit.
        var result = await exhibit.Then<Turn>().AskAsync<GuideViewResult>(Ct);

        // Lines keep their original order and the speaker's configured position.
        Assert.Collection(result!.View.Streams, visitor =>
        {
            Assert.Equal(nameof(VisitorLog), visitor.Name);
            Assert.Equal(new ShownLine[]
            {
                new("visitor", ActorPosition.Counterpart, "What is this?", question),
                new("guide", ActorPosition.Self, "A vessel.", reply),
                new("observer", ActorPosition.Nearby, "It has a handle.", comment),
            }, visitor.Lines);
        }, desk =>
        {
            Assert.Equal(nameof(DeskLog), desk.Name);
            Assert.Equal(new ShownLine("guide", ActorPosition.Self, "Check the handle.", reminder), Assert.Single(desk.Lines));
        });
    }

    /// <summary>L9. Kinds with a lens but no fact, and streams with no lines, are listed in the projection as absent.</summary>
    [Fact]
    [Requirement<Projection>(nameof(Projection.AbsentKinds))]
    public async Task The_projection_lists_lensed_kinds_and_streams_that_are_absent()
    {
        // The material report and desk log are expected but have not arrived.
        var exhibit = GuideView(role => role.Lens<Artifact>("Material", artifact => artifact.Material)
            .Lens<Label>("Label", label => label.Text)
            .Stream<VisitorLog>(log => log.Others(ActorPosition.Nearby))
            .Stream<DeskLog>(log => log.Others(ActorPosition.Nearby))).Open<Exhibit>();
        exhibit.Set(new Label("Vessel"), "desk");
        exhibit.Say<VisitorLog>("visitor", "Hello.");

        // Open the guide's brief.
        var result = await exhibit.Then<Turn>().AskAsync<GuideViewResult>(Ct);

        // The brief names the missing report and log.
        Assert.Equal(nameof(Artifact), Assert.Single(result!.View.AbsentKinds));
        Assert.Equal(nameof(DeskLog), Assert.Single(result.View.AbsentStreams));
    }

    /// <summary>L10. The projection lists the answer fields: the public properties of the kind being computed, each with the description given by `Field`.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Field))]
    public async Task The_projection_lists_each_answer_property_with_its_description()
    {
        // The guide must supply a caption and a gallery number.
        IReadOnlyList<AnswerField>? answer = null;
        var guide = new Guide(
            role => role.Field(nameof(DisplaySign.Gallery), "Gallery number").Field(nameof(DisplaySign.Caption), "Short caption"),
            duties => duties.Per<Turn>().Fact((Projection view) =>
            {
                answer = view.Answer;
                return new DisplaySign("Vessel", 3);
            }));
        var turn = new ScopeStore([guide]).Open<Exhibit>().Then<Turn>();

        // Ask the guide for a display sign.
        await turn.GetAsync<DisplaySign>(Ct);

        // Its answer fields describe the two public properties.
        Assert.NotNull(answer);
        Assert.Equal(new AnswerField[]
        {
            new(nameof(DisplaySign.Caption), "Short caption"),
            new(nameof(DisplaySign.Gallery), "Gallery number"),
        }, answer.OrderBy(field => field.Name, StringComparer.Ordinal));
    }

    /// <summary>L11. An answer property without a `Field` description, or a description for a property the kind does not have, is an error at store creation.</summary>
    [Fact]
    [Requirement<RoleBuilder>(nameof(RoleBuilder.Field))]
    public void Missing_and_extra_answer_property_descriptions_are_rejected_at_store_creation()
    {
        // One brief omits the caption, and another describes a nonexistent label color.
        var missing = new Guide(role => role.Instruction("Write a label."), DeclareLabel);
        var extra = new Guide(role => role.Field(nameof(Label.Text), "Label text").Field("Color", "Ink color"), DeclareLabel);

        // Try registering both briefs.
        var missingError = Assert.Throws<InvalidOperationException>(() => new ScopeStore([missing]));
        var extraError = Assert.Throws<InvalidOperationException>(() => new ScopeStore([extra]));

        // Each error identifies the property that makes its brief invalid.
        Assert.Contains("Label.Text", missingError.Message);
        Assert.Contains("Label.Color", extraError.Message);

        static void DeclareLabel(Duties duties) => duties.Per<Turn>().Fact((Projection view) => new Label("Vessel"));
    }


    /// <summary>E1. When a duty receives a projection, the store records an episode: the role, its source and instruction, and each shown fact with the words it was shown in; the computed fact links to the episode.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.Episode))]
    public async Task A_projected_duty_records_the_shown_words_and_links_its_entry_to_the_episode()
    {
        // The guide is briefed with the current label and material.
        var store = GuideView(role => role.Source("https://museum.example/roles/guide").Instruction("Describe the display.")
            .LensInInstruction<Label>("Prior label", label => $"Previously: {label.Text}")
            .Lens<Artifact>("Material report", artifact => $"Made of {artifact.Material}"));
        var exhibit = store.Open<Exhibit>();
        var label = exhibit.Set(new Label("Vessel"), "desk");
        var artifact = exhibit.Set(new Artifact("clay"), "archive");
        var turn = exhibit.Then<Turn>();

        // Ask for the brief, then revise the material on the exhibit.
        var result = await turn.AskAsync<GuideViewResult>(Ct);
        exhibit.Set(new Artifact("glass"), "archive");

        // The entry points to the view shown when the guide was asked.
        var id = Assert.IsType<EpisodeId>(turn.Entry<GuideViewResult>()?.EpisodeId);
        var episode = store.Episode(id);
        Assert.Equal(id, episode.Id);
        Assert.Equal(result!.View, episode.Projection);
        Assert.Equal(nameof(Guide), episode.Projection.Role);
        Assert.Equal("https://museum.example/roles/guide", episode.Projection.Source);
        Assert.Equal("Describe the display.", episode.Projection.Instruction);
        Assert.Equal(new Card(nameof(Label), "Prior label", "Previously: Vessel", label),
            Assert.Single(episode.Projection.InstructionCards));
        Assert.Equal(new Card(nameof(Artifact), "Material report", "Made of clay", artifact),
            Assert.Single(episode.Projection.Cards));
    }

    /// <summary>E2. `FormatDecisionTree(entry)` prints the entry, the entries it was computed from down to the givens, what each role was shown, and who confirmed what and when.</summary>
    [Fact]
    [Requirement<ScopeStore>(nameof(ScopeStore.FormatDecisionTree))]
    public async Task The_decision_tree_shows_inputs_to_the_givens_the_roles_views_and_confirmations()
    {
        // A guide writes the label from the material report and a reviewer writes a guidebook from the label.
        var time = new FakeTimeProvider();
        var guide = new Guide(
            role => role.Instruction("Write the label.").LensInInstruction<Artifact>("Material", a => $"Material: {a.Material}")
                .Field(nameof(Label.Text), "Label text"),
            duties => duties.Per<Exhibit>().Fact((Projection view) => new Label("Vessel"))
                .StaleWhen<VisitorLog>().ConfirmWith((Label previous) => previous.Text == "Vessel"));
        var reviewer = new Reviewer(
            role => role.Instruction("Write the guidebook.").Lens<Label>("Label", label => $"Display label: {label.Text}")
                .Stream<VisitorLog>(log => log.Actor("visitor", ActorPosition.Counterpart))
                .Field(nameof(Guidebook.Text), "Guidebook text"),
            duties => duties.Per<Turn>().Fact((Projection view, Label label) => new Guidebook("Vessels on display")));
        var store = new ScopeStore([guide, reviewer], time);
        var exhibit = store.Open<Exhibit>();
        var given = exhibit.Set(new Artifact("Clay"), "museum archive");
        await exhibit.Then<Turn>().GetAsync<Label>(Ct);
        var label = exhibit.Entry<Label>()!.Id;
        time.Advance(TimeSpan.FromHours(2));
        var turn = exhibit.Then<Turn>();
        turn.Say<VisitorLog>("visitor", "Is the label still current?");
        await turn.GetAsync<Guidebook>(Ct);
        var guidebook = turn.Entry<Guidebook>()!.Id;

        // Trace the guidebook after the guide has confirmed the label.
        var tree = store.FormatDecisionTree(guidebook);

        // The trace names both roles, the views they used, the source report, and the dated confirmation.
        Assert.Contains($"Guidebook [{guidebook.Value}]", tree);
        Assert.Contains($"Label [{label.Value}]", tree);
        Assert.Contains($"Artifact [{given.Value}] by museum archive", tree);
        Assert.Contains($"Role {nameof(Reviewer)}", tree);
        Assert.Contains($"Role {nameof(Guide)}", tree);
        Assert.Contains("Display label: Vessel", tree);
        Assert.Contains("Material: Clay", tree);
        Assert.Contains("Is the label still current?", tree);
        var confirmation = store.GetConfirmation(label)!;
        Assert.Contains($"Confirmed Label [{confirmation.Id.Value}] by {nameof(Guide)} on Exhibit at {time.GetUtcNow():O}", tree);
        Assert.Contains($"Confirms [{label.Value}]", tree);
    }

    private static ScopeStore GuideView(Action<RoleBuilder> describe, params Staff[] colleagues)
    {
        var guide = new Guide(
            role =>
            {
                describe(role);
                role.Field(nameof(GuideViewResult.View), "The guide's brief");
            },
            duties => duties.Per<Turn>().Asked((Projection view) => new GuideViewResult(view)));
        return new ScopeStore([guide, .. colleagues]);
    }

    private sealed class Guide(Action<RoleBuilder> describe, Action<Duties> declare) : Staff
    {
        public override void DescribeRole(RoleBuilder role) => describe(role);
        public override void Declare(Duties duties) => declare(duties);
    }

    private sealed class Reviewer(Action<RoleBuilder> describe, Action<Duties> declare) : Staff
    {
        public override void DescribeRole(RoleBuilder role) => describe(role);
        public override void Declare(Duties duties) => declare(duties);
    }

    private sealed class DeskLog : IStream<Exhibit>;
    private sealed record GuideViewResult(Projection View);
    private sealed record DisplaySign(string Caption, int Gallery);
}
