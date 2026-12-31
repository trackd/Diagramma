#!/usr/bin/env bash
# Uses the packed packages as somebody who installs them does: a program that refers to all libraries, and the command-line tool.
#   tools/packages/try.sh <folder with the .nupkg files> <version> <empty folder to work in>
set -euo pipefail
package=$(realpath "$1") version=$2
mkdir -p "$3"
cd "$3"
# Packages of their own, so that nothing of an earlier build is taken for them.
export NUGET_PACKAGES="$PWD/packages"
cat > nuget.config <<XML
<configuration>
  <packageSources>
    <clear />
    <add key="packed" value="$package" />
    <add key="nuget.org" value="https://api.nuget.org/v3/index.json" />
  </packageSources>
  <packageSourceMapping>
    <packageSource key="packed"><package pattern="Diagramma*" /></packageSource>
    <packageSource key="nuget.org"><package pattern="*" /></packageSource>
  </packageSourceMapping>
</configuration>
XML
cat > Try.csproj <<XML
<Project Sdk="Microsoft.NET.Sdk">
  <PropertyGroup>
    <OutputType>Exe</OutputType>
    <TargetFramework>net10.0</TargetFramework>
    <ImplicitUsings>enable</ImplicitUsings>
    <Nullable>enable</Nullable>
    <TreatWarningsAsErrors>true</TreatWarningsAsErrors>
  </PropertyGroup>
  <ItemGroup>
    <PackageReference Include="Diagramma" Version="$version" />
    <PackageReference Include="Diagramma.Editor" Version="$version" />
    <PackageReference Include="Diagramma.Markdig" Version="$version" />
    <PackageReference Include="Diagramma.Blazor" Version="$version" />
    <PackageReference Include="Diagramma.EntityFrameworkCore" Version="$version" />
  </ItemGroup>
</Project>
XML
cat > Program.cs <<'CS'
using Diagramma.Editor;
using Diagramma.Mermaid;
using Markdig;

const string source = "flowchart LR\ncart[Cart] --> paid{Paid?}";
File.WriteAllText("flow.svg", MermaidDiagram.ToSvg(source));
File.WriteAllBytes("flow.png", MermaidDiagram.ToPng(source));
Console.WriteLine(MermaidDiagram.ToText(source));
using var editor = new DiagramEditor();
Console.WriteLine(editor.Apply(source, DiagramEdit.Rename("cart", "Basket")).Source);
Console.WriteLine(Markdown.ToHtml($"```mermaid\n{source}\n```", new MarkdownPipelineBuilder().UseDiagramma().Build()).Length);
Console.WriteLine(typeof(Diagramma.Blazor.Diagram).Assembly.GetName().Version);
CS
dotnet run -c Release
grep -q '<svg' flow.svg
test "$(head -c 4 flow.png | tail -c 3)" = PNG
dotnet tool install Diagramma.Cli --version "$version" --tool-path tool
printf 'pie\n"Open" : 2\n"Done" : 5\n' > pie.mmd
tool/diagramma pie.mmd -o pie.svg
grep -q '<svg' pie.svg
tool/diagramma pie.mmd -o - -e txt
