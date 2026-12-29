using Diagramma.Projects;

namespace Diagramma.Cli.Tests;

public sealed class ProjectsTests : IDisposable {
    private readonly Folder _folder = new();

    public void Dispose() => _folder.Dispose();

    private void Project(string path, params string[] items) => _folder.Write(path, $"<Project Sdk=\"Microsoft.NET.Sdk\"><ItemGroup>\n{string.Join('\n', items)}\n</ItemGroup></Project>");

    private static string Text(params string[] args) {
        Result run = Folder.Run(["projects", .. args, "-e", "mmd"]);
        Assert.Equal(0, run.Code);
        return run.Output;
    }

    private void Three() {
        Project("src/App/App.csproj", """<ProjectReference Include="..\Lib\Lib.csproj" />""", """<PackageReference Include="Pack" Version="1.2.3" />""");
        Project("src/Lib/Lib.csproj", """<PackageReference Include="Pack" />""");
        Project("tests/App.Tests/App.Tests.csproj", """<ProjectReference Include="$(MSBuildThisFileDirectory)../../src/App/App.csproj" />""");
        _folder.Write("Directory.Packages.props", """<Project><ItemGroup><PackageVersion Include="pack" Version="2.0.0" /></ItemGroup></Project>""");
    }

    private const string Drawn = """
        flowchart TB
        subgraph folder_src ["src"]
          App
          Lib
        end
        subgraph folder_tests ["tests"]
          App_Tests["App.Tests"]
        end
        App --> Lib
        App_Tests --> App
        """;

    [Fact]
    public void Slnx_IsDrawnByItsFolders() {
        Three();
        _folder.Write("My.slnx", """
            <Solution>
              <Folder Name="/src/"><Project Path="src/App/App.csproj" /><Project Path="src/Lib/Lib.csproj" /></Folder>
              <Folder Name="/tests/"><Project Path="tests/App.Tests/App.Tests.csproj" /></Folder>
            </Solution>
            """);
        Assert.Equal(Drawn.ReplaceLineEndings("\n"), Text(_folder["My.slnx"]).TrimEnd());
        // The one solution of a folder.
        Assert.Equal(Text(_folder["My.slnx"]), Text(_folder.Root));
        string packages = Text(_folder.Root, "--packages", "--direction", "LR");
        Assert.StartsWith("flowchart LR", packages, StringComparison.Ordinal);
        Assert.Contains("([\"Pack 1.2.3\"])", packages, StringComparison.Ordinal);
        Assert.Contains("([\"Pack 2.0.0\"])", packages, StringComparison.Ordinal);
    }

    [Fact]
    public void Sln_IsDrawnByItsFolders() {
        Three();
        _folder.Write("My.sln", """
            Microsoft Visual Studio Solution File, Format Version 12.00
            Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "src", "src", "{00000000-0000-0000-0000-000000000001}"
            EndProject
            Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "App", "src\App\App.csproj", "{00000000-0000-0000-0000-000000000002}"
            EndProject
            Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "Lib", "src\Lib\Lib.csproj", "{00000000-0000-0000-0000-000000000003}"
            EndProject
            Project("{2150E333-8FDC-42A3-9474-1A3956D46DE8}") = "tests", "tests", "{00000000-0000-0000-0000-000000000004}"
            EndProject
            Project("{9A19103F-16F7-4668-BE54-9A1E7A4F7556}") = "App.Tests", "tests\App.Tests\App.Tests.csproj", "{00000000-0000-0000-0000-000000000005}"
            EndProject
            Global
            	GlobalSection(NestedProjects) = preSolution
            		{00000000-0000-0000-0000-000000000002} = {00000000-0000-0000-0000-000000000001}
            		{00000000-0000-0000-0000-000000000003} = {00000000-0000-0000-0000-000000000001}
            		{00000000-0000-0000-0000-000000000005} = {00000000-0000-0000-0000-000000000004}
            		{00000000-0000-0000-0000-000000000004} = {00000000-0000-0000-0000-000000000004}
            	EndGlobalSection
            EndGlobal
            """);
        Assert.Equal(Drawn.ReplaceLineEndings("\n"), Text(_folder["My.sln"]).TrimEnd());
    }

