using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using System.Xml.Linq;
using MSBuildRunnerGUI.Annotations;
using MSBuildRunnerGUI.Contracts;

namespace MSBuildRunnerGUI.Data
{
    public class Project : INotifyPropertyChanged
    {
        public string Name => Path.GetFileName(FullPath);
       
        public int TotalDependencies { get; private set; }
        public int DependenciesOnThisLevel { get; private set; }

        public bool ScanCompleted => _scanTask.IsCompleted;

        // ReSharper disable once NotAccessedField.Local
        private readonly Task _scanTask;
        private BuildResultEnum _buildResult;

        public enum BuildResultEnum
        {
            Unknown,
            Failed,
            Successful
        }

        public BuildResultEnum BuildResult
        {
            get => _buildResult;
            set
            {
                if (value == _buildResult) return;
                _buildResult = value;
                OnPropertyChanged();
            }
        }

        public string FullPath { get; }

        private IFileIO _fileIO;

        public Project(string fullPath, IFileIO fileIO)
        {
            FullPath = fullPath;
            _fileIO = fileIO;
            BuildResult = BuildResultEnum.Unknown;

            _scanTask = Task.Run(ScanProjectFile);
        }

        private void ScanProjectFile()
        {
            try
            {
                if (!_fileIO.Exists(FullPath))
                {
                    TotalDependencies = -1;
                    return;
                }

                var doc = XDocument.Parse(_fileIO.ReadFile(FullPath));
                var projectDirectory = Path.GetDirectoryName(Path.GetFullPath(FullPath));
                // This level includes sibling projects. Keep the separator to distinguish Source from SourceExtra.
                var levelDirectory = Path.GetFullPath(Path.Combine(projectDirectory, @"..\"));

                var dependencies = doc.Descendants()
                    .Where(element => element.Name.LocalName == "ProjectReference")
                    .Select(element => (string)element.Attribute("Include"))
                    .Where(path => !string.IsNullOrWhiteSpace(path))
                    .Select(path => Path.GetFullPath(Path.Combine(projectDirectory, path)))
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                TotalDependencies = dependencies.Count;
                DependenciesOnThisLevel = dependencies.Count(path =>
                    path.StartsWith(levelDirectory, StringComparison.OrdinalIgnoreCase));
            }
            catch (Exception)
            {
                TotalDependencies = -2;
            }
            finally
            {
                OnPropertyChanged(nameof(TotalDependencies));
                OnPropertyChanged(nameof(DependenciesOnThisLevel));
            }
        }

        public event PropertyChangedEventHandler PropertyChanged;

        [NotifyPropertyChangedInvocator]
        protected virtual void OnPropertyChanged([CallerMemberName] string propertyName = null)
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }
    }
}
