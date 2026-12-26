// Copyright © Erickson Lopez. MIT License.
using System.Threading.Tasks;

namespace EricksonLopez.Mapper.Samples;

public interface ILevel
{
    int LevelNumber { get; }

    string Title { get; }

    Task RunAsync();
}