    [Fact]
    public void AFolder_IsReadBelow() {
        Three();
        Project("src/App/obj/Copy.csproj");
        Assert.Equal(Drawn.ReplaceLineEndings("\n"), Text(_folder.Root).TrimEnd());
    }

    [Fact]
    public void WhatCannotBeFollowed_IsDrawnAndSaid() {
        Project("a.csproj", """<ProjectReference Include="$(Other)/b.csproj;gone.csproj;\\example.invalid\share\c.csproj" />""");
        Result run = Folder.Run("projects", _folder["a.csproj"], "-e", "mmd");
        Assert.Equal(0, run.Code);
        Assert.Contains("a.csproj(2,1): warning: The reference '$(Other)/b.csproj' cannot be followed without MSBuild.", run.Error, StringComparison.Ordinal);
        Assert.Contains("'gone.csproj' leads to no file", run.Error, StringComparison.Ordinal);
        Assert.Contains("c.csproj' cannot be followed", run.Error, StringComparison.Ordinal);
        Assert.Equal(3, run.Output.Split("a -.->").Length - 1);
        Assert.Contains("stroke-dasharray", run.Output, StringComparison.Ordinal);
    }

    [Fact]
    public void ProjectsOfOneName_HaveTheirPaths() {
        Project("x/a.csproj", """<ProjectReference Include="../y/a.csproj" />""");
        Project("y/a.csproj");
        string text = Text(_folder.Root);
        Assert.Contains("x/a.csproj", text, StringComparison.Ordinal);
        Assert.Contains("y/a.csproj", text, StringComparison.Ordinal);
    }

    [Fact]
    public void HostileFiles_DoNoHarm() {
        _folder.Write("bomb.csproj", """<!DOCTYPE a [<!ENTITY b "bb"><!ENTITY c SYSTEM "file:///etc/passwd">]><Project>&b;&c;</Project>""");
        Project("loop.csproj", """<ProjectReference Include="loop.csproj;bomb.csproj" />""", """<PackageReference Include="&quot;]; click a call x() %%{init: {}}%%" />""");
        Result run = Folder.Run("projects", _folder["loop.csproj"], "--packages", "-e", "svg");
        Assert.Equal(0, run.Code);
        Assert.Contains("bomb.csproj(1,", run.Error, StringComparison.Ordinal);
        Assert.DoesNotContain("root:", run.Output + run.Error, StringComparison.Ordinal);
        Assert.Equal(2, Folder.Run("projects", _folder.Write("bad.slnx", "<Solution>")).Code);
        Assert.Equal(2, Folder.Run("projects", _folder.Write("a.txt", "")).Code);
        Assert.Equal(2, Folder.Run("projects", _folder["nosuch.sln"]).Code);
    }

    [Fact]
    public void Picture_IsWrittenAsForAnyDiagram() {
        Three();
        Result run = Folder.Run("projects", _folder.Root, "-o", _folder["p.svg"], "-t", "dark");
        Assert.Equal((0, "", _folder["p.svg"] + "\n"), (run.Code, run.Error, run.Output));
        Assert.Contains("App.Tests", _folder.Read("p.svg"), StringComparison.Ordinal);
        Assert.Contains("App.Tests", Folder.Run("projects", _folder.Root).Output.Replace("\n", "", StringComparison.Ordinal), StringComparison.Ordinal);
    }

    [Fact]
    public void Graph_IsReadWithoutTheCommand() {
        Three();
        ProjectGraph graph = ProjectGraph.Read(_folder.Root);
        Assert.Equal(["App", "Lib", "App.Tests"], graph.Projects.Select(static project => project.Name));
        Assert.Equal("src/Lib/Lib.csproj", graph.Relative(Assert.Single(graph.Projects[0].References)));
        Assert.Equal(new PackageNeed("Pack", "2.0.0"), Assert.Single(graph.Projects[1].Packages));
        Assert.Empty(graph.Problems);
    }
}
