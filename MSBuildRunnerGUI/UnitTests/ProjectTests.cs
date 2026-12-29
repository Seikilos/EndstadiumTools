using System.Threading.Tasks;
using FluentAssertions;
using Moq;
using MSBuildRunnerGUI.Contracts;
using MSBuildRunnerGUI.Data;
using UnitTests.Data;
using Xunit;

namespace UnitTests
{
    [Trait("Category","Unit")]
    public class ProjectTests
    {
        private static async Task<Project> ScanProject(string xml)
        {
            const string projectPath = @"C:\Repo\Source\App\App.csproj";
            var fileIO = new Mock<IFileIO>();
            fileIO.Setup(i => i.Exists(projectPath)).Returns(true);
            fileIO.Setup(i => i.ReadFile(projectPath)).Returns(xml);

            var project = new Project(projectPath, fileIO.Object);
            await WaitHelper.Wait(() => project.ScanCompleted).ConfigureAwait(false);
            return project;
        }

        [Fact]
        public async Task Dependencies_are_correctly_calculated_even_with_relative_paths()
        {
            var data = new CsProjectData()
                .AddProjectReference("foo.csproj")
                .AddProjectReference(@".\foo.csproj");

            var sut = await ScanProject(data.ToString());

            sut.TotalDependencies.Should().Be(1);
            sut.DependenciesOnThisLevel.Should().Be(1);
        }

        [Theory]
        [InlineData(@"..\Library\Library.csproj", 1)]
        [InlineData(@"..\..\Source\Library\Library.csproj", 1)]
        [InlineData(@"..\..\SourceExtra\Library\Library.csproj", 0)]
        [InlineData(@"..\..\Other\Library.csproj", 0)]
        [InlineData(@"C:\Repo\Other\Library.csproj", 0)]
        public async Task Dependency_level_depends_on_the_resolved_path(string reference, int onThisLevel)
        {
            var data = new CsProjectData().AddProjectReference(reference);
            var sut = await ScanProject(data.ToString());

            sut.TotalDependencies.Should().Be(1);
            sut.DependenciesOnThisLevel.Should().Be(onThisLevel);
        }

        [Fact]
        public async Task References_to_the_same_file_count_once_but_distinct_paths_are_kept()
        {
            var data = new CsProjectData()
                .AddProjectReference(@"..\Library\Shared.csproj")
                .AddProjectReference("../../source/Library/Shared.csproj")
                .AddProjectReference(@"C:\Repo\Source\Library\Shared.csproj")
                .AddProjectReference(@"..\..\Other\Shared.csproj");
            var sut = await ScanProject(data.ToString());

            sut.TotalDependencies.Should().Be(2);
            sut.DependenciesOnThisLevel.Should().Be(1);
        }

        [Fact]
        public async Task Only_project_reference_includes_count_in_namespaced_projects()
        {
            var sut = await ScanProject(@"
                <Project xmlns='http://schemas.microsoft.com/developer/msbuild/2003'>
                    <ItemGroup>
                        <ProjectReference Include='..\Library\Library.csproj' />
                        <ProjectReference Remove='..\Old\Old.csproj' />
                        <ProjectReferenceWithConfiguration Include='Other.csproj' />
                    </ItemGroup>
                </Project>");

            sut.TotalDependencies.Should().Be(1);
            sut.DependenciesOnThisLevel.Should().Be(1);
        }
    }
}
